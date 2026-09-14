using System;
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
	internal const string ReplayFilePath = "Config/activity_replay.json";

	internal static bool IsTestPlayer(Device device)
	{
		return device?.Player?.Avatar != null && device.Player.Avatar.UserID == TestPlayerId;
	}

	internal static bool TryCreateTestEntry(Device device, out AvatarStreamEntry entry, out string error)
	{
		entry = null;
		error = null;
		if (!IsTestPlayer(device))
		{
			return false;
		}

		entry = new DefenseLogAvatarStreamEntry
		{
			EntryID = TestReplayId,
			CreationTimeStamp = TimeManager.getLocalTimeStamp(),
			HasEntryId = true,
			IsRemoved = false,
			IsNew = true,
			BattleReport = new BattleReportData
			{
				ReportKey = 1024,
				ReportJson = "{\"l1\":[],\"st\":{\"o\":false,\"td\":false,\"h\":true},\"un\":[],\"l\":[],\"su\":[]}",
				Field1 = device.ClientMajorVersion,
				Field2 = device.ClientBuild,
				Field3 = device.ClientContentVersion,
				HasReplay = true,
				ReplayId = TestReplayId
			},
			EnemyAttack = new EnemyAttackData
			{
				Stars = 1,
				ScoreChange = 0,
				AttackerLevel = 60,
				AttackerMedals = 0,
				AttackerNumberOnePosCounter = 0,
				AttackerName = "Lt. Hammerman"
			}
		};
		return true;
	}

	internal static void SendTestEntryAfterClientLoad(Device device)
	{
		if (!IsTestPlayer(device) || device.ActivityReplayEntrySent)
			return;

		if (!TryCreateTestEntry(device, out AvatarStreamEntry entry, out string error))
		{
			Logger.WriteError("[ActivityReplay] could not create live test entry: " + error);
			return;
		}

		device.SendAvatarStreamEntry(entry, streamType: 0);
		device.ActivityReplayEntrySent = true;
		Logger.Write($"[ActivityReplay] pushed replay {TestReplayId} to Battle Log stream 0 via 24412 after client load for player {TestPlayerId}.");
	}

	internal static bool TryLoadReplay(long replayId, out string replayJson, out string error)
	{
		replayJson = null;
		error = null;
		if (replayId != TestReplayId)
		{
			error = $"Replay {replayId} is not available.";
			return false;
		}

		try
		{
			string resolvedPath = ResolveReplayFilePath();
			if (resolvedPath == null)
			{
				error = $"Replay file is missing. Checked the executable and working-directory Config folders for {Path.GetFileName(ReplayFilePath)}.";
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

	private static string ResolveReplayFilePath()
	{
		string fileName = Path.GetFileName(ReplayFilePath);
		string[] candidates =
		{
			Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config", fileName),
			Path.GetFullPath(ReplayFilePath)
		};

		foreach (string candidate in candidates)
		{
			if (File.Exists(candidate))
				return candidate;
		}
		return null;
	}
}
