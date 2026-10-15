using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files;
using UCS.Files.CSV_Logic;
using UCS.Helpers;
using UCS.Helpers.List;
using UCS.Logic.Enums;
using UCS.Logic.Manager;

namespace UCS.Logic;

internal sealed class PlayerMapState
{
	private const long HammermanTestPlayerId = 100026L;

	private const string HammermanNodeName = "defence_event";

	private const int HammermanRegionIndex = 0;

	private const int HammermanNodeIndex = 5;

	private const int HammermanEventProgress = 1;

	private const int HammermanTestUnixTime = 1789387200;

	private const int ResourceBundleCount = 5;

	// Dr. T tropical island: regions.csv Datas row 23 ("r23") has exactly one
	// node, "unique_npc_drt" at node 0 — tile 23<<8|0 = 5888. The volcano
	// island (region 33 node 1, tile 8449) is NOT converted: fixEvents would
	// rewrite it to a placeholder because only the current event's tile is
	// exempt, and with the tropical island current it must stay the type-8
	// boss node it already works as.
	private const int DrTRegionIndex = 23;

	private const int DrTNodeIndex = 0;

	private const string DrTNodeName = "unique_npc_drt";

	private const string DrTTID = "TID_EVENT_1";

	private const int DrTFirstStage = 1;

	// Gearheart's War Factory island: regions.csv row 111 has exactly one
	// node, "unique_npc_gearheart" at node 0 — tile 111<<8|0 = 28416. Unlike
	// Dr. T this island is NOT converted to a type-3 event node: LogicPlayerMap::
	// fixEventNode (0x2f37ea/0x2f37f8) bails on type 8/9 before touching the
	// node, so the stock unique_npc node survives every map refresh without
	// owning the single "current event" slot (17000004 stays DrTEventIndex).
	// The stage travels in the node's own 0x54 field instead.
	private const int GearheartRegionIndex = 111;

	private const int GearheartNodeIndex = 0;

	private const string GearheartNodeName = "unique_npc_gearheart";

	private const int GearheartFirstStage = 1;

	private static int[] _validRegionRowIndices;

	private static bool _deepseaFixMarkerLogged;

	private static void LogDeepseaFixMarker()
	{
		if (_deepseaFixMarkerLogged)
		{
			return;
		}
		_deepseaFixMarkerLogged = true;
		Logger.WriteDebug("[Deepsea][Normalize] build marker: de08c65 active (stale-dive masking/pruning enabled).");
		if (IsDeepseaAutoSettleEnabled())
		{
			Logger.WriteDebug("[Deepsea][AutoSettle] toggle deepseaAutoSettleFinishedDive=ON (finished active dives will be settled to a fresh mission picker).");
		}
	}

	// Diagnostic toggle (deepseaAutoSettleFinishedDive in Config/server.properties).
	// When enabled, a dive whose remaining time has reached 0 is settled (cleared)
	// during Normalize so the client never presents the finished/unclaimed claim
	// screen. This isolates whether the client crash is caused by that presentation.
	private static bool IsDeepseaAutoSettleEnabled()
	{
		Dictionary<string, string> settings = ConfigurationManager.AppSettings;
		if (settings != null && settings.TryGetValue("deepseaAutoSettleFinishedDive", out string value))
		{
			return string.Equals(value?.Trim(), "on", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase)
				|| value?.Trim() == "1";
		}
		return false;
	}

	private readonly List<int> exploredRegions = new List<int>();

	private readonly Dictionary<int, int> deepseaCompletedMissionMasks = new Dictionary<int, int>();

	private readonly HashSet<int> deepseaExhaustedTiles = new HashSet<int>();

	internal int ExploringRegionIndex = -1;

	internal bool ExplorationInProgress;

	internal int MutationCounter;

	internal int PlayerFragmentCount;

	internal int OutpostCount;

	internal int DeepseaMissionTileIndex = -1;

	internal int DeepseaMissionIndex = -1;

	internal int DeepseaMissionProgressA;

	internal int DeepseaMissionProgressB;

	internal int DeepseaMissionProgressC;

	// This is the authoritative wall-clock completion time. ProgressA is the
	// equivalent absolute end timestamp in the client's clock domain and is
	// re-based whenever OwnHomeDataMessage is encoded.
	internal int DeepseaMissionServerEndUnix;

	internal bool DeepseaUpgrading;

	// The per-player npc-seen row set (npcs.csv Data indices). This is the
	// wire mirror of the client's LogicClientAvatar+0x24 slot vector: sent in
	// the avatar encode (EncodeNpcSeenSlots), extended by BindRegionTiles at
	// every reveal — the same rows the client marks seen during its own
	// reveal. Server and client RNG pools stay identical, which is what makes
	// the mirrored pick (NpcRowForTile) land on the row the client flashes.
	private readonly HashSet<int> npcSeenRows = new HashSet<int>();

	// Tile -> npcs row bindings made at reveal time. The pick depends on the
	// seen pool, which grows per explore, so an old tile's pick MUST be frozen
	// or every later explore would rebind it (the label would change under the
	// player). Persisted in the PlayerMap JSON.
	private readonly Dictionary<int, int> tileNpcBindings = new Dictionary<int, int>();

	internal static PlayerMapState LoadOrCreate(JObject avatarJson, HomeBaseManager homeBaseManager, long playerId, ClientAvatar avatar = null)
	{
		// The placed PvP target is per-player state in its own save file, not in
		// the avatar JSON: first login seeds the nearest attackable island with a
		// real saved opponent (see PvpTargetStore).
		PvpTargetStore.EnsurePlayer(playerId);
		PlayerMapState playerMapState = new PlayerMapState();
		JObject jObject = avatarJson?["PlayerMap"] as JObject;
		bool hadNpcSeenList = jObject?["NpcSeenRows"] != null;
		if (jObject != null)
		{
			if (jObject["NpcSeenRows"] is JArray seenRows)
			{
				foreach (JToken token in seenRows)
				{
					if (token.Type == JTokenType.Integer)
					{
						playerMapState.npcSeenRows.Add(token.Value<int>());
					}
				}
			}
			if (jObject["TileNpcBindings"] is JObject bindings)
			{
				foreach (JProperty property in bindings.Properties())
				{
					if (int.TryParse(property.Name, out int tileIndex) && property.Value.Type == JTokenType.Integer)
					{
						playerMapState.tileNpcBindings[tileIndex] = property.Value.Value<int>();
					}
				}
			}
			JArray jArray = jObject["ExploredRegions"] as JArray;
			if (jArray != null)
			{
				for (int i = 0; i < jArray.Count; i++)
				{
					if (jArray[i] != null && jArray[i].Type == JTokenType.Integer)
					{
						playerMapState.AddExploredRegion(jArray[i].Value<int>());
					}
				}
			}
			playerMapState.ExploringRegionIndex = jObject.Value<int?>("ExploringRegionIndex") ?? -1;
			playerMapState.ExplorationInProgress = jObject.Value<bool?>("ExplorationInProgress") ?? false;
			playerMapState.MutationCounter = jObject.Value<int?>("MutationCounter") ?? 0;
			playerMapState.PlayerFragmentCount = jObject.Value<int?>("PlayerFragmentCount") ?? 0;
			playerMapState.OutpostCount = jObject.Value<int?>("OutpostCount") ?? 0;
			playerMapState.DeepseaMissionTileIndex = jObject.Value<int?>("DeepseaMissionTileIndex") ?? -1;
			playerMapState.DeepseaMissionIndex = jObject.Value<int?>("DeepseaMissionIndex") ?? -1;
			playerMapState.DeepseaMissionProgressA = jObject.Value<int?>("DeepseaMissionProgressA") ?? 0;
			playerMapState.DeepseaMissionProgressB = jObject.Value<int?>("DeepseaMissionProgressB") ?? 0;
			playerMapState.DeepseaMissionProgressC = jObject.Value<int?>("DeepseaMissionProgressC") ?? 0;
			playerMapState.DeepseaMissionServerEndUnix = jObject.Value<int?>("DeepseaMissionServerEndUnix") ?? 0;
			playerMapState.DeepseaUpgrading = jObject.Value<bool?>("DeepseaUpgrading") ?? false;
			if (jObject["DeepseaCompletedMissionMasks"] is JObject completedMasks)
			{
				foreach (JProperty property in completedMasks.Properties())
				{
					if (int.TryParse(property.Name, out int tileIndex) && property.Value.Type == JTokenType.Integer)
					{
						playerMapState.deepseaCompletedMissionMasks[tileIndex] = property.Value.Value<int>() & 63;
					}
				}
			}
			if (jObject["DeepseaExhaustedTiles"] is JArray exhaustedTiles)
			{
				foreach (JToken token in exhaustedTiles)
				{
					if (token.Type == JTokenType.Integer)
					{
						playerMapState.deepseaExhaustedTiles.Add(token.Value<int>());
					}
				}
			}
		}
		playerMapState.Normalize(homeBaseManager);
		if (!hadNpcSeenList)
		{
			// First load under the mirror: the client's own historical seen set
			// is unknowable (per-session, wiped at every relogin), and from the
			// next login onward the client's set is exactly what this server
			// sends. Seed with the tutorial rows (one-time fights every player
			// has done — variant-B seed, live-validated against all three
			// observed reveal flashes) plus the mirrored picks of the already
			// explored tiles, so no future reveal can duplicate an existing
			// island's row.
			playerMapState.SeedNpcSeenRows(avatar);
		}
		if (playerMapState.DeepseaMissionTileIndex >= 0 && playerMapState.DeepseaMissionServerEndUnix <= 0)
		{
			int clientNow = ClientTimeManager.GetClientUnixTime(playerId);
			int remaining = playerMapState.DeepseaMissionProgressA > 0
				? Math.Max(0, playerMapState.DeepseaMissionProgressA - clientNow)
				: Math.Max(0, playerMapState.DeepseaMissionProgressB);
			if (playerMapState.DeepseaMissionProgressB > 0)
			{
				remaining = Math.Min(remaining, playerMapState.DeepseaMissionProgressB);
			}
			playerMapState.DeepseaMissionServerEndUnix = checked(ClientTimeManager.GetServerUnixTime() + remaining);
		}
		return playerMapState;
	}

