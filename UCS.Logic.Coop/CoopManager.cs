using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Database;
using UCS.Files;
using UCS.Files.CSV_Logic;
using UCS.Helpers.List;

namespace UCS.Logic.Coop;

// Represents a mission template / operation definition
public class CoopMissionConfiguration
{
	public int MissionId;
	public int Difficulty;
	public int IntelCost;
	public int BaseCount;
	public string Name;
}

// A power base instance within an active mission
public class CoopBase
{
	public int BaseId;
	public int TileIndex;
	public string LevelJson;
	public int State;            // 0 = intact, 1 = damaged, 2 = destroyed
	public int RemainingHpPercent;
	public int SabotageCount;
	public string Note;
	public int NpcGlobalId;
}

// Real-time status for an active attack
public class CoopBaseRealTime
{
	public int BaseId;
	public int RemainingHp;
	public int RemainingDefenses;
	public int AttackCount;
}

// An alliance's active mission
public class CoopMission
{
	public int MissionId;
	public int StartTime;
	public int State;    // 0 = preparation, 1 = active, 2 = ended
	public int EndTime;
	public int Difficulty;
	public int IntelCost;
	public List<CoopBase> CoopBases;
	public int RemainingSecs;
}

public static class CoopManager
{
	private const string MissionDataPath = "Config/missions_data.json";
	private const string ActiveMissionsPath = "Config/active_missions.json";

	// Hardcoded operation definitions (mission catalog)
	private static List<CoopMissionConfiguration> _configurations;
	private static readonly object _lock = new object();
	private static Dictionary<long, CoopMission> _activeMissions; // allianceId -> active mission

	public static List<CoopMissionConfiguration> GetConfigurations()
	{
		lock (_lock)
		{
			if (_configurations == null)
			{
				LoadConfigurations();
			}
			return _configurations;
		}
	}

	public static CoopMissionConfiguration GetConfiguration(int missionId)
	{
		return GetConfigurations().FirstOrDefault(c => c.MissionId == missionId);
	}

	private static void LoadConfigurations()
	{
		// Only an absent MongoDB document permits default creation. Read failures
		// must reach the caller rather than replacing the authoritative state.
		if (GameStateStore.TryReadAllText(MissionDataPath, out string json))
		{
			_configurations = JsonConvert.DeserializeObject<List<CoopMissionConfiguration>>(json)
				?? throw new JsonSerializationException("Mission configurations must contain an array.");
			Logger.Write($"[Coop] Loaded {_configurations.Count} mission configurations from MongoDB {MissionDataPath}");
			return;
		}

		// Hardcoded defaults: 5 operations with varying difficulty
		_configurations = new List<CoopMissionConfiguration>
		{
			new CoopMissionConfiguration { MissionId = 1,  Name = "Hacksaw",       Difficulty = 0, IntelCost = 5,  BaseCount = 5 },
			new CoopMissionConfiguration { MissionId = 2,  Name = "Foxtrot",       Difficulty = 1, IntelCost = 10, BaseCount = 5 },
			new CoopMissionConfiguration { MissionId = 3,  Name = "Tango",         Difficulty = 2, IntelCost = 15, BaseCount = 6 },
			new CoopMissionConfiguration { MissionId = 4,  Name = "Sour Grapes",   Difficulty = 3, IntelCost = 20, BaseCount = 6 },
			new CoopMissionConfiguration { MissionId = 5,  Name = "Stronghold",    Difficulty = 4, IntelCost = 25, BaseCount = 7 },
		};

		SaveConfigurations();
		Logger.Write($"[Coop] Created {_configurations.Count} default mission configurations");
	}

	private static void SaveConfigurations()
	{
		try
		{
			GameStateStore.WriteAllText(MissionDataPath, JsonConvert.SerializeObject(_configurations, Formatting.None));
		}
		catch
		{
			_configurations = null;
			throw;
		}
	}

	private static void LoadActiveMissions()
	{
		var missions = new Dictionary<long, CoopMission>();
		if (GameStateStore.TryReadAllText(ActiveMissionsPath, out string json))
		{
			var loaded = JsonConvert.DeserializeObject<Dictionary<string, CoopMission>>(json)
				?? throw new JsonSerializationException("Active missions must contain an object.");
			foreach (var kv in loaded)
			{
				if (long.TryParse(kv.Key, out long allianceId))
				{
					missions[allianceId] = kv.Value;
				}
			}
			Logger.Write($"[Coop] Loaded {missions.Count} active missions from MongoDB");
		}
		_activeMissions = missions;
	}

