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
		Device.PlayerState = State.SESSION;
	}

	internal override void Decode()
	{
		Protocol = Reader.ReadInt32();
		KeyVersion = Reader.ReadInt32();
		MajorVersion = Reader.ReadInt32();
		Unknown = Reader.ReadInt32();
		MinorVersion = Reader.ReadInt32();
		FingerprintSha = Reader.ReadString();
		DeviceSo = Reader.ReadInt32();
		Store = Reader.ReadInt32();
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