	internal JObject Save()
	{
		JArray jArray = new JArray();
		for (int i = 0; i < exploredRegions.Count; i++)
		{
			jArray.Add(exploredRegions[i]);
		}
		JObject completedMasks = new JObject();
		foreach (KeyValuePair<int, int> entry in deepseaCompletedMissionMasks)
		{
			if (entry.Value != 0)
			{
				completedMasks[entry.Key.ToString()] = entry.Value & 63;
			}
		}
		JArray exhaustedTiles = new JArray();
		foreach (int tileIndex in deepseaExhaustedTiles)
		{
			exhaustedTiles.Add(tileIndex);
		}
		JArray seenRows = new JArray();
		foreach (int row in npcSeenRows)
		{
			seenRows.Add(row);
		}
		JObject bindings = new JObject();
		foreach (KeyValuePair<int, int> binding in tileNpcBindings)
		{
			bindings[binding.Key.ToString()] = binding.Value;
		}
		return new JObject
		{
			{ "ExploredRegions", jArray },
			{ "ExploringRegionIndex", ExploringRegionIndex },
			{ "ExplorationInProgress", ExplorationInProgress },
			{ "MutationCounter", MutationCounter },
			{ "PlayerFragmentCount", PlayerFragmentCount },
			{ "OutpostCount", OutpostCount },
			{ "DeepseaMissionTileIndex", DeepseaMissionTileIndex },
			{ "DeepseaMissionIndex", DeepseaMissionIndex },
			{ "DeepseaMissionProgressA", DeepseaMissionProgressA },
			{ "DeepseaMissionProgressB", DeepseaMissionProgressB },
			{ "DeepseaMissionProgressC", DeepseaMissionProgressC },
			{ "DeepseaMissionServerEndUnix", DeepseaMissionServerEndUnix },
			{ "DeepseaCompletedMissionMasks", completedMasks },
			{ "DeepseaExhaustedTiles", exhaustedTiles },
			{ "DeepseaUpgrading", DeepseaUpgrading },
			{ "NpcSeenRows", seenRows },
			{ "TileNpcBindings", bindings }
		};
	}

	// Migration seed for avatars saved before the npc-seen mirror existed:
	// every tutorial row (they are one-time tutorial fights — the client can
	// never roll them onto a fresh tile and live-validated reveals behave as
	// if they were seen) plus the current derive for every explored npc tile,
	// so future reveals cannot duplicate a row an existing island already
	// carries. Only runs once — the next Save persists NpcSeenRows.
	private void SeedNpcSeenRows(ClientAvatar avatar)
	{
		DataTable npcs = CSVManager.Tables.DataTables[17];
		for (int i = 0; i < npcs.Datas.Count; i++)
		{
			if (((Npcs)npcs.Datas[i]).Name.StartsWith("tutorial", StringComparison.Ordinal))
			{
				npcSeenRows.Add(i);
			}
		}
		int npcSkill = avatar?.NpcSkill ?? 0;
		DataTable regionsTable = CSVManager.Tables.Get(38);
		foreach (int csvRow in exploredRegions)
		{
			if (regionsTable?.Datas == null || csvRow < 0 || csvRow >= regionsTable.Datas.Count ||
				regionsTable.Datas[csvRow] is not Regions region)
			{
				continue;
			}
			for (int j = 0; j < (region.Nodes?.Length ?? 0); j++)
			{
				string nodeName = region.Nodes[j] ?? string.Empty;
				int tileIndex = (csvRow << 8) | j;
				if ((!string.Equals(nodeName, "npc_base", StringComparison.Ordinal) &&
					!string.Equals(nodeName, "npc_outpost", StringComparison.Ordinal)) ||
					IsEventOverriddenTile(tileIndex))
				{
					continue;
				}
				int row = NpcRowForTile(region, csvRow, j, nodeName, npcSkill, null, out _, out _);
				if (row >= 0)
				{
					npcSeenRows.Add(row);
				}
			}
		}
		Logger.WriteDebug($"[Explore] npc-seen migration seed: {npcSeenRows.Count} rows marked seen for existing tiles + tutorials.");
	}

	// The avatar encode's npc-seen slot list: count, then (gid, value) pairs
	// with gid = 17000000 + npcs row. The client decodes it into its +0x24
	// slot vector (libg 0x2a7926) — the exact membership isNpcSeen tests.
	internal List<byte> EncodeNpcSeenSlots()
	{
		List<byte> list = new List<byte>();
		list.AddInt(npcSeenRows.Count);
		foreach (int row in npcSeenRows)
		{
			list.AddInt(17000000 + row);
			list.AddInt(1);
		}
		return list;
	}

	// Whether any EXPLORED region carries a 'megabase_event' node. The client
	// only survives an active megabase event (24351 state 2) when the spawn
	// target node exists on its map: LogicEventManager::spawnEventNpc resolves
	// region<<8|node and LogicPlayerMap::getNode (libg 0x2f00a0) bounds-throws
	// on a region with zero nodes — an unexplored region decodes with none.
	// Live 10/15: fresh account qqww (100031) SIGSEGV'd in spawnEventNpc at
	// login while kkk (100026, region 22 explored) loaded fine.
	internal bool HasMegabaseEventNode()
	{
		DataTable dataTable = CSVManager.Tables.Get(38);
		if (dataTable == null)
		{
			return false;
		}
		foreach (int regionIndex in exploredRegions)
		{
			if (dataTable.Datas[regionIndex] is Regions region && region.Nodes != null)
			{
				for (int j = 0; j < region.Nodes.Length; j++)
				{
					if (string.Equals(region.Nodes[j], "megabase_event", StringComparison.Ordinal))
					{
						return true;
					}
				}
			}
		}
		return false;
	}

	internal byte[] Encode(ClientAvatar avatar)
	{
		Normalize(avatar?.homeBaseManager);
		DataTable dataTable = CSVManager.Tables.Get(38);
		List<byte> list = new List<byte>();
		int regionCount = dataTable?.Datas.Count ?? 0;
		Logger.WriteDebug($"Encode: dataTable.Datas.Count={regionCount}, exploredRegions=[{string.Join(",", exploredRegions)}]");
		int bitBuf = 0;
		int bitPos = 0;
		for (int i = 0; i < regionCount; i++)
		{
			bool explored = exploredRegions.BinarySearch(i) >= 0;
			if (explored)
			{
				bitBuf |= (1 << bitPos);
			}
			bitPos++;
			if (bitPos == 8)
			{
				list.Add((byte)bitBuf);
				bitBuf = 0;
				bitPos = 0;
			}
			if (!explored)
			{
				continue;
			}
			if (bitPos > 0)
			{
				list.Add((byte)bitBuf);
				bitBuf = 0;
				bitPos = 0;
			}
			Regions region = dataTable.Datas[i] as Regions;
			if (region?.Nodes == null)
			{
				continue;
			}
			// The tile whose regions.csv node is re-encoded as the placed enemy
			// player base (-1 = no target; fetched once, not per node).
			int pvpTile = PvpTargetStore.TileFor(avatar?.UserID ?? 0L);
			for (int j = 0; j < region.Nodes.Length; j++)
			{
				EncodeNode(list, i, j, region, avatar?.UserID ?? 0L, pvpTile, avatar?.UserID == HammermanTestPlayerId, avatar?.HammermanStage ?? HammermanEventProgress,
					avatar?.UserID == HammermanTestPlayerId, avatar?.DrTStage ?? DrTFirstStage,
					avatar?.UserID == HammermanTestPlayerId, avatar?.GearheartStage ?? GearheartFirstStage, avatar?.NpcSkill ?? 0);
			}
		}
		if (bitPos > 0)
		{
			list.Add((byte)bitBuf);
		}
		list.AddInt(ExploringRegionIndex);
		list.AddBool(ExplorationInProgress);
		list.AddInt(MutationCounter);
		list.AddInt(PlayerFragmentCount);
		list.AddInt(OutpostCount);
		list.AddInt(DeepseaMissionTileIndex);
		list.AddInt(DeepseaMissionIndex);
		int encodedDeepseaEndTime = GetEncodedDeepseaEndTime(avatar);
		list.AddInt(encodedDeepseaEndTime);
		list.AddInt(DeepseaMissionProgressB);
		list.AddInt(DeepseaMissionProgressC);
		list.AddBool(DeepseaUpgrading);
		if (DeepseaMissionTileIndex >= 0)
		{
			int clientNow = ClientTimeManager.GetClientUnixTime(avatar?.UserID ?? 0L);
			Logger.WriteDebug($"[Deepsea] encoded active dive: tile={DeepseaMissionTileIndex}, " +
				$"mission={DeepseaMissionIndex}, clientNow={clientNow}, endTime={encodedDeepseaEndTime}, " +
				$"duration={DeepseaMissionProgressB}s, remaining={Math.Max(0, encodedDeepseaEndTime - clientNow)}s.");
			// The client regenerates the mission list from the seed sent above,
			// so also dump what this server generates for the same seed — it
			// should match the on-screen list one-to-one.
			DeepseaMissionManager.DumpSite(avatar, DeepseaMissionTileIndex);
		}
		Logger.WriteDebug($"Encode: total bytes={list.Count}");
		return list.ToArray();
	}

