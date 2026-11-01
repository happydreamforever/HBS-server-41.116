using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class VisitNpcMessage : Message
{
	internal int NPCGlobalID;

	internal int TileIndex;

	public VisitNpcMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		NPCGlobalID = Reader.ReadInt32();
		TileIndex = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"[VisitNpc] User={Device.Player?.Avatar?.UserID ?? 0} NPCGlobalID={NPCGlobalID} TileIndex={TileIndex}");
		// Plain "Enemy Base" islands serve the pinned enemy player's real base
		// when scouted too (UCS.Logic.Manager.EnemyBaseTarget); scouting arms no
		// battle, so the visit stays read-only.
		if (EnemyBaseTarget.IsEnemyBaseTile(Device, TileIndex) && EnemyBaseTarget.PlayerExists())
		{
			Logger.Write($"[EnemyBase] scouting tile {TileIndex} -> enemy player {EnemyBaseTarget.PlayerId()}");
			new NpcDataMessage(Device)
			{
				LevelID = TileIndex,
				CoopBaseTileIndex = -1,
				ScoutMode = true,
				NpcGlobalIdOverride = NPCGlobalID,
				AttackPlayerID = EnemyBaseTarget.PlayerId()
			}.Send();
			return;
		}
		new NpcDataMessage(Device)
		{
			LevelID = TileIndex,
			CoopBaseTileIndex = -1,
			ScoutMode = true,
			NpcGlobalIdOverride = NPCGlobalID
		}.Send();
		Console.WriteLine($"NPCGlobalID from VisitNpcMessage: {NPCGlobalID}");
		Console.WriteLine($"TileIndex from VisitNpcMessage: {TileIndex}");
	}
}
