using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class AskForAvatarRankingListMessage : Message
{
	private bool UnknownBool;

	private long CurrentPlayerID;

	public AskForAvatarRankingListMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		UnknownBool = Reader.ReadBoolean();
		CurrentPlayerID = Reader.ReadInt64();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"this.UnknownBool     -> {UnknownBool}");
		Logger.WriteDebug($"this.CurrentPlayerID -> {CurrentPlayerID}");
		new AvatarRankingListMessage(Device)
		{
			RankingType = 1
		}.Send();
	}
}
