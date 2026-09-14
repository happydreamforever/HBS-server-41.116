using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Logic.StreamEntry;
using UCS.Packets;

namespace UCS.Logic.Manager;

internal static class ActivityReplayManager
{
	internal const long TestPlayerId = 100026L;
	internal const long TestReplayId = 1919810L;
	internal const long PvpReplayId = 1919811L;
	internal const string ReplayFilePath = "Config/activity_replay.json";
	internal const string PvpReplayFilePath = "Config/activity_replay_pvp.json";

	internal static bool IsTestPlayer(Device device)
	{
		return device?.Player?.Avatar != null && device.Player.Avatar.UserID == TestPlayerId;
	}

	internal static bool TryCreateTestEntries(Device device, out List<AvatarStreamEntry> entries, out string error)
	{
		entries = null;
		error = null;
		if (!IsTestPlayer(device))
		{
			return false;
		}

		long now = TimeManager.getLocalTimeStamp();
		entries = new List<AvatarStreamEntry>
		{
			CreateDefenseEntry(
				device,
				PvpReplayId,
				now,
				"Rival Raider",
				attackerLevel: 35,
				attackerMedals: 120,
				scoreChange: -2,
				hammerman: false),
			CreateDefenseEntry(
				device,
				TestReplayId,
				now - 120,
				"Lt. Hammerman",
				attackerLevel: 60,
				attackerMedals: 0,
				scoreChange: 0,
				hammerman: true)
		};
		return true;
	}

	private static AvatarStreamEntry CreateDefenseEntry(
		Device device,
		long replayId,
		long creationTimeStamp,
		string attackerName,
		int attackerLevel,
		int attackerMedals,
		int scoreChange,
		bool hammerman)
	{
		return new DefenseLogAvatarStreamEntry
		{
			EntryID = replayId,
			CreationTimeStamp = creationTimeStamp,
			HasEntryId = true,
			IsRemoved = false,
			IsNew = true,
			BattleReport = new BattleReportData
			{
				ReportKey = 1024,
				ReportJson = $"{{\"l1\":[],\"st\":{{\"o\":false,\"td\":false,\"h\":{hammerman.ToString().ToLowerInvariant()}}},\"un\":[],\"l\":[],\"su\":[]}}",
				Field1 = device.ClientMajorVersion,
				Field2 = device.ClientBuild,
				Field3 = device.ClientContentVersion,
				HasReplay = true,
				ReplayId = replayId
			},
			EnemyAttack = new EnemyAttackData
			{
				Stars = 1,
				ScoreChange = scoreChange,
				AttackerLevel = attackerLevel,
				AttackerMedals = attackerMedals,
				AttackerNumberOnePosCounter = 0,
				AttackerName = attackerName
			}
		};
	}

	internal static void SendTestEntriesAfterClientLoad(Device device)
	{
		if (!IsTestPlayer(device) || device.ActivityReplayEntrySent)
			return;

		if (!TryCreateTestEntries(device, out List<AvatarStreamEntry> entries, out string error))
		{
			Logger.WriteError("[ActivityReplay] could not create live test entries: " + error);
			return;
		}

		foreach (AvatarStreamEntry entry in entries)
			device.SendAvatarStreamEntry(entry, streamType: 0);

		device.ActivityReplayEntrySent = true;
		Logger.Write($"[ActivityReplay] pushed {entries.Count} replays ({PvpReplayId}, {TestReplayId}) to Battle Log stream 0 via 24412 after client load for player {TestPlayerId}.");
	}

	internal static bool TryLoadReplay(long replayId, out string replayJson, out string error)
	{
		replayJson = null;
		error = null;
		string replayFilePath;
		if (replayId == TestReplayId)
			replayFilePath = ReplayFilePath;
		else if (replayId == PvpReplayId)
			replayFilePath = PvpReplayFilePath;
		else
		{
			error = $"Replay {replayId} is not available.";
			return false;
		}

		try
		{
			string resolvedPath = ResolveReplayFilePath(replayFilePath);
			if (resolvedPath == null)
			{
				error = $"Replay file is missing. Checked the executable and working-directory Config folders for {Path.GetFileName(replayFilePath)}.";
				return false;
			}

			JObject replay = JObject.Parse(File.ReadAllText(resolvedPath));
			string[] requiredObjects = { "level", "attacker", "defender" };
			foreach (string name in requiredObjects)
			{
				if (!(replay[name] is JObject))
				{
					error = $"Replay file has no '{name}' object.";
					return false;
				}
			}
			if (!(replay["cmd"] is JArray) || replay.Value<string>("base_level") == null)
			{
				error = "Replay file is missing its command list or base_level.";
				return false;
			}

			replayJson = replay.ToString(Formatting.None);
			Logger.Write($"[ActivityReplay] loaded replay {replayId} from {resolvedPath}.");
			return true;
		}
		catch (Exception ex)
		{
			error = "Replay file could not be loaded: " + ex.Message;
			return false;
		}
	}

	private static string ResolveReplayFilePath(string replayFilePath)
	{
		string fileName = Path.GetFileName(replayFilePath);
		string[] candidates =
		{
			Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config", fileName),
			Path.GetFullPath(replayFilePath)
		};

		foreach (string candidate in candidates)
		{
			if (File.Exists(candidate))
				return candidate;
		}
		return null;
	}
}