	internal bool TryExploreRegion(int regionId, HomeBaseManager homeBaseManager, long playerId, ref int npcSkill, out bool revealsPlayerBases)
	{
		revealsPlayerBases = false;
		Normalize(homeBaseManager);
		int[] validIndices = GetOrBuildValidRegionRowIndices();
		Logger.WriteDebug($"TryExploreRegion: regionId={regionId}, validIndices.Length={validIndices.Length}, exploredRegions=[{string.Join(",", exploredRegions)}]");
		if (regionId < 0 || regionId >= validIndices.Length)
		{
			Logger.WriteDebug($"TryExploreRegion: FAIL - regionId {regionId} out of range [0,{validIndices.Length})");
			return false;
		}
		int csvRow = validIndices[regionId];
		DataTable dataTable = CSVManager.Tables.Get(38);
		Regions region = dataTable?.Datas[csvRow] as Regions;
		string regionName = region?.Name ?? "null";
		Logger.WriteDebug($"TryExploreRegion: csvRow={csvRow}, region.Name={regionName}");
		if (region == null)
		{
			Logger.WriteDebug($"TryExploreRegion: FAIL - region is null at csvRow {csvRow}");
			return false;
		}
		if (exploredRegions.BinarySearch(csvRow) >= 0)
		{
			Logger.WriteDebug($"TryExploreRegion: FAIL - csvRow {csvRow} already explored");
			return false;
		}
		// No server-side Map Room gate. The client already gates the explore on
		// LogicPlayerMap::canExploreRegion (libg 0x2f22d8), which compares the
		// region's RequiredMapRoomLevel against the map-room level in the avatar's
		// building-level list, and that list is the wire list this server fills in
		// ClientAvatar.encodeNecessaryBuildings (1000010 = Map Room, value lvl+1
		// from the home, 1 when the home has none). A second gate here that scans
		// the home layout instead can only disagree with it: when it does, the
		// client has already lifted the cloud over the region (and offers its
		// deep-sea site, e.g. tile 7170 = 28<<8|2) while the server rejects the
		// command, so every later dive in that region fails "not an explored
		// deep-sea site". The client decides whether the explore button exists;
		// the server keeps only the structural checks.
		exploredRegions.Add(csvRow);
		exploredRegions.Sort();
		ExploringRegionIndex = -1;
		ExplorationInProgress = false;
		MutationCounter = NextMutationCounter(MutationCounter);
		// Player tiles have no local fallback: npc/treasure/megabase nodes
		// resolve from the client's own tables during the reveal, but a
		// player_base/player_outpost tile is the server's to fill (the
		// opponent rides the home data). The caller refreshes the client's
		// map only when this is true.
		for (int j = 0; j < (region.Nodes?.Length ?? 0); j++)
		{
			string revealNode = region.Nodes[j] ?? string.Empty;
			if (string.Equals(revealNode, "player_base", StringComparison.Ordinal) ||
				string.Equals(revealNode, "player_outpost", StringComparison.Ordinal))
			{
				revealsPlayerBases = true;
				break;
			}
		}
		// Bind every npc tile of the new region with the mirrored client pick
		// and mark the picked rows seen BEFORE the reveal reaches the client:
		// from this point the server's pool and the client's pool (the wire-fed
		// seen list, re-decoded at the next avatar encode) deplete in lockstep,
		// so the reveal flash label and the server binding are the same row.
		BindRegionTiles(region, csvRow, ref npcSkill);
		Logger.WriteDebug($"TryExploreRegion: SUCCESS - region {regionName} explored, npcSkill={npcSkill}, exploredRegions=[{string.Join(",", exploredRegions)}]");
		LogExploredRegionTiles(region, csvRow, playerId, npcSkill);
		return true;
	}

	// Reveal-time binding of a freshly explored region's npc tiles: pick with
	// the mirrored getNpcForPlayer filter (seen-aware), persist tile -> row so
	// the binding can never churn as the pool depletes, and add each picked
	// row to the seen set that rides the avatar encode (the client marks the
	// same rows seen during its own reveal — LogicAvatar::setNpcSeen — so the
	// two sets stay identical without any extra message).
	private void BindRegionTiles(Regions region, int csvRow, ref int npcSkill)
	{
		for (int j = 0; j < (region?.Nodes?.Length ?? 0); j++)
		{
			string nodeName = region.Nodes[j] ?? string.Empty;
			if (!string.Equals(nodeName, "npc_base", StringComparison.Ordinal) &&
				!string.Equals(nodeName, "npc_outpost", StringComparison.Ordinal))
			{
				continue;
			}
			int tileIndex = (csvRow << 8) | j;
			if (IsEventOverriddenTile(tileIndex) || tileNpcBindings.ContainsKey(tileIndex))
			{
				continue;
			}
			int row = NpcRowForTile(region, csvRow, j, nodeName, npcSkill, npcSeenRows, out Npcs npc, out bool familyPick);
			if (row < 0 || npc == null)
			{
				Logger.Write($"[Explore] tile {tileIndex}: no mirrored npc binding (family candidates empty)");
				continue;
			}
			tileNpcBindings[tileIndex] = row;
			// makeExplore's reveal tail (libg 0x2b1a12): a rolled npc that is
			// already seen bumps the npc matchmaking skill instead of re-marking
			// (isNpcSeen -> setCustomCommodity(row 0, skill +
			// NPC_EXPLORE_SKILL_INCREASE = 3)); a fresh row just marks seen.
			// The skill feeds the NEXT tile's band window, so mirror the bump
			// or the client's pool drifts (live 10/14: r22 re-revealed seen
			// tutorial1 -> client W 0->3 -> r30 rolled med_a_64 'Marksman'
			// while the server's W=0 pool only had med_a_63 'Unsustainable').
			if (!npcSeenRows.Add(row))
			{
				npcSkill += GlobalsNumber("NPC_EXPLORE_SKILL_INCREASE", 3);
			}
			Logger.WriteDebug($"[Explore] bound tile {tileIndex} ({nodeName}) to npcs row {row} '{npc.Name}' " +
				$"({(familyPick ? "mirrored RNG pick" : "family+LevelFile match")}, {npcSeenRows.Count} rows seen, npcSkill={npcSkill})");
		}
	}

	// The npc row this player's tile is bound to (persisted at reveal), or -1.
	internal int GetBoundNpcRow(int tileIndex)
	{
		return tileNpcBindings.TryGetValue(tileIndex, out int row) ? row : -1;
	}

