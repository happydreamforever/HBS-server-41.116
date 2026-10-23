using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers;
using UCS.Packets;

internal static class Program
{
	private static string _pfx;
	private static string _publicCertificate;
	private static int _assertions;

	private static void Check(bool condition, string message)
	{
		if (!condition) throw new Exception(message);
		_assertions++;
	}

	private static Dictionary<string, string> Settings() => new Dictionary<string, string>
	{
		["GameTlsEnabled"] = "true",
		["GameTlsCertificatePath"] = _pfx,
		["GameTlsCertificatePassword"] = "local-test-only",
		["GameTlsCertificatePasswordEnv"] = "HBS_TLS_TEST_PASSWORD",
		["GameTlsHandshakeTimeoutSeconds"] = "1",
		["GameTlsMaxPacketBytes"] = "1024"
	};

	private static void Reject(Dictionary<string, string> settings, string message)
	{
		try { using (GameTlsOptions.Load(settings)) { } }
		catch (Exception ex) when (ex.Message.Contains(message)) { _assertions++; return; }
		throw new Exception("Expected configuration error containing: " + message);
	}

	private static async Task Within(Task task, string operation)
	{
		if (await Task.WhenAny(task, Task.Delay(5000)) != task)
			throw new TimeoutException(operation);
		await task;
	}

	private static byte[] Frame(int id, byte[] payload)
	{
		byte[] frame = new byte[7 + payload.Length];
		frame[0] = (byte)(id >> 8); frame[1] = (byte)id;
		frame[2] = (byte)(payload.Length >> 16); frame[3] = (byte)(payload.Length >> 8); frame[4] = (byte)payload.Length;
		Array.Copy(payload, 0, frame, 7, payload.Length);
		return frame;
	}

	private static async Task<byte[]> ReadFrame(Stream stream)
	{
		async Task Read(byte[] data, int offset, int length)
		{
			while (length > 0)
			{
				int count = await stream.ReadAsync(data, offset, length);
				if (count == 0) throw new EndOfStreamException();
				offset += count; length -= count;
			}
		}
		byte[] header = new byte[7];
		await Read(header, 0, 7);
		int length = (header[2] << 16) | (header[3] << 8) | header[4];
		byte[] result = new byte[7 + length];
		Array.Copy(header, result, 7);
		await Read(result, 7, length);
		return result;
	}

	private sealed class Session : IDisposable
	{
		internal readonly TcpClient Client = new TcpClient();
		internal readonly ConcurrentQueue<byte[]> Received = new ConcurrentQueue<byte[]>();
		internal readonly ConcurrentQueue<string> Errors = new ConcurrentQueue<string>();
		internal TlsConnection Server;
		internal Task Completion;
		internal SslStream ClientTls;
		internal int Closed;

		internal async Task Open(GameTlsOptions options, bool authenticate = true)
		{
			var listener = new TcpListener(IPAddress.Loopback, 0);
			listener.Start();
			try
			{
				Task connect = Client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
				Socket socket = await listener.AcceptSocketAsync();
				await connect;
				Server = new TlsConnection(socket, options, packet => { Received.Enqueue(packet); Server.Send(packet); }, Errors.Enqueue,
					() => Interlocked.Increment(ref Closed));
				Completion = Server.RunAsync();
				if (authenticate)
				{
					ClientTls = new SslStream(Client.GetStream(), false, (sender, cert, chain, errors) =>
						cert != null && new X509Certificate2(cert).Thumbprint == options.Certificate.Thumbprint);
					await Within(ClientTls.AuthenticateAsClientAsync("localhost", new X509CertificateCollection(), SslProtocols.Tls12, false), "client TLS authentication");
				}
			}
			finally { listener.Stop(); }
		}

		public void Dispose()
		{
			ClientTls?.Dispose();
			Client.Close();
			Server?.Dispose();
		}
	}

	private static async Task TestFrames(GameTlsOptions options)
	{
		using (var session = new Session())
		{
			await session.Open(options);
			Check(session.ClientTls.IsEncrypted && session.ClientTls.SslProtocol == SslProtocols.Tls12, "TLS 1.2 encryption negotiated");
			byte[] first = Frame(10001, Enumerable.Range(0, 200).Select(i => (byte)i).ToArray());
			for (int offset = 0; offset < first.Length;)
			{
				int count = Math.Min(3, first.Length - offset);
				await session.ClientTls.WriteAsync(first, offset, count);
				offset += count;
			}
			byte[] second = Frame(10002, new byte[0]);
			byte[] third = Frame(10003, new byte[] { 7, 8, 9 });
			byte[] together = second.Concat(third).ToArray();
			await session.ClientTls.WriteAsync(together, 0, together.Length);
			foreach (byte[] expected in new[] { first, second, third })
			{
				Task<byte[]> read = ReadFrame(session.ClientTls);
				await Within(read, "fragmented/coalesced packet echo");
				Check(read.Result.SequenceEqual(expected), "packet boundaries and payload preserved");
			}
			Check(session.Received.Count == 3, "each fragmented/coalesced packet dispatched exactly once");
			Check(session.Errors.IsEmpty, "valid TLS packets produce no errors");

			const int countToSend = 300;
			for (int i = 0; i < countToSend; i++)
				session.Server.Send(Frame(20000, BitConverter.GetBytes(i)));
			for (int i = 0; i < countToSend; i++)
			{
				Task<byte[]> read = ReadFrame(session.ClientTls);
				await Within(read, "ordered server sends");
				Check(BitConverter.ToInt32(read.Result, 7) == i, "server send order preserved");
			}
			session.Dispose();
			await Within(session.Completion, "TLS disconnect");
			Check(session.Closed == 1, "disconnect callback occurs exactly once");
		}
	}

