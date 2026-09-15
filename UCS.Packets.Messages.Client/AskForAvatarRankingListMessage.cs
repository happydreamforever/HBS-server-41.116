using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14403 — global victory-point ranking (RankingMenu screen 0).
// Payload (AskForAvatarRankingListMessageBase::encode @0x322694):
// bool HasAvatarId, [long AvatarId]. The ranking menu sends it without an
// avatar id, so the long is only present when the bool is true.
internal class AskForAvatarRankingListMessage : Message
{
	private bool HasAvatarId;

	private long AvatarId;

	public AskForAvatarRankingListMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		HasAvatarId = Reader.ReadBoolean();
		if (HasAvatarId)
		{
			AvatarId = Reader.ReadInt64();
		}
	}

	internal override void Process()
	{
		Logger.WriteDebug($"HasAvatarId -> {HasAvatarId}");
		Logger.WriteDebug($"AvatarId     -> {AvatarId}");
		new AvatarRankingListMessage(Device)
		{
			RankingType = UCS.Logic.Manager.RankingListManager.RankingTypeGlobalVp
		}.Send();
	}
}
