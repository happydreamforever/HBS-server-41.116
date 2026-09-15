using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14406 — task force megabase ranking (RankingMenu screen 5, the megabase
// "Task Force" tab). Payload (AskForTaskforceMegabaseAvatarRankingListMessage
// ::encode @0x322ab0): int MegabaseInfoValue, bool HasAllianceId,
// [long AllianceId].
internal class AskForTaskforceMegabaseAvatarRankingListMessage : Message
{
	private int MegabaseInfoValue;

	private bool HasAllianceId;

	private long AllianceId;

	public AskForTaskforceMegabaseAvatarRankingListMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		MegabaseInfoValue = Reader.ReadInt32();
		HasAllianceId = Reader.ReadBoolean();
		if (HasAllianceId)
		{
			AllianceId = Reader.ReadInt64();
		}
	}

	internal override void Process()
	{
		Logger.WriteDebug($"MegabaseInfoValue -> {MegabaseInfoValue}");
		Logger.WriteDebug($"AllianceId        -> {AllianceId}");
		// The client sends its own alliance id; fall back to the requester's
		// membership if it omitted it.
		long allianceId = AllianceId;
		if (allianceId == 0)
		{
			allianceId = Device.Player.Avatar.AllianceId;
		}
		new AvatarRankingListMessage(Device)
		{
			RankingType = UCS.Logic.Manager.RankingListManager.RankingTypeTaskforceMegabase,
			AllianceId = allianceId
		}.Send();
	}
}
