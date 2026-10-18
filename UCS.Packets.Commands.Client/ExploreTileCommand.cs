using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Manager;
using UCS.Packets.Commands.Server;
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
		// By ref: every npc node the reveal lands on bumps the skill by
		// NPC_WIN_SKILL_INCREASE (= 1, mirrored from makeExplore's
		// unconditional setCustomCommodity tail, libg 0x2b1a12), and the
		// evolved value must reach the avatar before the save or the next
		// region's band window silently reverts.
		int npcSkill = Device.Player.Avatar.NpcSkill;
		if (!playerMapState.TryExploreRegion(RegionId, Device.Player.homeBaseManager, Device.Player.Avatar.UserID, ref npcSkill, out bool revealsPlayerBases))
		{
			Console.WriteLine($"ExploreTileCommand: region {RegionId} rejected by server map state");
			return;
		}
		Device.Player.Avatar.NpcSkill = npcSkill;
		PlayerSaveMysqlMirror.Save(Device.Player);
		// No OwnHomeData on explore, ever. The ONE follow-up a player-tile
		// reveal gets is the smallest message the client accepts for exactly
		// this: AddMapTileCommand (server command 7 inside a 24111), the same
		// wire as the live-tested rematch replacement. The client's makeExplore
		// registers player tiles locally with no owner (libg 0x2b1ab6) and the
		// reveal stays pending — live 10/14 + 10/16: without this the map UI
		// goes input-dead. npc/treasure/megabase explores still get NOTHING:
		// their reveal resolves entirely client-side.
		if (revealsPlayerBases)
		{
			foreach (int tile in playerMapState.RegionPlayerTiles(RegionId))
			{
				// A random REAL saved avatar per revealed player tile (no
				// duplicates while the pool allows) — the tile carries their
				// name, level and victory points, and an attack resolves to
				// their saved base.
				long owner = PvpTargetStore.EnsureTile(Device.Player.Avatar.UserID, tile);
				string ownerName = PvpTargetStore.OpponentName(owner);
				PvpTargetStore.OpponentProfile(owner, out int level, out int victoryPoints);
				new AvailableServerCommandMessage(Device)
				{
					// ForceExecute = the trailing 24111 bool the client reads
					// into msg+0x34 (readBoolean via 0x39ec34). Its ONLY reader
					// in libg is the 24111 handler at 0x282a82: a non-forced
					// command parks in MessageManager's buffer unless
					// LogicGameMode state==1, and the buffer drains solely at
					// GameMode::updateLoading end. After scout -> back to map
					// the mode stays in scout state (never 1, nothing loads),
					// so the reveal would sit parked forever: clouds stay,
					// input dead. This byte is the client's built-in bypass
					// (direct addCommand when ModeManager is idle).
					ForceExecute = true,
					server_command = new AddMapTileCommand(Device)
					{
						TileIndex = tile,
						PlayerID = owner,
						TileName = ownerName,
						NodeType = (int)PlayerMapState.PlayerNodeTypeOf(tile),
						// node+0x44 marker: the node's position inside its
						// region = alive (never -2 here, the tile is fresh).
						Param_17 = tile & 255,
						Param_18 = -1,
						TileLevel = level,
						Param_22 = -1,
						VictoryPoint = victoryPoints
					}
				}.Send();
				Logger.Write($"[Explore] AddMapTile sent for tile {tile}: '{ownerName}' " +
					$"owned by {owner} (level {level}, {victoryPoints} vp, force=1).");
			}
		}
	}
}