	private static void SaveActiveMissions()
	{
		var dict = new Dictionary<string, CoopMission>();
		foreach (var kv in _activeMissions)
		{
			dict[kv.Key.ToString()] = kv.Value;
		}
		try
		{
			GameStateStore.WriteAllText(ActiveMissionsPath, JsonConvert.SerializeObject(dict, Formatting.None));
		}
		catch
		{
			_activeMissions = null;
			throw;
		}
	}

	public static CoopMission GetActiveMission(long allianceId)
	{
		lock (_lock)
		{
			if (_activeMissions == null) LoadActiveMissions();
			_activeMissions.TryGetValue(allianceId, out CoopMission mission);
			return mission;
		}
	}

	public static bool StartMission(long allianceId, int missionId, out string failReason)
	{
		lock (_lock)
		{
			if (_activeMissions == null) LoadActiveMissions();
			// Check if alliance already has an active mission
			if (_activeMissions.TryGetValue(allianceId, out CoopMission existing))
			{
				if (existing.State < 2)
				{
					failReason = "already_active";
					return false;
				}
			}

			CoopMissionConfiguration config = GetConfiguration(missionId);
			if (config == null)
			{
				failReason = "invalid_mission";
				return false;
			}

			// Build the power bases from Coop NPC entries in npcs.csv
			List<CoopBase> bases = GenerateCoopBases(config);
			if (bases.Count == 0)
			{
				failReason = "no_bases_available";
				return false;
			}

			int now = (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
			CoopMission mission = new CoopMission
			{
				MissionId = missionId,
				StartTime = now,
				State = 0,  // preparation
				EndTime = now + 86400, // 24 hours
				Difficulty = config.Difficulty,
				IntelCost = config.IntelCost,
				CoopBases = bases,
				RemainingSecs = 86400
			};

			_activeMissions[allianceId] = mission;
			SaveActiveMissions();
			failReason = null;
			return true;
		}
	}

	private static List<CoopBase> GenerateCoopBases(CoopMissionConfiguration config)
	{
		List<CoopBase> bases = new List<CoopBase>();

		// Get all Coop NPC entries from npcs.csv
		List<Npcs> coopNpcs = new List<Npcs>();
		for (int i = 0; i < CSVManager.Tables.DataTables[17].Datas.Count; i++)
		{
			Npcs npc = (Npcs)CSVManager.Tables.DataTables[17].Datas[i];
			if (npc.IsCoop)
			{
				coopNpcs.Add(npc);
			}
		}

		if (coopNpcs.Count == 0)
			return bases;

		// Select a subset based on mission difficulty and base count
		int count = Math.Min(config.BaseCount, coopNpcs.Count);
		int startIdx = (config.MissionId * 7) % coopNpcs.Count;
		if (startIdx + count > coopNpcs.Count)
			startIdx = coopNpcs.Count - count;

		for (int i = 0; i < count; i++)
		{
			Npcs npc = coopNpcs[startIdx + i];
			string levelJson = "";
			try
			{
				string levelPath = "Gamefiles/" + npc.LevelFile;
				if (File.Exists(levelPath))
				{
					levelJson = File.ReadAllText(levelPath);
				}
			}
			catch
			{
				levelJson = "{}";
			}

			int npcGlobalId = i + 17000000;
			bases.Add(new CoopBase
			{
				BaseId = i,
				TileIndex = i,
				LevelJson = levelJson,
				State = 0,
				RemainingHpPercent = 100,
				SabotageCount = 0,
				Note = "",
				NpcGlobalId = npcGlobalId
			});
		}

		return bases;
	}

	public static CoopBase GetBase(long allianceId, int baseIndex)
	{
		CoopMission mission = GetActiveMission(allianceId);
		if (mission?.CoopBases == null || baseIndex < 0 || baseIndex >= mission.CoopBases.Count)
			return null;
		return mission.CoopBases[baseIndex];
	}

	public static void UpdateBase(long allianceId, int baseIndex, CoopBase updatedBase)
	{
		lock (_lock)
		{
			CoopMission mission = GetActiveMission(allianceId);
			if (mission?.CoopBases != null && baseIndex >= 0 && baseIndex < mission.CoopBases.Count)
			{
				mission.CoopBases[baseIndex] = updatedBase;
				SaveActiveMissions();
			}
		}
	}
}
