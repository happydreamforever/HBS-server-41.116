using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Enums;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class SessionRequest : Message
{
	public int DeviceSo;

	public string FingerprintSha;

	public int KeyVersion;

	public int MajorVersion;

	public int MinorVersion;

	public int Protocol;

	public int Store;

	public int Unknown;

	public SessionRequest(Device client, Reader reader)
		: base(client, reader)
	{

	}

	internal override void Decrypt()
	{
		if (Device.Keys.LoginValidated || Device.Keys.Established)
			throw new System.Security.Cryptography.CryptographicException("Client hello after authentication.");
	}

	internal override void Decode()
	{
		if (Reader.BaseStream.Length < 32)
			throw new System.IO.InvalidDataException("Truncated client hello.");
		Protocol = Reader.ReadInt32();
		KeyVersion = Reader.ReadInt32();
		MajorVersion = Reader.ReadInt32();
		Unknown = Reader.ReadInt32();
		MinorVersion = Reader.ReadInt32();
		FingerprintSha = Reader.ReadString();
		DeviceSo = Reader.ReadInt32();
		Store = Reader.ReadInt32();
		if (!Reader.EndOfStream) throw new System.IO.InvalidDataException("Unexpected client hello suffix.");
		// A pre-login retry replaces the previous challenge. Never re-key an
		// authenticated connection through an unencrypted hello.
		if (Device.Keys.ChallengeIssued) Device.Keys = new Crypto();
		Device.PlayerState = State.SESSION;
		Device.ClientMajorVersion = MajorVersion;
		Device.ClientBuild = MinorVersion;
		Device.ClientContentVersion = Unknown;
		Logger.WriteDebug("=== Packet 10100: SessionRequest ===");
		Logger.WriteDebug($"Protocol -> {Protocol}");
		Logger.WriteDebug($"KeyVersion -> {KeyVersion}");
		Logger.WriteDebug($"MajorVersion -> {MajorVersion}");
		Logger.WriteDebug($"Unknown -> {Unknown}");
		Logger.WriteDebug($"MinorVersion -> {MinorVersion}");
		Logger.WriteDebug("FingerprintSha -> " + FingerprintSha);
		Logger.WriteDebug($"DeviceSo -> {DeviceSo}");
		Logger.WriteDebug($"Store -> {Store}");
		Logger.WriteDebug("=== Packet 10100 END ===");
	}

	internal override void Process()
	{
		new HandshakeSuccess(Device, this).Send();
	}
}
