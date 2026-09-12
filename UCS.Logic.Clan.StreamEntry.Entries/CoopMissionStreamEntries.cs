using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;
using UCS.Logic.Clan.StreamEntry;

namespace UCS.Logic.Clan.StreamEntry.Entries;

public class CoopMissionSummaryStreamEntry : AllianceStreamEntry
{
	public int MissionId;

	public int Difficulty;

	public int VpsGained;

	public int TotalVps;

	public int AttackCount;

	public int SabotageCount;

	public int ReportCount;

	public int NewItemsCount;

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddRange(base.Encode);
			list.AddInt(MissionId);
			list.AddInt(Difficulty);
			list.AddInt(VpsGained);
			list.AddInt(TotalVps);
			list.AddInt(AttackCount);
			list.AddInt(SabotageCount);
			list.AddInt(ReportCount);
			list.AddInt(NewItemsCount);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["MissionId"] = MissionId;
			saveToJObject["Difficulty"] = Difficulty;
			saveToJObject["VpsGained"] = VpsGained;
			saveToJObject["TotalVps"] = TotalVps;
			saveToJObject["AttackCount"] = AttackCount;
			saveToJObject["SabotageCount"] = SabotageCount;
			saveToJObject["ReportCount"] = ReportCount;
			saveToJObject["NewItemsCount"] = NewItemsCount;
			return saveToJObject;
		}
	}

	public CoopMissionSummaryStreamEntry()
	{
		StreamEntryType = 99;
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		MissionId = jobj.Value<int>("MissionId");
		Difficulty = jobj.Value<int>("Difficulty");
		VpsGained = jobj.Value<int>("VpsGained");
		TotalVps = jobj.Value<int>("TotalVps");
		AttackCount = jobj.Value<int>("AttackCount");
		SabotageCount = jobj.Value<int>("SabotageCount");
		ReportCount = jobj.Value<int>("ReportCount");
		NewItemsCount = jobj.Value<int>("NewItemsCount");
	}
}

public class CoopAttackStreamEntry : AllianceStreamEntry
{
	public int MissionId;

	public long AttackerAvatarID;

	public string AttackerName = "";

	public int AttackerLevel;

	public int AttackerScore;

	public int AttackerNumberOnePosCounter;

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddRange(base.Encode);
			list.AddInt(MissionId);
			list.AddLong(AttackerAvatarID);
			list.AddString(AttackerName ?? "");
			list.AddInt(AttackerLevel);
			list.AddInt(AttackerScore);
			list.AddInt(AttackerNumberOnePosCounter);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["MissionId"] = MissionId;
			saveToJObject["AttackerAvatarID"] = AttackerAvatarID;
			saveToJObject["AttackerName"] = AttackerName;
			saveToJObject["AttackerLevel"] = AttackerLevel;
			saveToJObject["AttackerScore"] = AttackerScore;
			saveToJObject["AttackerNumberOnePosCounter"] = AttackerNumberOnePosCounter;
			return saveToJObject;
		}
	}

	public CoopAttackStreamEntry()
	{
		StreamEntryType = 30;
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		MissionId = jobj.Value<int>("MissionId");
		AttackerAvatarID = jobj.Value<long>("AttackerAvatarID");
		AttackerName = jobj.Value<string>("AttackerName") ?? "";
		AttackerLevel = jobj.Value<int>("AttackerLevel");
		AttackerScore = jobj.Value<int>("AttackerScore");
		AttackerNumberOnePosCounter = jobj.Value<int>("AttackerNumberOnePosCounter");
	}
}
