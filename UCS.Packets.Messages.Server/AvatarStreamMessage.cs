using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Database;
using UCS.Helpers.List;
using UCS.Logic.Manager;
using UCS.Logic.StreamEntry;

namespace UCS.Packets.Messages.Server;

internal class AvatarStreamMessage : Message
{
	internal long StreamType = 1;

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
		int unreadCount = 0;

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
				entriesData.AddRange(entry.Encode);
				entryCount++;
				if (activity.IsImportant)
					unreadCount++;
			}
			catch
			{
				// Skip malformed entries saved with the old schema.
			}
		}

		if (entryCount == 0)
		{
			JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
			List<byte> payload = TestValueManager.ReadJToken(jObject["AvatarStreamEntry_test"]);
			if (payload.Count > 0)
			{
				Data.AddRange(payload);
				return;
			}

			Data.AddInt(0);
			Data.AddInt(0);
			return;
		}

		Data.AddInt(unreadCount);
		Data.AddInt(entryCount);
		Data.AddRange(entriesData);
	}
}
