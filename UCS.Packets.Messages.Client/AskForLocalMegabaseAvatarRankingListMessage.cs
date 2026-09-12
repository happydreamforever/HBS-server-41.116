using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class AskForLocalMegabaseAvatarRankingListMessage : Message
{
	private bool UnknownBool;

	private long CurrentPlayerID;

	private int MegabaseInfoValue;

	public AskForLocalMegabaseAvatarRankingListMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		UnknownBool = Reader.ReadBoolean();
		CurrentPlayerID = Reader.ReadInt64();
		MegabaseInfoValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"UnknownBool: {UnknownBool}");
		Logger.WriteDebug($"CurrentPlayerID: {CurrentPlayerID}");
		Logger.WriteDebug($"MegabaseInfoValue: {MegabaseInfoValue}");
		new AvatarRankingListMessage(Device)
		{
			RankingType = 3
		}.Send();
	}
}
