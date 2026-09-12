using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;
using UCS.Logic.Manager;

namespace UCS.Logic.Clan.StreamEntry;

public class AllianceStreamEntry
{
	public long CreationTimeStamp = TimeManager.getLocalTimeStamp();

	public long EntryID = DateTime.UtcNow.Ticks;

	public int StreamEntryType = -1;

	public long SenderID;

	public string SenderName;

	public int SenderLevel;

	public int SenderRole;

	public bool IsPinned = false;

	public int AgeSeconds => (int)(TimeManager.getLocalTimeStamp() - CreationTimeStamp);

	public virtual byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddInt(StreamEntryType);
			list.AddLong(EntryID);
			list.AddLong(SenderID);
			list.AddLong(SenderID);
			list.AddString(SenderName);
			list.AddInt(SenderLevel);
			list.AddInt(SenderRole);
			list.AddInt(AgeSeconds);
			list.AddBool(IsPinned);
			return list.ToArray();
		}
	}

	public virtual JObject SaveToJObject => new JObject
	{
		{ "StreamEntryType", StreamEntryType },
		{ "EntryID", EntryID },
		{ "SenderID", SenderID },
		{ "SenderName", SenderName },
		{ "SenderLevel", SenderLevel },
		{ "SenderRole", SenderRole },
		{ "CreationTimeStamp", CreationTimeStamp },
		{ "IsPinned", IsPinned }
	};

	public virtual void LoadFromJObject(JObject jobj)
	{
		StreamEntryType = jobj.Value<int>("StreamEntryType");
		EntryID = jobj.Value<long>("EntryID");
		SenderID = jobj.Value<long>("SenderID");
		SenderName = jobj.Value<string>("SenderName");
		SenderLevel = jobj.Value<int>("SenderLevel");
		SenderRole = jobj.Value<int>("SenderRole");
		CreationTimeStamp = jobj.Value<long>("CreationTimeStamp");
		IsPinned = jobj.Value<bool>("IsPinned");
	}

	internal virtual void SetSender(Level player)
	{
		SenderName = player.Avatar.AvatarName;
		SenderID = player.Avatar.UserID;
		SenderRole = player.Avatar.AllianceRole;
	}
}