	// Logs every tile of a freshly explored region with the name the client UI
	// shows for it, in a "client_ui_name:" field so it can be compared with
	// the screen at a glance. The client draws an island's name with
	// StringTable::getString(TID of the npcs.csv row the tile loads):
	//   * TID is a texts.csv key -> the localized English string
	//     (TID_RESOURCE_BASE "Resource base", TID_MED_A_63 "Unsustainable",
	//     TID_TREASURE_AREA "Treasure found!");
	//   * TID is not a texts.csv key -> getString returns the key unchanged, so
	//     the screen shows the RAW TID — live-tested: tutorial16's TID
	//     'ArtifactType_3' and tutorial17's TID 'playerbase' render literally;
	//   * no npcs.csv row for the tile (or a player base) -> the wire node
	//     string / owner name is what the map label shows ("npc_base").
	// WHICH row an npc tile is bound to: the client binds it itself while the
	// explore reveal plays (LogicPlayerMap::getNpcForPlayer, libg 0x2f03b9) —
	// the FIRST npcs row of the tile's RequiredBaseLevelFile family whose
	// LevelFile also matches the node's LevelFile column (regions.csv pairs
	// e.g. r10's tutorial nodes this way, and the client assigns exactly those
	// rows live: 'ArtifactType_3' / 'playerbase'), else a family row chosen by
	// an ExpLevel band + not-yet-seen set + per-player LogicRandom (r17's
	// "Gatling" / "Village Ruin"). That binding lives only in the session:
	// live-tested, after logout+login every npc tile reads back as the RAW
	// "npc_base" — the login label comes from the WIRE NODE STRING via
	// getString. EncodeNode therefore sends the server-assigned row's TID as
	// the node string, and NpcDataMessage resolves battles through the same
	// binding (NpcRowForTile below), so label and battle always agree and
	// survive relogin. The row is PERSISTED per tile at reveal
	// (BindRegionTiles) with the mirrored client pick, so the label is stable
	// across restarts and always equals the row the client's own reveal
	// rolled. Unbound tiles (explored before the mirror shipped) keep the old
	// derive — seen-ignored, so it is stable across pool growth.
	// Read-only — TryExploreRegion has already committed the explore when this
	// runs.
	private void LogExploredRegionTiles(Regions region, int csvRow, long playerId, int npcSkill)
	{
		int nodeCount = region.Nodes?.Length ?? 0;
		Logger.Write($"[Explore] region {region.Name} (csv row {csvRow}) explored: {nodeCount} tile(s):");
		int pvpTile = playerId > 0 ? PvpTargetStore.TileFor(playerId) : -1;
		for (int j = 0; j < nodeCount; j++)
		{
			string nodeName = region.Nodes[j] ?? string.Empty;
			int tileIndex = (csvRow << 8) | j;
			string levelFile = region.LevelFile != null && j < region.LevelFile.Length ? region.LevelFile[j] : null;
			if (tileIndex == pvpTile && string.Equals(nodeName, "npc_base", StringComparison.Ordinal))
			{
				long opponentId = PvpTargetStore.OpponentFor(playerId, tileIndex);
				Logger.Write($"[Explore]   tile {tileIndex} (node {j}): {nodeName} -> client_ui_name: '{PvpTargetStore.OpponentName(opponentId)}' " +
					$"(placed PvP base of {opponentId}; map label and battle name are both the owner name)");
				continue;
			}
			if (string.Equals(nodeName, "treasure", StringComparison.Ordinal))
			{
				Logger.Write($"[Explore]   tile {tileIndex} (node {j}): {nodeName} -> client_ui_name: '{ClientTexts.Get("TID_TREASURE_AREA")}' (TID_TREASURE_AREA)");
				continue;
			}
			bool isNpcOutpost = string.Equals(nodeName, "npc_outpost", StringComparison.Ordinal);
			if ((string.Equals(nodeName, "npc_base", StringComparison.Ordinal) || isNpcOutpost) && !IsEventOverriddenTile(tileIndex))
			{
				bool familyPick = false;
				int assignedRow;
				if (tileNpcBindings.TryGetValue(tileIndex, out int boundRow))
				{
					assignedRow = boundRow;
					familyPick = true;
				}
				else
				{
					assignedRow = NpcRowForTile(region, csvRow, j, nodeName, npcSkill, null, out _, out familyPick);
				}
				Npcs tileNpc = assignedRow >= 0 ? (Npcs)CSVManager.Tables.DataTables[17].Datas[assignedRow] : null;
				if (tileNpc != null)
				{
					// The outpost's resource is drawn as the tile's icon
					// (LogicMapNode+0x44 subtype: 1 wood, 2 stone, 3 metal).
					string resource = isNpcOutpost ? OutpostResourceLabel(GetNodeSubtype(region, j, nodeName)) + "; " : string.Empty;
					string pickNote = familyPick
						? "; mirrored client RNG pick - the reveal flash shows the same row"
						: boundRow >= 0 ? "; bound at reveal" : string.Empty;
					Logger.Write($"[Explore]   tile {tileIndex} (node {j}): {nodeName} -> client_ui_name: '{ClientNameFor(tileNpc)}' " +
						$"({resource}{TidSourceNote(tileNpc)}, npcs row {assignedRow} '{tileNpc.Name}', gid {17000000 + assignedRow}{pickNote})");
					continue;
				}
			}
			if (string.IsNullOrEmpty(levelFile))
			{
				Logger.Write($"[Explore]   tile {tileIndex} (node {j}): {nodeName} -> client_ui_name: '{nodeName}' " +
					$"(no npcs.csv row - the client labels the tile with the node name it was sent)");
				continue;
			}
			int npcRow = NpcRowForLevelFile(levelFile, out Npcs npc);
			if (npc != null)
			{
				Logger.Write($"[Explore]   tile {tileIndex} (node {j}): {nodeName} -> client_ui_name: '{ClientNameFor(npc)}' " +
					$"({TidSourceNote(npc)}, npcs row {npcRow} '{npc.Name}', gid {17000000 + npcRow}){EventOverrideNote(tileIndex)}");
			}
			else
			{
				Logger.Write($"[Explore]   tile {tileIndex} (node {j}): {nodeName} -> client_ui_name: '{nodeName}' ({levelFile}: no npcs.csv row)");
			}
		}
	}

	// The npcs.csv row an npc tile is bound to — the server-authoritative
	// binding EncodeNode puts on the wire (node string = row TID) and
	// NpcDataMessage resolves battles through, so map label and battle always
	// name the same row. Mirrors the client's own getNpcForPlayer binding
	// (libg 0x2f03b9, fully decoded) in BOTH of its branches:
	//   1. deterministic: the first row of the tile's RequiredBaseLevelFile
	//      family whose LevelFile also matches the node's LevelFile column;
	//   2. RNG: candidates = the family's rows inside the matchmaking band
	//      NpcSkillBand(npcSkill) (W centered on the player's NPC skill, NOT
	//      the XP level — the caller in LogicExploreTileCommand::makeExplore
	//      libg 0x2b18d6 passes globals[NPC_MATCHMAKING_RANDOM], and W's skill
	//      addend globals[0x234] live-dumped 0), IsOutpost matching the node,
	//      the artifact-piece gate, IsEvent == 0, and not in `seen` — in csv
	//      row order; pick = candidates[NEXT(seed) % count] where NEXT is the
	//      client's xorshift and seed = the "seed" home-JSON value
	//      (GameObjectManager.Save sends a constant, so LogicLevel's +0xd4
	//      cursor starts there at every login and the roll value is the same
	//      fixed number for everyone). Empty pool -> the client's pass-3
	//      fallback drops only the seen filter (libg 0x2f095c); with seen=null
	//      (old tiles' derives) pass 1 never goes empty, so the derive is
	//      stable across pool growth.
	// `seen` is the player's npc-seen row set (null = ignore): reveal-time
	// picks pass it so server and client deplete their pools in lockstep.
	// familyPick reports whether rule 2 fired. Returns -1 when nothing binds.
	internal static int NpcRowForTile(Regions region, int csvRow, int nodeIndex, string nodeName, int npcSkill, HashSet<int> seen, out Npcs npc, out bool familyPick)
	{
		npc = null;
		familyPick = false;
		if (region?.Nodes == null || nodeIndex < 0 || nodeIndex >= region.Nodes.Length)
		{
			return -1;
		}
		bool expectOutpost = string.Equals(nodeName, "npc_outpost", StringComparison.Ordinal);
		string familyFile = region.RequiredBaseLevelFile != null && nodeIndex < region.RequiredBaseLevelFile.Length
			? region.RequiredBaseLevelFile[nodeIndex]
			: null;
		string levelFile = region.LevelFile != null && nodeIndex < region.LevelFile.Length ? region.LevelFile[nodeIndex] : null;
		DataTable npcs = CSVManager.Tables.DataTables[17];
		if (!string.IsNullOrEmpty(familyFile))
		{
			if (!string.IsNullOrEmpty(levelFile))
			{
				for (int i = 0; i < npcs.Datas.Count; i++)
				{
					Npcs candidate = (Npcs)npcs.Datas[i];
					if (candidate.BaseLevelFile == familyFile && candidate.LevelFile == levelFile && candidate.IsOutpost == expectOutpost)
					{
						npc = candidate;
						return i;
					}
				}
			}
			List<int> familyRows = FamilyCandidates(npcs, familyFile, expectOutpost, npcSkill, seen);
			if (familyRows.Count == 0 && seen != null)
			{
				// Client pass 3 (libg 0x2f095c): same band, seen filter dropped.
				familyRows = FamilyCandidates(npcs, familyFile, expectOutpost, npcSkill, null);
			}
			if (familyRows.Count > 0)
			{
				int pick = familyRows[(int)(NpcRandomRoll % (uint)familyRows.Count)];
				npc = (Npcs)npcs.Datas[pick];
				familyPick = true;
				return pick;
			}
		}
		return string.IsNullOrEmpty(levelFile) ? -1 : NpcRowForLevelFile(levelFile, out npc);
	}

