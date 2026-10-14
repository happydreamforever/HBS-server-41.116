using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal class ExploreTileCommand : Command
{
	internal int RegionId;

	internal int EndCommandValue;

	public ExploreTileCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		RegionId = Reader.ReadInt32();
		EndCommandValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"RegionId -> {RegionId}");
		Console.WriteLine($"EndCommandValue -> {EndCommandValue}");
		PlayerMapState playerMapState = Device.Player.Avatar.EnsurePlayerMapState();
		// playerId lets the explore log name the placed PvP base when the
		// region contains the player's target tile; npcSkill drives the
		// mirrored getNpcForPlayer band (W centered on the npc matchmaking
		// skill — NOT the avatar level; see PlayerMapState.NpcSkillBand).
		if (!playerMapState.TryExploreRegion(RegionId, Device.Player.homeBaseManager, Device.Player.Avatar.UserID, Device.Player.Avatar.NpcSkill))
		{
			Console.WriteLine($"ExploreTileCommand: region {RegionId} rejected by server map state");
			return;
		}
		PlayerSaveMysqlMirror.Save(Device.Player);
		// No home-data refresh here. The server now binds each new tile with
		// the same row the client's own reveal rolls (mirrored getNpcForPlayer:
		// same candidate filter, same seen list, same fixed LogicRandom roll
		// from the home JSON's "seed"), so the reveal flash label already IS
		// the server binding — the refresh only re-sent the identical map and
		// flooded the client with ~20 PresetCost/ArtifactEffect log lines per
		// explore. NpcDataMessage resolves battles through the persisted
		// binding, so label and battle keep agreeing without it.
	}
}
