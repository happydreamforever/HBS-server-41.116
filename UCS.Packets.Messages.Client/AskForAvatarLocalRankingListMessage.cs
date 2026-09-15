using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14404 — local victory-point ranking (RankingMenu screen 1, the
// "Local-<cluster>" tab). Payload is the base encode: bool HasAvatarId,
// [long AvatarId].
internal class AskForAvatarLocalRankingListMessage : Message
{
	private bool HasAvatarId;

	private long AvatarId;

	public AskForAvatarLocalRankingListMessage(Device device, Reader reader)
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
			RankingType = UCS.Logic.Manager.RankingListManager.RankingTypeVp
		}.Send();
	}
}
