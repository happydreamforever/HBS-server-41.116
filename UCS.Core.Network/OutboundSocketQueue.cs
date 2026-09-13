using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;
using UCS.Packets;

namespace UCS.Core.Network;

/// <summary>
/// Serializes complete protocol frames for one client. Sodium nonces and the
/// corresponding frames must enter this queue under <see cref="SerializationRoot"/>
/// in exactly the same order.
/// </summary>
internal sealed class OutboundSocketQueue
{
	private readonly Device _device;
	private readonly int _maximumChunkSize;
	private readonly object _queueRoot = new object();
	private readonly Queue<byte[]> _frames = new Queue<byte[]>();
	private bool _failed;
	private bool _writerActive;

	internal object SerializationRoot { get; } = new object();

	internal OutboundSocketQueue(Device device, int maximumChunkSize = int.MaxValue)
	{
		_device = device ?? throw new ArgumentNullException(nameof(device));
		_maximumChunkSize = maximumChunkSize > 0
			? maximumChunkSize
			: throw new ArgumentOutOfRangeException(nameof(maximumChunkSize));
	}

	internal void Enqueue(byte[] frame)
	{
		if (frame == null || frame.Length == 0)
		{
			throw new ArgumentException("An outbound frame cannot be empty.", nameof(frame));
		}

		bool startWriter = false;
		lock (_queueRoot)
		{
			if (_failed)
			{
				throw new IOException("The client outbound queue has failed.");
			}
			_frames.Enqueue(frame);
			if (!_writerActive)
			{
				_writerActive = true;
				startWriter = true;
			}
		}

		if (startWriter)
		{
			_ = Task.Run(DrainAsync);
		}
	}

	private async Task DrainAsync()
	{
		while (true)
		{
			byte[] frame;
			lock (_queueRoot)
			{
				if (_frames.Count == 0)
				{
					_writerActive = false;
					return;
				}
				frame = _frames.Dequeue();
			}

			try
			{
				await SendCompleteFrameAsync(frame).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				Fail(exception);
				return;
			}
		}
	}

	private async Task SendCompleteFrameAsync(byte[] frame)
	{
		int offset = 0;
		while (offset < frame.Length)
		{
			int count = Math.Min(_maximumChunkSize, frame.Length - offset);
			int sent = await _device.Socket.SendAsync(
				frame.AsMemory(offset, count),
				SocketFlags.None).ConfigureAwait(false);
			if (sent <= 0)
			{
				throw new IOException("The socket accepted zero bytes from an outbound frame.");
			}
			offset += sent;
		}
	}

	private void Fail(Exception exception)
	{
		lock (_queueRoot)
		{
			_failed = true;
			_writerActive = false;
			_frames.Clear();
		}

		Logger.WriteError(
			$"Outbound send failed for {_device.IPAddress ?? "unknown client"}: {exception}");
		try
		{
			_device.Socket.Close();
		}
		catch (ObjectDisposedException)
		{
			// The receive path already closed this connection.
		}
	}
}