	// Next("seed") for the home JSON's constant seed 1298056622 — the roll the
	// client's restored-every-call LogicRandom cursor produces at each reveal.
	// Verified against the ARM disassembly of LogicRandom::Next (0x3a3ac0:
	// eor r0,r0,r0,lsl#13 / asr#17 / lsl#5) = 680338491 (0x288D243B, positive)
	// and re-verified by compiling NpcXorshift standalone. Live-validated:
	// reproduces mainland_a_01, small_a_61, mainland_b_34 and med_a_63 (the
	// four observed reveal flashes) from the skill-band pools.
	private static readonly uint NpcRandomRoll = NpcXorshift(1298056622u);

	private static uint NpcXorshift(uint x)
	{
		// LogicRandom::Next (libg 0x3a3ac0): x==0 -> -1; x ^= x<<13;
		// x ^= x>>17 (arithmetic); x ^= x<<5. Returned as the signed int the
		// client's Rand uses (state >= 0 ? state % bound : -state % bound);
		// this value is positive, so the modulo needs no sign fixup.
		unchecked
		{
			int s = x == 0 ? -1 : (int)x;
			s ^= s << 13;
			s ^= s >> 17;
			s ^= s << 5;
			return (uint)s;
		}
	}

	// The RNG candidate list in csv row order — the exact filter chain of the
	// client's getNpcForPlayer candidate loops (libg 0x2f0594/0x2f0684):
	// the matchmaking band NpcSkillBand(npcSkill), IsOutpost gate against the
	// node kind, the artifact piece gate, IsEvent == 0 (the client tests only
	// the u16[0xc8] low byte) and not in `seen`. The ~300 TID_PLACEHOLDER
	// rows carry skill ~2000+ and stay unreachable until the skill itself
	// climbs that high.
	private static List<int> FamilyCandidates(DataTable npcs, string familyFile, bool expectOutpost, int npcSkill, HashSet<int> seen)
	{
		return FamilyCandidates(npcs, familyFile, expectOutpost, npcSkill, seen, isUniqueNpcNode: false);
	}

	// The piece gate (libg 0x2f05a4-0x2f05d2, identical in all three passes):
	// a row carrying Common or Rare pieces is only drawable for a type-8
	// (unique_npc) node; a pieceless row only for a NON-type-8 node, and off
	// type-8 the row's Epic pieces must also be zero. All NpcRowForTile call
	// sites see npc_base/npc_outpost nodes (never 8), so the mirror keeps only
	// pieceless, Epic-less rows there.
	private static List<int> FamilyCandidates(DataTable npcs, string familyFile, bool expectOutpost, int npcSkill, HashSet<int> seen, bool isUniqueNpcNode)
	{
		NpcSkillBand(npcSkill, out int skillLo, out int skillHi);
		List<int> rows = new List<int>();
		for (int i = 0; i < npcs.Datas.Count; i++)
		{
			Npcs candidate = (Npcs)npcs.Datas[i];
			if (candidate.BaseLevelFile != familyFile || candidate.IsOutpost != expectOutpost)
			{
				continue;
			}
			if (candidate.MatchmakingSkill < skillLo || candidate.MatchmakingSkill > skillHi)
			{
				continue;
			}
			bool hasCommonOrRare = candidate.CommonArtifactPiecesFromTownHall > 0 || candidate.RareArtifactPiecesFromTownHall > 0;
			if (hasCommonOrRare != isUniqueNpcNode)
			{
				continue;
			}
			if (!isUniqueNpcNode && candidate.EpicArtifactPiecesFromTownHall != 0)
			{
				continue;
			}
			if (candidate.IsEvent)
			{
				continue;
			}
			if (seen != null && seen.Contains(i))
			{
				continue;
			}
			rows.Add(i);
		}
		return rows;
	}

	// The client's npc matchmaking band (libg 0x2f0418-0x2f047c, decoded from
	// the ARM disassembly): W = min(globals[0x234] + skill,
	// NPC_MAX_MATCHMAKING_SKILL) — the [0x234] addend live-dumped as 0, so W
	// is the player's npc skill capped — and band = max(W *
	// NPC_MATCHMAKING_RANDOM / 100, NPC_MATCHMAKING_RANDOM); a row is a
	// candidate iff W-band <= MatchmakingSkill <= W+band. The caller
	// (LogicExploreTileCommand::makeExplore, libg 0x2b18d6) passes
	// globals[NPC_MATCHMAKING_RANDOM] itself as the percent argument, which is
	// why the band never falls below it. For the skill start value 0
	// (NPC_SKILL_START_VALUE) this collapses to skill <= 12 — the pool all
	// four observed reveal flashes (mainland_a_01, small_a_61, mainland_b_34,
	// med_a_63 "Unsustainable") rolled from; the XP level never enters the
	// pick, which is why binding with AvatarLevel (46) flashed the wrong row
	// (255 "Woodshed War" instead of 274) on r20.
	private static void NpcSkillBand(int npcSkill, out int skillLo, out int skillHi)
	{
		int randomBand = GlobalsNumber("NPC_MATCHMAKING_RANDOM", 12);
		int w = Math.Min(npcSkill, GlobalsNumber("NPC_MAX_MATCHMAKING_SKILL", 3100));
		int band = Math.Max(w * randomBand / 100, randomBand);
		skillLo = w - band;
		skillHi = w + band;
	}

	private static int GlobalsNumber(string name, int fallback)
	{
		try
		{
			Globals global = CSVManager.Tables.GetGlobalsWithName(name);
			return global != null && global.NumberValue != 0 ? global.NumberValue : fallback;
		}
		catch
		{
			return fallback;
		}
	}

	// NpcDataMessage's four hardcoded event tiles keep their event battles and
	// boss labels — never rebind them to a family row.
	private static bool IsEventOverriddenTile(int tileIndex)
	{
		return tileIndex == ClientAvatar.DrTTropicalTile || tileIndex == ClientAvatar.DrTVolcanoTile ||
			tileIndex == 14848 || tileIndex == ClientAvatar.GearheartTile;
	}

	// Exactly what the client renders for the row: the texts.csv English of
	// its TID, or — live-verified — the RAW TID when the key is not in
	// texts.csv (getString returns the key). Only a missing TID column falls
	// back to the csv name.
	private static string ClientNameFor(Npcs npc)
	{
		if (!string.IsNullOrEmpty(npc?.TID))
		{
			string text = ClientTexts.Get(npc.TID);
			return text.Length > 0 ? text : npc.TID;
		}
		return npc?.Name ?? "?";
	}

	// Whether client_ui_name came from a real texts.csv row or is the raw TID.
	private static string TidSourceNote(Npcs npc)
	{
		if (string.IsNullOrEmpty(npc?.TID))
		{
			return "no TID";
		}
		return ClientTexts.Get(npc.TID).Length > 0 ? npc.TID : $"raw TID {npc.TID} (no texts.csv row)";
	}

	private static string OutpostResourceLabel(int subtype)
	{
		switch (subtype)
		{
			case 2:
				return "stone";
			case 3:
				return "metal";
			default:
				return "wood";
		}
	}

	// The npcs.csv row whose LevelFile equals the node's — the same match
	// NpcDataMessage uses to pick the NpcData row a battle on the tile loads.
	private static int NpcRowForLevelFile(string levelFile, out Npcs npc)
	{
		DataTable npcs = CSVManager.Tables.DataTables[17];
		for (int i = 0; i < npcs.Datas.Count; i++)
		{
			if (((Npcs)npcs.Datas[i]).LevelFile == levelFile)
			{
				npc = (Npcs)npcs.Datas[i];
				return i;
			}
		}
		npc = null;
		return -1;
	}

	// NpcDataMessage's hardcoded event-tile overrides: four boss tiles load an
	// event NpcData row instead of the one their LevelFile points at.
	private static string EventOverrideNote(int tileIndex)
	{
		int gid = tileIndex == ClientAvatar.DrTTropicalTile ? 17000336
			: tileIndex == ClientAvatar.DrTVolcanoTile ? 17000387
			: tileIndex == 14848 ? 17000693
			: tileIndex == 28416 ? 17000594
			: 0;
		if (gid == 0)
		{
			return string.Empty;
		}
		DataTable npcs = CSVManager.Tables.DataTables[17];
		int row = gid - 17000000;
		if (row >= 0 && row < npcs.Datas.Count)
		{
			Npcs npc = (Npcs)npcs.Datas[row];
			return $" [battle override -> gid {gid} '{ClientNameFor(npc)}' ({npc.TID})]";
		}
		return $" [battle override -> gid {gid}]";
	}

	internal int GetExploredRegionCount()
	{
		return exploredRegions.Count;
	}

	internal bool TryGetDeepseaSite(int tileIndex, out Regions region, out int regionIndex, out int nodeIndex)
	{
		region = null;
		regionIndex = tileIndex >> 8;
		nodeIndex = tileIndex & 255;
		DataTable dataTable = CSVManager.Tables.Get(38);
		if (regionIndex < 0 || regionIndex >= (dataTable?.Datas.Count ?? 0) || !IsRegionExplored(regionIndex))
		{
			return false;
		}
		region = dataTable.Datas[regionIndex] as Regions;
		return region?.Nodes != null && nodeIndex >= 0 && nodeIndex < region.Nodes.Length &&
			string.Equals(region.Nodes[nodeIndex], "deepsea", StringComparison.Ordinal);
	}

