using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14407 — local megabase ranking (RankingMenu screen 4, the megabase
// "Local-<cluster>" tab). Payload (AskForLocalMegabaseAvatarRankingListMessage
// ::encode @0x322a12): a single int MegabaseInfoValue.
internal class AskForLocalMegabaseAvatarRankingListMessage : Message
{
	private int MegabaseInfoValue;

	public AskForLocalMegabaseAvatarRankingListMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		MegabaseInfoValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"MegabaseInfoValue -> {MegabaseInfoValue}");
		new AvatarRankingListMessage(Device)
		{
			RankingType = UCS.Logic.Manager.RankingListManager.RankingTypeLocalMegabase
		}.Send();
	}
}
