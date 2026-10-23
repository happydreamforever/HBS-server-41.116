using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;

namespace UCS.Core.Network;

// TLS records and TCP reads do not correspond to game packets. Read the full
// seven-byte header and declared payload before handing a packet to Device.
internal sealed class TlsConnection : IDisposable
{
	private const int MaximumQueuedBytes = 32 * 1024 * 1024;
	private readonly Socket _socket;
	private readonly SslStream _stream;
	private readonly GameTlsOptions _options;
	private readonly Action<byte[]> _receive;
	private readonly Action<string> _error;
	private readonly Action _closed;
	private readonly object _sendLock = new object();
	private readonly Queue<byte[]> _pending = new Queue<byte[]>();
	private int _queuedBytes;
	private bool _sending;
	private int _disposed;

	internal bool IsOpen => Volatile.Read(ref _disposed) == 0;

	internal TlsConnection(Socket socket, GameTlsOptions options, Action<byte[]> receive, Action<string> error, Action closed)
	{
		_socket = socket;
		_options = options;
		_receive = receive;
		_error = error;
		_closed = closed;
		socket.Blocking = true;
		_stream = new SslStream(new NetworkStream(socket, ownsSocket: false), leaveInnerStreamOpen: false);
	}

	internal async Task RunAsync()
	{
		try
		{
			using (var timeout = new CancellationTokenSource(_options.HandshakeTimeout))
			using (timeout.Token.Register(() => _socket.Dispose()))
			{
				try
				{
					await _stream.AuthenticateAsServerAsync(_options.Certificate, false, SslProtocols.Tls12, false).ConfigureAwait(false);
				}
				catch (Exception) when (timeout.IsCancellationRequested)
				{
					throw new TimeoutException("TLS handshake timed out.");
				}
			}

			byte[] header = new byte[7];
			while (IsOpen && await ReadExactlyAsync(header, 0, header.Length).ConfigureAwait(false))
			{
				int length = (header[2] << 16) | (header[3] << 8) | header[4];
				if (length > _options.MaximumPacketBytes)
					throw new InvalidDataException("TLS game packet exceeds GameTlsMaxPacketBytes.");
				byte[] packet = new byte[header.Length + length];
				Array.Copy(header, packet, header.Length);
				if (!await ReadExactlyAsync(packet, header.Length, length).ConfigureAwait(false))
					throw new EndOfStreamException("TLS connection closed during a game packet.");
				_receive(packet);
			}
		}
		catch (Exception ex)
		{
			if (IsOpen)
				_error(ex.Message);
		}
		finally
		{
			Dispose();
		}
	}

	private async Task<bool> ReadExactlyAsync(byte[] buffer, int offset, int count)
	{
		int received = 0;
		while (received < count)
		{
			int read = await _stream.ReadAsync(buffer, offset + received, count - received).ConfigureAwait(false);
			if (read == 0)
			{
				if (received != 0)
					throw new EndOfStreamException("TLS connection closed during a game packet.");
				return false;
			}
			received += read;
		}
		return true;
	}

	internal void Send(byte[] packet)
	{
		bool start = false;
		bool overflow;
		lock (_sendLock)
		{
			if (!IsOpen)
				return;
			overflow = packet.Length > MaximumQueuedBytes - _queuedBytes;
			if (!overflow)
			{
				_pending.Enqueue(packet);
				_queuedBytes += packet.Length;
				start = !_sending;
				_sending = true;
			}
		}
		if (overflow)
		{
			_error("TLS send queue exceeded 32 MiB; disconnecting slow client.");
			Dispose();
		}
		else if (start)
		{
			_ = WritePendingAsync();
		}
	}

	private async Task WritePendingAsync()
	{
		try
		{
			while (IsOpen)
			{
				byte[] packet;
				lock (_sendLock)
				{
					if (_pending.Count == 0)
					{
						_sending = false;
						return;
					}
					packet = _pending.Dequeue();
					_queuedBytes -= packet.Length;
				}
				await _stream.WriteAsync(packet, 0, packet.Length).ConfigureAwait(false);
			}
		}
		catch (Exception ex)
		{
			if (IsOpen)
				_error("TLS send failed: " + ex.Message);
			Dispose();
		}
	}

	public void Dispose()
	{
		if (Interlocked.Exchange(ref _disposed, 1) != 0)
			return;
		try
		{
			_stream.Dispose();
		}
		finally
		{
			_socket.Dispose();
			lock (_sendLock)
			{
				_pending.Clear();
				_queuedBytes = 0;
			}
			_closed();
		}
	}
}