	internal int GetDeepseaCompletedMissionMask(int tileIndex)
	{
		return deepseaCompletedMissionMasks.TryGetValue(tileIndex, out int mask) ? mask & 63 : 0;
	}

	internal bool IsDeepseaTileExhausted(int tileIndex)
	{
		return deepseaExhaustedTiles.Contains(tileIndex);
	}

	internal void StartDeepseaMission(int tileIndex, int missionIndex, int durationSeconds, int missionsLeft,
		int clientNow, int serverNow)
	{
		DeepseaMissionTileIndex = tileIndex;
		DeepseaMissionIndex = missionIndex;
		DeepseaMissionProgressA = checked(clientNow + durationSeconds);
		DeepseaMissionProgressB = durationSeconds;
		DeepseaMissionProgressC = Math.Max(0, missionsLeft);
		DeepseaMissionServerEndUnix = checked(serverNow + durationSeconds);
		MutationCounter = NextMutationCounter(MutationCounter);
	}

	internal void FinishDeepseaMissionImmediately(int clientNow, int serverNow)
	{
		DeepseaMissionProgressA = clientNow;
		DeepseaMissionServerEndUnix = serverNow;
		MutationCounter = NextMutationCounter(MutationCounter);
	}

	internal int ClaimDeepseaMission(int missionQuota)
	{
		int completedCount = 0;
		if (DeepseaMissionTileIndex >= 0)
		{
			int mask = GetDeepseaCompletedMissionMask(DeepseaMissionTileIndex) | (1 << Math.Max(0, DeepseaMissionIndex));
			deepseaCompletedMissionMasks[DeepseaMissionTileIndex] = mask & 63;
			for (int m = 0; m < 6; m++)
			{
				if ((mask & (1 << m)) != 0)
				{
					completedCount++;
				}
			}
			if (completedCount >= missionQuota)
			{
				deepseaExhaustedTiles.Add(DeepseaMissionTileIndex);
			}
		}
		DeepseaMissionTileIndex = -1;
		DeepseaMissionIndex = -1;
		DeepseaMissionProgressA = 0;
		DeepseaMissionProgressB = 0;
		DeepseaMissionProgressC = 0;
		DeepseaMissionServerEndUnix = 0;
		MutationCounter = NextMutationCounter(MutationCounter);
		return completedCount;
	}

	internal int GetDeepseaRemainingSeconds(int clientNow, int serverNow)
	{
		if (DeepseaMissionTileIndex < 0)
		{
			return 0;
		}
		if (DeepseaMissionServerEndUnix > 0)
		{
			return Math.Max(0, DeepseaMissionServerEndUnix - serverNow);
		}
		return Math.Max(0, DeepseaMissionProgressA - clientNow);
	}

	private static int[] GetOrBuildValidRegionRowIndices()
	{
		if (_validRegionRowIndices != null)
		{
			return _validRegionRowIndices;
		}
		DataTable dataTable = CSVManager.Tables.Get(38);
		if (dataTable == null)
		{
			return _validRegionRowIndices = Array.Empty<int>();
		}
		List<int> list = new List<int>();
		for (int i = 0; i < dataTable.Datas.Count; i++)
		{
			if (dataTable.Datas[i] is Regions region && !string.IsNullOrEmpty(region.Name))
			{
				list.Add(i);
			}
		}
		_validRegionRowIndices = list.ToArray();
		string dump = "validIndices[0..29] = [";
		for (int j = 0; j < 30 && j < _validRegionRowIndices.Length; j++)
		{
			if (j > 0) dump += ",";
			dump += _validRegionRowIndices[j].ToString();
		}
		dump += "] (cnt=" + _validRegionRowIndices.Length + ")";
		Logger.WriteDebug(dump);
		return _validRegionRowIndices;
	}

	private void Normalize(HomeBaseManager homeBaseManager)
	{
		LogDeepseaFixMarker();
		int priorTile = DeepseaMissionTileIndex;
		if (priorTile >= 0)
		{
			Regions siteRegion = null;
			int siteRegionIndex = priorTile >> 8;
			int siteNodeIndex = priorTile & 255;
			string siteNodeName = siteRegion?.Nodes != null && siteNodeIndex >= 0 && siteNodeIndex < siteRegion.Nodes.Length
				? siteRegion.Nodes[siteNodeIndex]
				: "<none>";
			if (TryGetDeepseaSite(priorTile, out siteRegion, out siteRegionIndex, out siteNodeIndex))
			{
				Logger.WriteDebug($"[Deepsea][Normalize] KEEP dive tile={priorTile} (csv row {siteRegionIndex}, node {siteNodeIndex} = '{siteRegion?.Nodes[siteNodeIndex]}').");
			}
			else
			{
				Logger.WriteDebug($"[Deepsea][Normalize] WILL CLEAR dive tile={priorTile} (csv row {siteRegionIndex}, node {siteNodeIndex} = '{siteNodeName}').");
			}
		}
		int[] validIndices = GetOrBuildValidRegionRowIndices();
		for (int num = exploredRegions.Count - 1; num >= 0; num--)
		{
			if (Array.IndexOf(validIndices, exploredRegions[num]) < 0)
			{
				exploredRegions.RemoveAt(num);
			}
		}
		exploredRegions.Sort();
		if (exploredRegions.Count == 0 && validIndices.Length > 0)
		{
			SeedExploredRegions(homeBaseManager);
		}
		if (ExploringRegionIndex < -1 || ExploringRegionIndex >= validIndices.Length)
		{
			ExploringRegionIndex = -1;
		}
		if (DeepseaMissionTileIndex < -1 ||
			(DeepseaMissionTileIndex >= 0 && !TryGetDeepseaSite(DeepseaMissionTileIndex, out _, out _, out _)))
		{
			DeepseaMissionTileIndex = -1;
		}
		if (priorTile >= 0 && DeepseaMissionTileIndex == -1)
		{
			Logger.WriteDebug($"[Deepsea][Normalize] CLEARED stale dive tile={priorTile}.");
		}
		if (DeepseaMissionTileIndex == -1)
		{
			DeepseaMissionIndex = -1;
			DeepseaMissionProgressA = 0;
			DeepseaMissionProgressB = 0;
			DeepseaMissionProgressC = 0;
			DeepseaMissionServerEndUnix = 0;
		}
		if (DeepseaMissionTileIndex >= 0 && DeepseaMissionIndex >= 0 && DeepseaMissionIndex < 6)
		{
			int activeBit = 1 << DeepseaMissionIndex;
			int activeMask = GetDeepseaCompletedMissionMask(DeepseaMissionTileIndex);
			if ((activeMask & activeBit) != 0)
			{
				deepseaCompletedMissionMasks[DeepseaMissionTileIndex] = activeMask & ~activeBit & 63;
				Logger.WriteDebug($"[Deepsea][Normalize] removed completed-mask bit of ACTIVE dive (tile={DeepseaMissionTileIndex}, mission={DeepseaMissionIndex}); mask now={activeMask & ~activeBit & 63}.");
			}
		}
		if (IsDeepseaAutoSettleEnabled() && DeepseaMissionTileIndex >= 0)
		{
			int serverNow = ClientTimeManager.GetServerUnixTime();
			int remaining = GetDeepseaRemainingSeconds(serverNow, serverNow);
			if (remaining <= 0)
			{
				Logger.WriteDebug($"[Deepsea][AutoSettle] finished dive detected (tile={DeepseaMissionTileIndex}, mission={DeepseaMissionIndex}, remaining={remaining}s). Settling dive: clearing active dive so the client opens a fresh mission picker.");
				DeepseaMissionTileIndex = -1;
				DeepseaMissionIndex = -1;
				DeepseaMissionProgressA = 0;
				DeepseaMissionProgressB = 0;
				DeepseaMissionProgressC = 0;
				DeepseaMissionServerEndUnix = 0;
			}
		}
		int[] staleMaskTiles = new int[deepseaCompletedMissionMasks.Keys.Count];
		deepseaCompletedMissionMasks.Keys.CopyTo(staleMaskTiles, 0);
		int prunedMasks = 0;
		foreach (int staleTile in staleMaskTiles)
		{
			if (deepseaCompletedMissionMasks[staleTile] == 0 || !TryGetDeepseaSite(staleTile, out _, out _, out _))
			{
				deepseaCompletedMissionMasks.Remove(staleTile);
				prunedMasks++;
			}
		}
		int prunedExhausted = deepseaExhaustedTiles.RemoveWhere(staleTile => !TryGetDeepseaSite(staleTile, out _, out _, out _));
		if (prunedMasks > 0 || prunedExhausted > 0)
		{
			Logger.WriteDebug($"[Deepsea][Normalize] pruned {prunedMasks} completed-mask(s) and {prunedExhausted} exhausted tile(s) with no deep-sea node; masks left={deepseaCompletedMissionMasks.Count}.");
		}
	}

