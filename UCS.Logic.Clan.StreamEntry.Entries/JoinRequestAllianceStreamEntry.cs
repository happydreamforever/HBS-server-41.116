using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.Clan.StreamEntry.Entries;

public class JoinRequestAllianceStreamEntry : AllianceStreamEntry
{
	public string TargetName;

	public string RequestOperator;

	public int RequestState;

	public int TargetVictoryPoint;

	public int NumberOnePosCounter;

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddRange(base.Encode);
			list.AddString(TargetName);
			list.AddString(RequestOperator);
			list.AddInt(RequestState);
			list.AddInt(TargetVictoryPoint);
			list.AddInt(NumberOnePosCounter);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["TargetName"] = TargetName;
			saveToJObject["RequestOperator"] = RequestOperator;
			saveToJObject["RequestState"] = RequestState;
			saveToJObject["TargetVictoryPoint"] = TargetVictoryPoint;
			saveToJObject["NumberOnePosCounter"] = NumberOnePosCounter;
			return saveToJObject;
		}
	}

	public JoinRequestAllianceStreamEntry()
	{
		StreamEntryType = 3;
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		TargetName = jobj.Value<string>("TargetName");
		RequestOperator = jobj.Value<string>("RequestOperator");
		RequestState = jobj.Value<int>("RequestState");
		TargetVictoryPoint = jobj.Value<int>("TargetVictoryPoint");
		NumberOnePosCounter = jobj.Value<int>("NumberOnePosCounter");
	}
}
