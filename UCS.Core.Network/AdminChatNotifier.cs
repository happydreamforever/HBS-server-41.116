using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UCS.Database;

namespace UCS.Core.Network
{
    internal class AdminChatNotifier : IDisposable
    {
        private TcpListener _listener;
        private bool _running;
        private readonly int _port;
        private readonly ConcurrentDictionary<string, TcpClient> _clients = new ConcurrentDictionary<string, TcpClient>();
        private readonly AdminChatRepository _repository = new AdminChatRepository();

        public AdminChatNotifier(int port = 9878)
        {
            _port = port;
        }

        public void Start()
        {
            _repository.Initialize();
            _running = true;
            _listener = new TcpListener(IPAddress.Any, _port);
            _listener.Start();
            Logger.Write("AdminChatNotifier: TCP listener started on port " + _port);
            Task.Run(() => AcceptLoop());
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    string clientId = client.Client.RemoteEndPoint.ToString();
                    _clients.TryAdd(clientId, client);
                    Logger.Write("AdminChatNotifier: client connected from " + clientId);
                    Task.Run(() => HandleClient(client, clientId));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Logger.Write("AdminChatNotifier accept error: " + ex.Message);
                }
            }
        }

        private void HandleClient(TcpClient client, string clientId)
        {
            try
            {
                client.ReceiveTimeout = 0;
                NetworkStream stream = client.GetStream();
                var reader = new StreamReader(stream, Encoding.UTF8);

                while (_running && client.Connected)
                {
                    string message = reader.ReadLine();
                    if (message == null)
                        break;

                    message = message.Trim();
                    Logger.Write("AdminChatNotifier: received from " + clientId + ": " + message);

                    if (message.StartsWith("CHAT:"))
                    {
                        string payload = message.Substring(5);
                        string[] parts = payload.Split(new[] { ':' }, 3);
                        long playerId = 0;
                        string playerName = "Player";
                        string chatMessage = payload;
                        if (parts.Length >= 3)
                        {
                            long.TryParse(parts[0], out playerId);
                            playerName = parts[1];
                            chatMessage = parts[2];
                        }
                        SaveAndBroadcast(clientId, playerId, playerName, chatMessage);
                    }
                    else if (message == "GET_MESSAGES")
                    {
                        SendRecentMessages(stream);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Write("AdminChatNotifier handle error from " + clientId + ": " + ex.Message);
            }
            finally
            {
                _clients.TryRemove(clientId, out _);
                client.Close();
                Logger.Write("AdminChatNotifier: client disconnected " + clientId);
            }
        }

        private void SaveAndBroadcast(string senderId, long playerId, string playerName, string message)
        {
            try
            {
                _repository.Store(playerId, playerName, message);

                string broadcast = "NEW_MESSAGE:" + playerName + ": " + message;
                byte[] data = Encoding.UTF8.GetBytes(broadcast);
                foreach (var client in _clients)
                {
                    try
                    {
                        if (client.Value.Connected)
                        {
                            client.Value.GetStream().Write(data, 0, data.Length);
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                Logger.Write("AdminChatNotifier save error: " + ex.Message);
                throw;
            }
        }

        private void SendRecentMessages(NetworkStream stream)
        {
            try
            {
                // Fetch the bounded history before writing any success marker.
                // A database failure reaches HandleClient and closes this request.
                foreach (var message in _repository.GetRecent())
                {
                    string time = message.CreatedAtUtc.ToLocalTime().ToString("HH:mm:ss");
                    string line = "MSG:" + time + " [" + message.PlayerName + "]: " + message.Message + "\n";
                    byte[] data = Encoding.UTF8.GetBytes(line);
                    stream.Write(data, 0, data.Length);
                }
                byte[] endData = Encoding.UTF8.GetBytes("END\n");
                stream.Write(endData, 0, endData.Length);
            }
            catch (Exception ex)
            {
                Logger.Write("AdminChatNotifier send messages error: " + ex.Message);
                throw;
            }
        }

        public void Stop()
        {
            _running = false;
            foreach (var client in _clients)
            {
                try { client.Value.Client.Shutdown(SocketShutdown.Both); } catch { }
                try { client.Value.Close(); } catch { }
            }
            _clients.Clear();
            _listener?.Stop();
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
