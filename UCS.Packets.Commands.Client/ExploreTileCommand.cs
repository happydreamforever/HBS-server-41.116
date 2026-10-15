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
		// By ref: each reveal of an already-seen npc bumps the skill
		// (NPC_EXPLORE_SKILL_INCREASE, mirrored from makeExplore 0x2b1a12),
		// and the evolved value must reach the avatar before the save or the
		// next region's band window silently reverts.
		int npcSkill = Device.Player.Avatar.NpcSkill;
		if (!playerMapState.TryExploreRegion(RegionId, Device.Player.homeBaseManager, Device.Player.Avatar.UserID, ref npcSkill, out bool revealsPlayerBases))
		{
			Console.WriteLine($"ExploreTileCommand: region {RegionId} rejected by server map state");
			return;
		}
		Device.Player.Avatar.NpcSkill = npcSkill;
		PlayerSaveMysqlMirror.Save(Device.Player);
		// No blanket home-data refresh here. The server binds each new tile
		// with the same row the client's own reveal rolls (mirrored
		// getNpcForPlayer: same candidate filter, same seen list, same fixed
		// LogicRandom roll from the home JSON's "seed"), so the reveal flash
		// label already IS the server binding — the refresh only re-sent the
		// identical map and flooded the client with ~20 PresetCost/
		// ArtifactEffect log lines per explore. NpcDataMessage resolves
		// battles through the persisted binding, so label and battle keep
		// agreeing without it.
		// EXCEPT regions with player tiles: a player_base/player_outpost
		// reveal has no client-local resolution (the opponent is the server's
		// to assign), and without a message following the explore the client
		// wedges input-dead mid-reveal — live-tested 10/14: r17
		// [player_base, npc_base, player_base, npc_base] explored with no
		// refresh froze the client (keepalives continued, only a force-quit
		// recovered), while npc-only regions (r10/r20/r23) and the same
		// player_base regions with the refresh all revealed fine. So the
		// refresh rides along only when the new region contains player tiles.
		if (revealsPlayerBases)
		{
			new OwnHomeDataMessage(Device).Send();
		}
	}
}
