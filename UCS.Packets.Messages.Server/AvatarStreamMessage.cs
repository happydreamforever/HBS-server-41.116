using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Database;
using UCS.Helpers.List;
using UCS.Logic.Manager;
using UCS.Logic.StreamEntry;

namespace UCS.Packets.Messages.Server;

internal class AvatarStreamMessage : Message
{
	// Native BattleLogSideBar state 1 reads GameLogManager's stream-0 vector.
	// Stream 1 is the separate "Your Activity" tab.
	internal long StreamType = 0;

	public AvatarStreamMessage(Device client)
		: base(client)
	{
		Identifier = 24411;
	}

	internal override void Encode()
	{
		long avatarId = Device.Player.Avatar.UserID;
		List<AuthMongoRepository.ActivityLogEntry> activities = ActivityLogManager.GetRecentActivity(avatarId, 50);

		List<byte> entriesData = new List<byte>();
		int entryCount = 0;
		string testError = null;

		if (StreamType == 0 && Device.FirstExecuteCommandsProcessed &&
			ActivityReplayManager.TryCreateTestEntries(Device, out List<AvatarStreamEntry> testEntries, out testError))
		{
			foreach (AvatarStreamEntry testEntry in testEntries)
			{
				entriesData.AddInt(testEntry.StreamEntryType);
				entriesData.AddRange(testEntry.Encode);
				entryCount++;
			}
			Logger.Write($"[ActivityReplay] added {testEntries.Count} test replays to player {avatarId} Battle Log.");
		}
		else if (StreamType == 0 && ActivityReplayManager.IsTestPlayer(Device) &&
			!Device.FirstExecuteCommandsProcessed)
		{
			Logger.Write("[ActivityReplay] deferred test entry until client gameplay loading completes.");
		}
		else if (!string.IsNullOrEmpty(testError))
		{
			Logger.WriteError("[ActivityReplay] " + testError);
		}

		foreach (AuthMongoRepository.ActivityLogEntry activity in activities)
		{
			if (activity.EntryData == null)
				continue;

			if (activity.StreamType != 0 && activity.StreamType != StreamType)
				continue;

			try
			{
				JObject jobj = JObject.Parse(activity.EntryData);
				AvatarStreamEntry entry = AvatarStreamEntryFactory.UniversalLoadAndCreate(jobj);
				entry.EntryID = activity.Id;
				entry.CreationTimeStamp = TimeManager.getTimeStampByDateTime(activity.Timestamp);
				PrepareBattleReportVersion(entry);
				entriesData.AddInt(entry.StreamEntryType);
				entriesData.AddRange(entry.Encode);
				entryCount++;
			}
			catch
			{
				// Skip malformed entries saved with the old schema.
			}
		}

		Data.AddInt((int)StreamType);
		Data.AddInt(entryCount);
		Data.AddRange(entriesData);
		Logger.Write($"[ActivityReplay] encoded stream {StreamType} with {entryCount} entry/entries for player {avatarId}.");
	}

	private void PrepareBattleReportVersion(AvatarStreamEntry entry)
	{
		BattleReportData report = null;
		if (entry is AttackLogAvatarStreamEntry attack)
			report = attack.BattleReport;
		else if (entry is DefenseLogAvatarStreamEntry defense)
			report = defense.BattleReport;

		if (report != null)
		{
			report.Field1 = Device.ClientMajorVersion;
			report.Field2 = Device.ClientBuild;
			report.Field3 = Device.ClientContentVersion;
		}
	}
}
