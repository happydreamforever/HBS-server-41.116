using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14408 — global megabase ranking (RankingMenu screen 3). Payload
// (AskForGlobalMegabaseAvatarRankingListMessage::encode @0x32298a):
// a single int MegabaseInfoValue.
internal class AskForGlobalMegabaseAvatarRankingListMessage : Message
{
	private int MegabaseInfoValue;

	public AskForGlobalMegabaseAvatarRankingListMessage(Device device, Reader reader)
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
			RankingType = UCS.Logic.Manager.RankingListManager.RankingTypeGlobalMegabase
		}.Send();
	}
}
