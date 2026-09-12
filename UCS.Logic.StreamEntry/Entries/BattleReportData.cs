using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.StreamEntry;

internal sealed class BattleReportData
{
	public int ReportKey = 2563;

	public string ReportJson = "{\"l2\":[],\"st\":{\"o\":false,\"td\":false,\"h\":false,\"evp\":true},\"un\":[],\"l\":[],\"su\":[]}";

	public int Field1 = 1;

	public int Field2 = 256;

	public int Field3 = 256;

	public bool HasReplay = true;

	public int ReplayIndex;

	public long ReplayId;

	public byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddInt(ReportKey);
			list.AddString(ReportJson);
			list.AddInt(Field1);
			list.AddInt(Field2);
			list.AddInt(Field3);
			list.AddBool(HasReplay);
			list.AddInt(ReplayIndex);
			list.AddLong(ReplayId);
			return list.ToArray();
		}
	}

	public JObject SaveToJObject => new JObject
	{
		{ "ReportKey", ReportKey },
		{ "ReportJson", ReportJson },
		{ "Field1", Field1 },
		{ "Field2", Field2 },
		{ "Field3", Field3 },
		{ "HasReplay", HasReplay },
		{ "ReplayIndex", ReplayIndex },
		{ "ReplayId", ReplayId }
	};

	public void LoadFromJObject(JObject jobj)
	{
		ReportKey = jobj.Value<int>("ReportKey");
		ReportJson = jobj.Value<string>("ReportJson");
		Field1 = jobj.Value<int>("Field1");
		Field2 = jobj.Value<int>("Field2");
		Field3 = jobj.Value<int>("Field3");
		HasReplay = jobj.Value<bool>("HasReplay");
		ReplayIndex = jobj.Value<int>("ReplayIndex");
		ReplayId = jobj.Value<long>("ReplayId");
	}

	internal static BattleReportData CreateForAttack(int destructionPct, bool ownerDestroyed, bool townHallDestroyed, long replayId)
	{
		return new BattleReportData
		{
			ReportKey = 2563,
			ReportJson = BuildReportJson("l2", ownerDestroyed, townHallDestroyed, includeExtraVp: true),
			ReplayId = replayId
		};
	}

	internal static BattleReportData CreateForDefense(int destructionPct, bool ownerDestroyed, bool townHallDestroyed, long replayId)
	{
		return new BattleReportData
		{
			ReportKey = 1024,
			ReportJson = BuildReportJson("l1", ownerDestroyed, townHallDestroyed, includeExtraVp: false),
			ReplayId = replayId
		};
	}

	private static string BuildReportJson(string lootKey, bool ownerDestroyed, bool townHallDestroyed, bool includeExtraVp)
	{
		string extraVp = includeExtraVp ? ",\"evp\":true" : string.Empty;
		return $"{{\"{lootKey}\":[],\"st\":{{\"o\":{(ownerDestroyed ? "true" : "false")},\"td\":{(townHallDestroyed ? "true" : "false")},\"h\":false{extraVp}}},\"un\":[],\"l\":[],\"su\":[]}}";
	}
}
