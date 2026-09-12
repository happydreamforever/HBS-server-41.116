using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class AskForAvatarLocalRankingListMessage : Message
{
	private bool UnknownBool;

	private int UnknownValue1;

	private int UnknownValue2;

	private int MegabaseInfoValue;

	public AskForAvatarLocalRankingListMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		UnknownBool = Reader.ReadBoolean();
		UnknownValue1 = Reader.ReadInt32();
		UnknownValue2 = Reader.ReadInt32();
		MegabaseInfoValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"UnknownBool       -> {UnknownBool}");
		Logger.WriteDebug($"UnknownValue1     -> {UnknownValue1}");
		Logger.WriteDebug($"UnknownValue2     -> {UnknownValue2}");
		Logger.WriteDebug($"MegabaseInfoValue -> {MegabaseInfoValue}");
		new AvatarRankingListMessage(Device).Send();
	}
}
