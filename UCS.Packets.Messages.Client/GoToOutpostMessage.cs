using UCS.Database;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14111 (0x371f) GoToOutpost — "Go Here" button on the battle-end screen after
// winning a resource-base attack. Wire: LogicLong globalOutpostId (8 bytes), Int32.
internal class GoToOutpostMessage : Message
{
	internal long GlobalOutpostId;

	public GoToOutpostMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		GlobalOutpostId = Reader.ReadInt64(); // LogicLong (two int32 = 8 bytes)
		Reader.ReadInt32();
	}

	internal override void Process()
	{
		long playerId = Device.Player.Avatar.UserID;

		// Match by specific levelId first (for players with multiple outposts),
		// then fall back to any outpost owned by this player.
		int levelId = OutpostManager.FindByOwnerAndId(playerId, (int)(GlobalOutpostId & 0xFFFFFFFF));
		if (levelId < 0)
		{
			Logger.Write($"[Outpost] GoToOutpost player={playerId} id={GlobalOutpostId}: no outpost owned");
			new GoToOutpostFailedMessage(Device).Send();
			return;
		}

		string savePath = OutpostManager.GetSavePath(playerId, levelId);
		if (!GameStateStore.Exists(savePath))
		{
			Logger.Write($"[Outpost] GoToOutpost: save missing {savePath}");
			new GoToOutpostFailedMessage(Device).Send();
			return;
		}

		string json = GameStateStore.ReadAllText(savePath);
		Logger.Write($"[Outpost] GoToOutpost player={playerId} → tile {levelId} ({OutpostManager.GetNpcName(levelId)})");
		new OwnOutpostDataMessage(Device) { OutpostJson = json }.Send();
	}
}