	private void SeedExploredRegions(HomeBaseManager homeBaseManager)
	{
		exploredRegions.Clear();
		int[] validIndices = GetOrBuildValidRegionRowIndices();
		DataTable dataTable = CSVManager.Tables.Get(38);
		for (int i = 0; i < validIndices.Length; i++)
		{
			int csvRow = validIndices[i];
			if (dataTable?.Datas[csvRow] is Regions region && region.ExplorationOrder == 0)
			{
				AddExploredRegion(csvRow);
			}
		}
		if (exploredRegions.Count == 0 && validIndices.Length > 0)
		{
			AddExploredRegion(validIndices[0]);
		}
	}

	// Internal so ClientAvatar.ResolveSafeCurrentEventIndex can validate the
	// current-event commodity against this account's map before it is encoded.
	internal bool IsRegionExplored(int regionIndex)
	{
		return exploredRegions.BinarySearch(regionIndex) >= 0;
	}

	private void AddExploredRegion(int regionIndex)
	{
		if (regionIndex < 0)
		{
			return;
		}
		int num = exploredRegions.BinarySearch(regionIndex);
		if (num < 0)
		{
			exploredRegions.Insert(~num, regionIndex);
		}
	}

	private void EncodeNode(List<byte> list, int regionIndex, int nodeIndex, Regions region, long playerId, int pvpTile, bool activateHammerman, int hammermanStage,
		bool activateDrTEvent, int drtStage, bool activateGearheart, int gearheartStage, int npcSkill)
	{
		string nodeName = region?.Nodes?[nodeIndex] ?? string.Empty;
		int tileIndex = (regionIndex << 8) | nodeIndex;
		if (activateHammerman && regionIndex == HammermanRegionIndex && nodeIndex == HammermanNodeIndex &&
			string.Equals(nodeName, HammermanNodeName, StringComparison.Ordinal))
		{
			EncodeActiveHammermanNode(list, hammermanStage);
			Logger.Write($"Hammerman Strikes Back: encoded active fleet map node 14 at region 0, node 5, stage {hammermanStage}.");
			return;
		}
		if (activateDrTEvent && regionIndex == DrTRegionIndex && nodeIndex == DrTNodeIndex &&
			string.Equals(nodeName, DrTNodeName, StringComparison.Ordinal))
		{
			EncodeActiveDrTEventNode(list, regionIndex, nodeIndex, drtStage);
			Logger.Write($"Dr. T: encoded active stage map node 3 at region {regionIndex}, node {nodeIndex}, stage {drtStage}.");
			return;
		}
		if (activateGearheart && regionIndex == GearheartRegionIndex && nodeIndex == GearheartNodeIndex &&
			string.Equals(nodeName, GearheartNodeName, StringComparison.Ordinal))
		{
			EncodeActiveGearheartNode(list, regionIndex, nodeIndex, gearheartStage);
			Logger.Write($"Gearheart: encoded War Factory map node 8 at region {regionIndex}, node {nodeIndex}, stage {gearheartStage}.");
			return;
		}
		// The placed PvP target: an ordinary npc_base tile whose owner is a REAL
		// saved avatar (PvpTargetStore). Type 1 with the try_23 marker law in
		// node+0x44 (nodeIndex alive, -2 destroyed) is exactly what the client's
		// map/replay code expects from a player base; the owner id in node+0x60
		// is what an attack on the tile targets (AttackPlayerCommand 14106), and
		// the enemy home itself is served by EnemyHomeDataMessage from the
		// opponent's pp save.
		if (tileIndex == pvpTile && string.Equals(nodeName, "npc_base", StringComparison.Ordinal))
		{
			long opponentId = PvpTargetStore.OpponentFor(playerId, tileIndex);
			bool destroyed = PvpTargetStore.IsDestroyed(playerId, tileIndex);
			EncodePvpTargetNode(list, regionIndex, nodeIndex, opponentId, destroyed);
			return;
		}
		// npc tiles carry their bound npcs row's TID as the node string:
		// PlayerMapItem::setName (type 3/4) labels the island with
		// getString(node string), so after relogin — when the client's own
		// explore-reveal binding is gone — this string IS the island name
		// ('TID_NPC_BASE' -> "Empire Base", raw TIDs like 'playerbase'
		// verbatim). Live-tested with the csv name sent instead: every npc
		// tile read back as "npc_base" after logout+login. The event-overridden
		// boss tiles keep their csv node name.
		bool isNpcTile = (string.Equals(nodeName, "npc_base", StringComparison.Ordinal) ||
			string.Equals(nodeName, "npc_outpost", StringComparison.Ordinal)) && !IsEventOverriddenTile(tileIndex);
		Npcs boundNpc = null;
		int boundRow;
		if (isNpcTile)
		{
			// Persisted reveal binding first (stable across pool depletion);
			// unbound tiles (explored pre-mirror) derive seen-ignored, which is
			// equally stable and matches what the migration seed computed.
			if (!tileNpcBindings.TryGetValue(tileIndex, out boundRow))
			{
				boundRow = NpcRowForTile(region, regionIndex, nodeIndex, nodeName, npcSkill, null, out boundNpc, out _);
			}
			if (boundRow >= 0 && boundNpc == null)
			{
				boundNpc = (Npcs)CSVManager.Tables.DataTables[17].Datas[boundRow];
			}
		}
		else
		{
			boundRow = -1;
		}
		list.AddInt(regionIndex);
		list.AddInt(nodeIndex);
		list.AddString(boundRow >= 0 && !string.IsNullOrEmpty(boundNpc.TID) ? boundNpc.TID : nodeName ?? string.Empty);
		// The five bundle ints ARE the tile's loot: LogicMapNode::decode
		// (0x2eea8a) reads them into the node's embedded LogicResourceBundle and
		// LogicGameMode::setLootForAttacker (0x2f7164) uses that bundle as the
		// battle's normal resource loot; bonus-drop icons use separate native rolls. Order
		// is resources.csv row order: Diamonds, gold, wood, stone, iron. Only
		// npc_base tiles carry loot; see NpcTileLoot.
		bool isNpcBase = string.Equals(nodeName, "npc_base", StringComparison.Ordinal);
		int[] tileLoot = isNpcBase ? NpcTileLoot.ForTile(tileIndex) : null;
		for (int i = 0; i < ResourceBundleCount; i++)
		{
			list.AddInt(tileLoot != null && i < tileLoot.Length ? tileLoot[i] : 0);
		}
		if (tileLoot != null && tileLoot[1] + tileLoot[2] + tileLoot[3] + tileLoot[4] > 0)
		{
			Logger.WriteDebug($"[NpcTileLoot] tile {tileIndex} loot g/w/s/i = {NpcTileLoot.Describe(tileLoot)}.");
		}
		bool isDeepsea = string.Equals(nodeName, "deepsea", StringComparison.Ordinal);
		MapNodeType nodeType = isDeepsea && IsDeepseaTileExhausted(tileIndex)
			? MapNodeType.Node0D
			: MapNodeTypeFromName(nodeName);
		list.AddInt((int)nodeType);
		list.AddInt(GetNodeSubtype(region, nodeIndex, nodeName));
		list.AddBool(false);
		list.AddInt(0);
		list.AddInt(isDeepsea ? GetDeepseaCompletedMissionMask(tileIndex) : regionIndex);
		// Native node+0x58 is the per-building bonus-roll seed. A constant zero
		// repeated identical drops on every base. Keep the encounter's existing
		// procedural seed stable across scouting/retries and change it on a win.
		list.AddInt(isNpcBase ? NpcBaseGenerationManager.SeedFor(tileIndex) : 0);
		list.AddString(null);
		list.AddInt(0);
	}

	private int GetEncodedDeepseaEndTime(ClientAvatar avatar)
	{
		if (DeepseaMissionTileIndex < 0 || DeepseaMissionServerEndUnix <= 0)
		{
			return DeepseaMissionProgressA;
		}
		int serverNow = ClientTimeManager.GetServerUnixTime();
		int clientNow = ClientTimeManager.GetClientUnixTime(avatar?.UserID ?? 0L);
		return checked(clientNow + Math.Max(0, DeepseaMissionServerEndUnix - serverNow));
	}

	private static void EncodeActiveHammermanNode(List<byte> list, int hammermanStage)
	{
		// This mirrors LogicEventManager::spawnEventNpc for a player-defence
		// event. The patched 30.125 client preserves type 14 when
		// LogicPlayerMap::fixEventNode refreshes the archipelago.
		list.AddInt(0);
		list.AddInt(0);
		list.AddString(string.Empty);
		for (int i = 0; i < ResourceBundleCount; i++)
		{
			list.AddInt(0);
		}
		list.AddInt((int)MapNodeType.Node0E);
		list.AddInt(hammermanStage); // native defence-node subtype is the stage
		list.AddBool(false);
		list.AddInt(-1);
		list.AddInt(hammermanStage);
		list.AddInt(0);
		list.AddString(null);
		list.AddInt(HammermanTestUnixTime);
	}

