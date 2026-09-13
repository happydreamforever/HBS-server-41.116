using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using UCS.Core.Settings;
using UCS.Helpers;
using UCS.Packets;

namespace UCS.Core.Network;

internal class Gateway
{
	internal int ConnectedSockets;

	internal Socket Listener;

	internal Socket Listener2;

	internal Mutex Mutex;

	internal SocketAsyncEventArgsPool ReadPool;

	internal Gateway()
	{
		ReadPool = new SocketAsyncEventArgsPool();
		Initialize();
		Listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
		{
			ReceiveBufferSize = 2048,
			SendBufferSize = 2048,
			Blocking = false,
			NoDelay = true
		};
		Listener.Bind(new IPEndPoint(IPAddress.Any, Utils.ParseConfigInt("ServerPort")));
		Listener.Listen(200);
		Logger.Say();
		Logger.Say($"UBS has been started on {Listener.LocalEndPoint} in {Program._Stopwatch.ElapsedMilliseconds} Milliseconds !");
		Program._Stopwatch.Stop();
		SocketAsyncEventArgs e = new SocketAsyncEventArgs();
		e.Completed += OnAcceptCompleted;
		StartAccept(e);
	}

	internal void Initialize()
	{
		for (int i = 0; i < Constants.MaxOnlinePlayers + 1; i++)
		{
			SocketAsyncEventArgs e = new SocketAsyncEventArgs();
			e.SetBuffer(new byte[2048], 0, 2048);
			e.Completed += OnReceiveCompleted;
			ReadPool.Enqueue(e);
		}
	}

	internal void StartAccept(SocketAsyncEventArgs AcceptEvent)
	{
		AcceptEvent.AcceptSocket = null;
		if (!Listener.AcceptAsync(AcceptEvent))
		{
			ProcessAccept(AcceptEvent);
		}
	}

	internal void ProcessAccept(SocketAsyncEventArgs AsyncEvent)
	{
		Socket Socket = AsyncEvent.AcceptSocket;
		if (Socket.Connected && AsyncEvent.SocketError == SocketError.Success)
		{
			Logger.Write($"New client connected -> {((IPEndPoint)Socket.RemoteEndPoint).Address}");
			SocketAsyncEventArgs ReadEvent = ReadPool.Dequeue();
			if (ReadEvent != null)
			{
				Device device = new Device(Socket)
				{
					IPAddress = ((IPEndPoint)Socket.RemoteEndPoint).Address.ToString()
				};
				Token token = new Token(ReadEvent, device);
				Interlocked.Increment(ref ConnectedSockets);
				ResourcesManager.AddClient(device);
				Task.Run(delegate
				{
					try
					{
						if (!Socket.ReceiveAsync(ReadEvent))
						{
							ProcessReceive(ReadEvent);
						}
					}
					catch (Exception)
					{
						Logger.WriteDebug("fkajsdfkjashfjashfjksafkjashjkasjk!!!!!!!");
						Disconnect(ReadEvent);
					}
				});
			}
		}
		else
		{
			Logger.Write("Not connected or error at ProcessAccept.");
			Socket.Close(5);
		}
		StartAccept(AsyncEvent);
	}

	internal void ProcessReceive(SocketAsyncEventArgs AsyncEvent)
	{
		if (AsyncEvent.BytesTransferred > 0 && AsyncEvent.SocketError == SocketError.Success)
		{
			Token token = AsyncEvent.UserToken as Token;
			token.SetData();
			try
			{
				if (token.Device.Socket.Available == 0)
				{
					token.Process();
					if (!token.Aborting && !token.Device.Socket.ReceiveAsync(AsyncEvent))
					{
						ProcessReceive(AsyncEvent);
					}
				}
				else if (!token.Aborting && !token.Device.Socket.ReceiveAsync(AsyncEvent))
				{
					ProcessReceive(AsyncEvent);
				}
				return;
			}
			catch (Exception)
			{
				Disconnect(AsyncEvent);
				return;
			}
		}
		Disconnect(AsyncEvent);
	}

	internal void OnReceiveCompleted(object Sender, SocketAsyncEventArgs AsyncEvent)
	{
		ProcessReceive(AsyncEvent);
	}

	internal void Disconnect(SocketAsyncEventArgs AsyncEvent)
	{
		Token token = AsyncEvent.UserToken as Token;
		ResourcesManager.DropClient(token.Device);
		ReadPool.Enqueue(AsyncEvent);
	}

	internal void OnAcceptCompleted(object Sender, SocketAsyncEventArgs AsyncEvent)
	{
		ProcessAccept(AsyncEvent);
	}

	internal void Send(Message Message)
	{
		Message.Device.Outbound.Enqueue(Message.ToBytes);
	}
}
