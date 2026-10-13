using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class HomeBattleReplayMessage : Message
{
	internal long ReplayId;

	public HomeBattleReplayMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		ReplayId = Reader.ReadInt64();
	}

	internal override void Process()
	{
		Logger.Write($"[ActivityReplay] request 14114: player={Device.Player.Avatar.UserID}, replay={ReplayId}");
		// Recorded coop battles answer first; the ActivityReplay fixtures keep
		// their own hard-coded ids.
		if (CoopReplayManager.TryLoadReplay(ReplayId, out string coopJson))
		{
			new HomeBattleReplayDataMessage(Device)
			{
				ActivityReplayId = ReplayId,
				ActivityReplayJson = coopJson
			}.Send();
			return;
		}
		if (!ActivityReplayManager.TryLoadReplay(ReplayId, out string replayJson, out string error))
		{
			Logger.WriteError("[ActivityReplay] " + error);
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
