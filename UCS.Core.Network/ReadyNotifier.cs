using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace UCS.Core.Network
{
    internal class ReadyNotifier : IDisposable
    {
        private TcpListener _listener;
        private volatile bool _running;
        private static readonly ManualResetEvent _readyEvent = new ManualResetEvent(false);
        private readonly ManualResetEvent _stopped = new ManualResetEvent(false);
        private readonly ConcurrentDictionary<TcpClient, byte> _clients = new ConcurrentDictionary<TcpClient, byte>();

        public static void SignalReady()
        {
            _readyEvent.Set();
        }

        public static void ResetReady()
        {
            _readyEvent.Reset();
        }

        public void Start(int port = 9877)
        {
            _stopped.Reset();
            _running = true;
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
            Logger.Write("ReadyNotifier: TCP listener started on port " + ((IPEndPoint)_listener.LocalEndpoint).Port);
            Task.Run(() => AcceptLoop());
        }

        private async Task AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    // Async accept is interrupted by Stop on Core 3.1/Linux.
                    TcpClient client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    if (!_running) { CloseClient(client); break; }
                    _clients.TryAdd(client, 0);
                    if (!_running)
                    {
                        _clients.TryRemove(client, out _);
                        CloseClient(client);
                        break;
                    }
                    Logger.Write("ReadyNotifier: client connected from " + client.Client.RemoteEndPoint);
                    Task.Run(() => HandleClient(client));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException) when (!_running) { break; }
                catch (Exception ex)
                {
                    Logger.Write("ReadyNotifier accept error: " + ex.Message);
                }
            }
        }

        private void HandleClient(TcpClient client)
        {
            try
            {
                client.ReceiveTimeout = 300000;
                NetworkStream stream = client.GetStream();
                int signal = WaitHandle.WaitAny(new WaitHandle[] { _readyEvent, _stopped }, TimeSpan.FromMinutes(5));
                if (!_running || signal == 1) return;
                if (signal == WaitHandle.WaitTimeout)
                {
                    Logger.Write("ReadyNotifier: timeout waiting for READY signal");
                    return;
                }
                byte[] data = Encoding.UTF8.GetBytes("READY");
                stream.Write(data, 0, data.Length);
                Logger.Write("ReadyNotifier: sent READY to " + client.Client.RemoteEndPoint);
            }
            catch (Exception ex)
            {
                Logger.Write("ReadyNotifier handle error: " + ex.Message);
            }
            finally
            {
                _clients.TryRemove(client, out _);
                client.Close();
            }
        }

        public void Stop()
        {
            _running = false;
            _stopped.Set();
            _listener?.Stop();
            foreach (var client in _clients.Keys) CloseClient(client);
            _clients.Clear();
        }

        private static void CloseClient(TcpClient client)
        {
            try { client.Client.Shutdown(SocketShutdown.Both); } catch { }
            try { client.Close(); } catch { }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