	// Mirrors LogicEventManager::spawnEventNpc's addElement for an attack-event
	// stage node (libg 0x2d7a80): node type 3, subtype -(stage+3), name = the
	// event TID. The client rebuilds everything stage-related from that
	// subtype, which LogicEventManager::getProgress reads back as
	// abs(subtype)-3 = stage:
	//   * PlayerMapItem::updateLevel (0x257814) type 3 ->
	//     LogicPlayerMap::getNpcExpLevel (0x2f13fc) event branch ->
	//     getClosestNpcWithDefenseValue(getDefenseValue(...))->getExpLevel(),
	//     so the map badge shows from the FIRST view (a type-8 unique_npc node
	//     instead shows the dummy row's ExpLevel 0 and keeps the badge hidden
	//     until the first post-battle updateNodeLevel rewrites node+0x54);
	//   * PlayerMapItem::setName (0x256490) type 3 -> StringTable::getString
	//     ("TID_EVENT_1" -> "Dr. T Stage <number>");
	//   * LogicGameMode::loadNpcAttackState (0x2f61f8) with subtype <= -3 ->
	//     handleEventLevel(stage) (0x2f63b4) -> generateDrTerrorLevel, which
	//     scales the dummy island NpcDataMessage loads by the stage.
	// The client keeps such a node only while commodity 17000004 names the
	// matching event row: LogicPlayerMap::fixEvents (0x2f36ac) skips the
	// current event's row and every row sharing its tile, and rewrites every
	// other event row's node to a placeholder — ClientAvatar.Encode therefore
	// states DrTEventIndex there.
	private static void EncodeActiveDrTEventNode(List<byte> list, int regionIndex, int nodeIndex, int drtStage)
	{
		list.AddInt(regionIndex);
		list.AddInt(nodeIndex);
		list.AddString(DrTTID);
		for (int i = 0; i < ResourceBundleCount; i++)
		{
			list.AddInt(0);
		}
		list.AddInt((int)MapNodeType.Npc);
		list.AddInt(-3 - drtStage);
		list.AddBool(false);
		// Node field 0x54 is the number the in-battle header draws for an
		// event-generated level (HUD::enterGame 0x2158ea). spawnEventNpc leaves
		// it 0; the stage itself is the value the player expects to see next to
		// "Dr. T Stage" from the first attack on.
		list.AddInt(drtStage);
		list.AddInt(regionIndex);
		list.AddInt(0);
		list.AddString(null);
		list.AddInt(0);
	}

	// The War Factory keeps the stock unique_npc_gearheart encoding (type 8,
	// boss-kind subtype 3 from GetNodeSubtype) and states the stage in the
	// node's own 0x54 field:
	//   * On the map, the patched PlayerMapItem::updateLevel (0x257814) reads
	//     0x54 for type 8 (the TST mask drops bit 8, so type 8 leaves the
	//     getNpcExpLevel branch) and draws the number as the level badge;
	//   * In battle, HUD::enterGame (0x2158ea) draws the same field next to
	//     the "War Factory" title.
	// 0x54 is also what the client's own updateNodeLevel rewrites after each
	// battle, so the next OwnHomeData simply re-states the server's value.
	private static void EncodeActiveGearheartNode(List<byte> list, int regionIndex, int nodeIndex, int gearheartStage)
	{
		list.AddInt(regionIndex);
		list.AddInt(nodeIndex);
		list.AddString(GearheartNodeName);
		for (int i = 0; i < ResourceBundleCount; i++)
		{
			list.AddInt(0);
		}
		list.AddInt((int)MapNodeType.UniqueNpc);
		list.AddInt(GetNodeSubtype(null, nodeIndex, GearheartNodeName));
		list.AddBool(false);
		list.AddInt(gearheartStage);
		list.AddInt(regionIndex);
		list.AddInt(0);
		list.AddString(null);
		list.AddInt(0);
	}

	// The login-blob face of the placed PvP target. Field order is
	// LogicMapNode::decode (0x2eea8a), the same list the normal node path
	// writes, with the type-1 overrides:
	//   * node type 1 (PlayerBase) — the patched client renders the tile as an
	//     enemy player base and offers scout/attack;
	//   * node+0x44 = the try_23 marker law: the node's position inside its
	//     region while alive, -2 once destroyed. -2 is exactly what arms the
	//     map popup's "Find new opponent" button (LogicRematchMakePlayerCommand,
	//     client command 598);
	//   * node+0x60 = the owner's real user id — the target id the client sends
	//     in AttackPlayerCommand (14106) when the tile is attacked, served from
	//     the owner's pp save by EnemyHomeDataMessage;
	//   * node+0x0c = the owner's display name — the same string the
	//     rematch's AddMapTileCommand sends as TileName, so the map label and
	//     the mid-session replacement label agree.
	// The bundle stays zeroed (PvP loot display is the defender's business, not
	// the tile's) and the bonus-roll seed +0x58 stays 0 (no npc generation).
	private static void EncodePvpTargetNode(List<byte> list, int regionIndex, int nodeIndex, long opponentId, bool destroyed)
	{
		string ownerName = PvpTargetStore.OpponentName(opponentId);
		list.AddInt(regionIndex);
		list.AddInt(nodeIndex);
		list.AddString(ownerName ?? string.Empty);
		for (int i = 0; i < ResourceBundleCount; i++)
		{
			list.AddInt(0);
		}
		list.AddInt((int)MapNodeType.PlayerBase);
		list.AddInt(destroyed ? -2 : nodeIndex);
		list.AddBool(false);
		list.AddInt(0);
		list.AddInt(regionIndex);
		list.AddInt(0);
		list.AddString(null);
		list.AddInt((int)opponentId);
		Logger.Write($"[PvpTarget] login blob: tile {(regionIndex << 8) | nodeIndex} encoded as a " +
			$"{(destroyed ? "DESTROYED (marker -2, Find-new-opponent armed)" : "live")} player base of " +
			$"{opponentId} '{ownerName}'.");
	}

	private static int GetNodeSubtype(Regions region, int nodeIndex, string nodeName)
	{
		// For unique_npc nodes the subtype is the boss kind, exactly what
		// libg LogicRegionData::getNodeNpcTypeFromString (0x2d2d20) derives
		// from the name suffix: hammerman=1, drt=2, gearheart=3.
		if (nodeName != null && nodeName.StartsWith("unique_npc_", StringComparison.Ordinal))
		{
			if (nodeName.EndsWith("drt", StringComparison.Ordinal))
			{
				return 2;
			}
			if (nodeName.EndsWith("gearheart", StringComparison.Ordinal))
			{
				return 3;
			}
			if (nodeName.EndsWith("hammerman", StringComparison.Ordinal))
			{
				return 1;
			}
			return 0;
		}

		if (!string.Equals(nodeName, "npc_outpost", StringComparison.Ordinal))
		{
			return nodeIndex;
		}

		// LogicMapNode offset 0x44 is the producing resource for an NPC
		// outpost, not its position inside the region. PlayerMapItem accepts
		// exactly 1=wood, 2=stone, or 3=metal and aborts on any other value.
		string levelFile = null;
		if (region?.LevelFile != null && nodeIndex >= 0 && nodeIndex < region.LevelFile.Length)
		{
			levelFile = region.LevelFile[nodeIndex];
		}
		if (!string.IsNullOrEmpty(levelFile))
		{
			if (levelFile.IndexOf("/stone_", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return 2;
			}
			if (levelFile.IndexOf("/metal_", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return 3;
			}
		}
		return 1;
	}

	private static MapNodeType MapNodeTypeFromName(string nodeName)
	{
		// libg LogicRegionData::getNodeTypeFromString (0x2d2c44) types every
		// name with the "unique_npc" prefix as 8 — the Dr. T / Hammerman /
		// Gearheart boss bases. The old Node0B fallback sent 11 for them, a
		// value the client's own parser can never produce (it aborts on
		// unknown names), and the map screen crashed on it — region 23
		// ("unique_npc_drt") is the first unique_npc a player explores.
		if (nodeName != null && nodeName.StartsWith("unique_npc", StringComparison.Ordinal))
		{
			return MapNodeType.UniqueNpc;
		}
		return nodeName switch
		{
			"home" => MapNodeType.Home,
			"player_base" => MapNodeType.PlayerBase,
			"playerbase" => MapNodeType.PlayerBase,
			"player_outpost" => MapNodeType.PlayerOutpost,
			"npc_base" => MapNodeType.Npc,
			"npc_outpost" => MapNodeType.NpcOutpost,
			"home_outpost" => MapNodeType.HomeOutpost,
			"treasure" => MapNodeType.Treasure,
			"liberated" => MapNodeType.Liberated,
			"treasure_empty" => MapNodeType.TreasureEmpty,
			"deepsea" => MapNodeType.Deepsea,
			"defence_event" => MapNodeType.DefenseEvent,
			"megabase_event" => MapNodeType.MegabaseEvent,
			_ => MapNodeType.Node0B,
		};
	}

	private static int NextMutationCounter(int currentValue)
	{
		if (currentValue >= 999)
		{
			return 0;
		}
		return currentValue + 1;
	}
}
