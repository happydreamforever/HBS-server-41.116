using UCS.Database;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14119 (0x3727) VisitOutpost — sent when the player taps their outpost tile
// directly on the map. Wire: Int32 homeId, Int32 tileIndex, Int32 extra.
internal class VisitOutpostMessage : Message
{
	internal int HomeId;
	internal int TileIndex;
	internal int Extra;

	public VisitOutpostMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		HomeId     = Reader.ReadInt32();
		TileIndex  = Reader.ReadInt32();
		Extra      = Reader.ReadInt32();
	}

	internal override void Process()
	{
		long playerId = Device.Player.Avatar.UserID;

		// TileIndex from the map tap should match the levelId we stored on capture.
		int levelId = OutpostManager.FindByOwnerAndId(playerId, TileIndex);
		if (levelId < 0)
		{
			Logger.Write($"[Outpost] VisitOutpost player={playerId} tile={TileIndex}: not owned");
			new GoToOutpostFailedMessage(Device).Send();
			return;
		}

		string savePath = OutpostManager.GetSavePath(playerId, levelId);
		if (!GameStateStore.Exists(savePath))
		{
			Logger.Write($"[Outpost] VisitOutpost: save missing {savePath}");
			new GoToOutpostFailedMessage(Device).Send();
			return;
		}

		string json = GameStateStore.ReadAllText(savePath);
		Logger.Write($"[Outpost] VisitOutpost player={playerId} → tile {levelId} ({OutpostManager.GetNpcName(levelId)})");
		new OwnOutpostDataMessage(Device) { OutpostJson = json }.Send();
	}
}
