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

	// Gearheart's War Factory: regions.csv Datas row 111 ("r111") has one node,
	// "unique_npc_gearheart" at node 0 — tile 111<<8|0 = 28416. Unlike the two
	// islands above, its stage node survives fixEvents WITHOUT being the
	// current event: the client's events.csv marks the Gearheart row
	// Deprecated, and fixEvents skips Deprecated rows before ever reaching
	// fixEventNode, so no placeholder ever lands on this tile.
	private const int GearheartRegionIndex = 111;

	private const int GearheartNodeIndex = 0;

	private const string GearheartNodeName = "unique_npc_gearheart";

	private const string GearheartTID = "TID_EVENT_3";

	// The id low word the gear node must carry. LogicMapNode::decode
	// (libg 0x2eea8a) stores wire int #2 verbatim into node+8, and
	// LogicPlayerMap::getNpcData (0x2f1470) reads node+8 as a ROW INDEX into
	// the npcs table. LogicPlayerMap::isGearheartActive (0x2f3522) is exactly
	// "type 3 && getNpcData(id)->IsGearheartEvent (LogicNpcData +0xca, set by
	// createReferences 0x2cf7d0 from the IsGearheartEvent csv column)" — it
	// drives the boss art in PlayerActionMenu (the tap menu) and the
	// gearheart branches of loadNpcAttackState/getEventAttacksLeft. With the
	// positional node index 0 the node resolved npc row 0 (tutorial1, flag
	// clear), so the client fell back to the CURRENT event's boss art — Dr.
	// T. 594 is the zero-based npcs.csv row of persistent_enemybase (data
	// starts at csv line 3; line 597 - 3 = 594, matching the server's own id
	// 17000594 = 17000000 + 594 that NpcDataMessage already serves) — the
	// row the client's own spawnEventNpc would key a stock Gearheart node by
	// (events.csv DummyNpc). The id is NOT the tile: decode places nodes
	// positionally and getNode (0x2f00a0) is region<<8|position, so this
	// only reroutes the npc-row lookups.
	private const int GearheartNpcRowIndex = 594;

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

	internal static PlayerMapState LoadOrCreate(JObject avatarJson, HomeBaseManager homeBaseManager, long playerId)
	{
		PlayerMapState playerMapState = new PlayerMapState();
		JObject jObject = avatarJson?["PlayerMap"] as JObject;
		if (jObject != null)
		{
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
			{ "DeepseaUpgrading", DeepseaUpgrading }
		};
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
			for (int j = 0; j < region.Nodes.Length; j++)
			{
				EncodeNode(list, i, j, region, avatar?.UserID == HammermanTestPlayerId, avatar?.HammermanStage ?? HammermanEventProgress,
					avatar?.UserID == HammermanTestPlayerId, avatar?.DrTStage ?? DrTFirstStage,
					avatar?.UserID == HammermanTestPlayerId, avatar?.GearheartStage ?? ClientAvatar.GearheartFirstStage);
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

	internal bool TryExploreRegion(int regionId, HomeBaseManager homeBaseManager)
	{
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
		Logger.WriteDebug($"TryExploreRegion: SUCCESS - region {regionName} explored, exploredRegions=[{string.Join(",", exploredRegions)}]");
		return true;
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

	private bool IsRegionExplored(int regionIndex)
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

	private void EncodeNode(List<byte> list, int regionIndex, int nodeIndex, Regions region, bool activateHammerman, int hammermanStage,
		bool activateDrTEvent, int drtStage, bool activateGearheartEvent, int gearheartStage)
	{
		string nodeName = region?.Nodes?[nodeIndex] ?? string.Empty;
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
		if (activateGearheartEvent && regionIndex == GearheartRegionIndex && nodeIndex == GearheartNodeIndex &&
			string.Equals(nodeName, GearheartNodeName, StringComparison.Ordinal))
		{
			EncodeActiveGearheartEventNode(list, regionIndex, nodeIndex, gearheartStage);
			Logger.Write($"Gearheart: encoded active stage map node 3 at region {regionIndex}, node {nodeIndex}, stage {gearheartStage}, npc row {GearheartNpcRowIndex}.");
			return;
		}
		list.AddInt(regionIndex);
		list.AddInt(nodeIndex);
		list.AddString(nodeName ?? string.Empty);
		for (int i = 0; i < 5; i++)
		{
			list.AddInt(0);
		}
		int tileIndex = (regionIndex << 8) | nodeIndex;
		bool isDeepsea = string.Equals(nodeName, "deepsea", StringComparison.Ordinal);
		MapNodeType nodeType = isDeepsea && IsDeepseaTileExhausted(tileIndex)
			? MapNodeType.Node0D
			: MapNodeTypeFromName(nodeName);
		list.AddInt((int)nodeType);
		list.AddInt(GetNodeSubtype(region, nodeIndex, nodeName));
		list.AddBool(false);
		list.AddInt(0);
		list.AddInt(isDeepsea ? GetDeepseaCompletedMissionMask(tileIndex) : regionIndex);
		list.AddInt(0);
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
		list.AddInt(HammermanNodeIndex);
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

	// The War Factory's stage node — the identical spawnEventNpc form as
	// EncodeActiveDrTEventNode (type 3, subtype -(stage+3), name = TID_EVENT_3,
	// node+0x54 = stage for the in-battle header), replacing the type-8
	// unique_npc node the gear base was sent as. With the events.csv Gearheart
	// row marked Deprecated, LogicPlayerMap::fixEvents (0x2f36ac) skips the row
	// entirely, so the node needs no "current event" exemption to survive map
	// refreshes — the badge, the name and the generateDrTerrorLevel scaling
	// all resolve through the current DR_T_0 row exactly as the tropical
	// island's do.
	// The ONE field that must NOT copy the plain form is the id low word: a
	// stock client keys its own event node by the event row's DummyNpc row
	// (spawnEventNpc tail), and isGearheartActive + the gearheart UI branches
	// key off that npc row. So wire int #2 is GearheartNpcRowIndex, not the
	// positional node index — that is what makes the client draw Gearheart's
	// face instead of the current event's (Dr. T) on this node. Wire int #1
	// (id high word) is unread by every npc lookup and keeps regionIndex.
	private static void EncodeActiveGearheartEventNode(List<byte> list, int regionIndex, int nodeIndex, int gearheartStage)
	{
		list.AddInt(regionIndex);
		// node+8 on the client: the npcs-table row index, not the tile's node
		// position (see GearheartNpcRowIndex above).
		list.AddInt(GearheartNpcRowIndex);
		list.AddString(GearheartTID);
		for (int i = 0; i < ResourceBundleCount; i++)
		{
			list.AddInt(0);
		}
		list.AddInt((int)MapNodeType.Npc);
		list.AddInt(-3 - gearheartStage);
		list.AddBool(false);
		// The stage the battle header shows from the first attack on (the
		// plain type-8 node kept 0 here, which is what hid the number).
		list.AddInt(gearheartStage);
		list.AddInt(regionIndex);
		list.AddInt(0);
		list.AddString(null);
		list.AddInt(0);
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
