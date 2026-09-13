using System.Net;
using System.Net.Sockets;
using UCS.Core.Network;
using UCS.Packets;
using Xunit;

namespace HBS.IntegrationTests;

public sealed class OutboundSocketQueueTests
{
	[Fact]
	public async Task Frames_remain_fifo_and_partial_writes_are_completed()
	{
		using Socket listener = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
		listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
		listener.Listen(1);

		using Socket receiver = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
		Task<Socket> acceptTask = listener.AcceptAsync();
		await receiver.ConnectAsync(listener.LocalEndPoint!);
		using Socket sender = await acceptTask;

		Device device = new(sender);
		OutboundSocketQueue queue = new(device, maximumChunkSize: 7);
		byte[][] frames =
		{
			Enumerable.Range(0, 31).Select(value => (byte)value).ToArray(),
			Enumerable.Repeat((byte)0xA5, 4099).ToArray(),
			Enumerable.Range(0, 257).Select(value => (byte)(255 - value)).ToArray()
		};
		byte[] expected = frames.SelectMany(frame => frame).ToArray();

		foreach (byte[] frame in frames)
		{
			queue.Enqueue(frame);
		}

		byte[] actual = new byte[expected.Length];
		int offset = 0;
		using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
		while (offset < actual.Length)
		{
			int received = await receiver.ReceiveAsync(
				actual.AsMemory(offset),
				SocketFlags.None,
				timeout.Token);
			Assert.True(received > 0);
			offset += received;
		}

		Assert.Equal(expected, actual);
	}
}
