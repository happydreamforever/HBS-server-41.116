using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14366 CoopBattleReplayMessage: the coop watch request. Live taps of a coop
// attack entry's "View battle" in the battle log actually send 14114
// HomeBattleReplayMessage (observed on the wire with the entry's replay id),
// which HomeBattleReplayMessage resolves through CoopReplayManager first;
// this handler covers the coop-map watch path that builds THIS message
// (base + LogicLong) with the entry's AttackReplayId - the gated long the
// BattleReport tail carries. The gate that enables the button at all
// (BattleLogPopover::isReplayEnabled 0x229ea8) is isBattleReportElement &&
// getAttackReplayId() != 0 && majorVersion == 30 &&
// contentVersion == GameMain+0xc8, plus MessageManager+0x94 (the 24166
// trailing int) >= 1 - a current mission must exist.
// The reply is the same 24114 HomeBattleReplayDataMessage the 14114 path
// uses: its handler tail-calls ModeManager::setReplayMode(json, ...) for both,
// and the coop framing (base tile, ticker) comes from the pending state the
// tap stored in GameMain+0x184/+0x188.
internal class CoopBattleReplayMessage : Message
{
	internal long ReplayId;

	public CoopBattleReplayMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		// The client encodes exactly one LogicLong (CoopBattleReplayMessage::
		// encode -> base + LogicLong), same writer 14114 uses.
		ReplayId = Reader.ReadInt64();
	}

	internal override void Process()
	{
		Logger.Write($"[CoopReplay] watch 14366: player={Device.Player.Avatar.UserID} alliance={Device.Player.Avatar.AllianceId} replay={ReplayId}");
		if (!CoopReplayManager.TryLoadReplay(ReplayId, out string replayJson))
		{
			Logger.WriteError($"[CoopReplay] watch miss: replay {ReplayId} is not in the store");
			new HomeBattleReplayFailedMessage(Device) { Reason = 0 }.Send();
			return;
		}
		new HomeBattleReplayDataMessage(Device)
		{
			ActivityReplayId = ReplayId,
			ActivityReplayJson = replayJson
		}.Send();
	}
}
