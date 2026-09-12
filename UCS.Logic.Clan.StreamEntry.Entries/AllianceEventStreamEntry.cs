using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.Clan.StreamEntry.Entries;

public class AllianceEventStreamEntry : AllianceStreamEntry
{
	public int EventType;

	public long UnknownDouble;

	public string TargetName;

	public string DescriptionName;

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddRange(base.Encode);
			list.AddInt(EventType);
			list.AddLong(UnknownDouble);
			list.AddString(TargetName);
			list.AddString(DescriptionName);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["EventType"] = EventType;
			saveToJObject["UnknownDouble"] = UnknownDouble;
			saveToJObject["TargetName"] = TargetName;
			saveToJObject["DescriptionName"] = DescriptionName;
			return saveToJObject;
		}
	}

	public AllianceEventStreamEntry()
	{
		StreamEntryType = 4;
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		EventType = jobj.Value<int>("EventType");
		UnknownDouble = jobj.Value<long>("UnknownDouble");
		TargetName = jobj.Value<string>("TargetName");
		DescriptionName = jobj.Value<string>("DescriptionName");
	}
}