	private static async Task TestRejectedConnections(GameTlsOptions options)
	{
		using (var session = new Session())
		{
			await session.Open(options, false);
			await Within(session.Completion, "silent client handshake timeout");
			Check(!session.Server.IsOpen && session.Closed == 1, "timed-out handshake closes connection once");
			Check(session.Errors.Any(error => error.Contains("timed out")), "handshake timeout is reported");
		}
		using (var session = new Session())
		{
			await session.Open(options, false);
			byte[] plaintext = new byte[64];
			await session.Client.GetStream().WriteAsync(plaintext, 0, plaintext.Length);
			await Within(session.Completion, "plaintext rejection");
			Check(!session.Server.IsOpen && session.Received.IsEmpty && !session.Errors.IsEmpty, "TLS listener rejects plaintext without dispatching it");
		}
		using (var session = new Session())
		{
			await session.Open(options);
			byte[] oversized = Frame(10004, new byte[1025]);
			await session.ClientTls.WriteAsync(oversized, 0, 7);
			await Within(session.Completion, "oversized frame rejection");
			Check(session.Received.IsEmpty && session.Errors.Any(error => error.Contains("GameTlsMaxPacketBytes")), "oversized packet rejected before allocating payload");
		}
		using (var session = new Session())
		{
			await session.Open(options);
			await session.ClientTls.WriteAsync(new byte[] { 1, 2, 3 }, 0, 3);
			session.ClientTls.Dispose();
			await Within(session.Completion, "truncated header disconnect");
			Check(session.Received.IsEmpty && session.Closed == 1, "truncated packet is not dispatched");
		}
	}

	private static async Task TestPlaintextGateway()
	{
		ConfigurationManager.AppSettings = new Dictionary<string, string>
		{
			["ServerPort"] = "0", ["MaxOnlinePlayers"] = "2", ["LogLevel"] = "0", ["startDebugCommand"] = "false"
		};
		new MessageFactory();
		using (var options = GameTlsOptions.Load(ConfigurationManager.AppSettings))
		using (var gateway = new Gateway(options))
		using (var client = new TcpClient())
		{
			Resources.Gateway = gateway;
			await client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)gateway.Listener.LocalEndPoint).Port);
			byte[] keepalive = Frame(10108, new byte[0]);
			await client.GetStream().WriteAsync(keepalive, 0, keepalive.Length);
			Task<byte[]> read = ReadFrame(client.GetStream());
			await Within(read, "plaintext gateway backward compatibility");
			Check(read.Result.SequenceEqual(Frame(20108, new byte[0])), "TLS-disabled production gateway still handles plaintext keepalives");
		}
		Resources.Gateway = null;
	}

	private static async Task<int> Main(string[] args)
	{
		try
		{
			ConfigurationManager.AppSettings = new Dictionary<string, string> { ["LogLevel"] = "0" };
			CompatibilityChecks.Run(Check);
			_pfx = args[0]; _publicCertificate = args[1];
			var target = (System.Runtime.Versioning.TargetFrameworkAttribute)Attribute.GetCustomAttribute(typeof(GameTlsOptions).Assembly, typeof(System.Runtime.Versioning.TargetFrameworkAttribute));
			#if NETCOREAPP3_1
			Check(target.FrameworkName == ".NETCoreApp,Version=v3.1", "production assembly targets .NET Core 3.1");
#else
			Check(target.FrameworkName == ".NETFramework,Version=v4.8", "production assembly targets .NET Framework 4.8");
#endif
			Environment.SetEnvironmentVariable("HBS_TLS_TEST_PASSWORD", null);
			using (var disabled = GameTlsOptions.Load(new Dictionary<string, string>()))
				Check(!disabled.Enabled && disabled.Certificate == null, "TLS defaults to disabled");
			var settings = Settings(); settings["GameTlsEnabled"] = "invalid"; Reject(settings, "true or false");
			settings = Settings(); settings["GameTlsCertificatePath"] = ""; Reject(settings, "required");
			settings = Settings(); settings["GameTlsCertificatePath"] = _pfx + ".missing"; Reject(settings, "not found");
			settings = Settings(); settings["GameTlsCertificatePassword"] = "incorrect"; Reject(settings, "Cannot load TLS certificate");
			settings = Settings(); settings["GameTlsCertificatePath"] = _publicCertificate; Reject(settings, "private key");
			settings = Settings(); settings["GameTlsHandshakeTimeoutSeconds"] = "0"; Reject(settings, "between 1 and 300");
			settings = Settings(); settings["GameTlsMaxPacketBytes"] = "0"; Reject(settings, "between 1 and 16777215");
			Environment.SetEnvironmentVariable("HBS_TLS_TEST_PASSWORD", "local-test-only");
			settings = Settings(); settings["GameTlsCertificatePassword"] = "ignored-when-env-set";
			using (var fromEnvironment = GameTlsOptions.Load(settings))
				Check(fromEnvironment.Certificate.HasPrivateKey, "certificate password can come from environment");
			Environment.SetEnvironmentVariable("HBS_TLS_TEST_PASSWORD", null);
			using (var options = GameTlsOptions.Load(Settings()))
			{
				Check(options.Enabled && options.Certificate.HasPrivateKey, "PFX private key loaded");
				await TestFrames(options);
				await TestRejectedConnections(options);
			}
			await TestPlaintextGateway();
			Console.WriteLine("PASS: " + _assertions + " assertions against production runtime compatibility and TLS.");
			return 0;
		}
		catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
	}
}
