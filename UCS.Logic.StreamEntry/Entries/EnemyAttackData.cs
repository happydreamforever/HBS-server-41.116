using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.StreamEntry;

internal sealed class EnemyAttackData
{
	public int Stars;

	public int ScoreChange;

	public int AttackerLevel;

	public int AttackerMedals;

	public long AttackerId;

	public int AttackerNumberOnePosCounter;

	public string AttackerName = string.Empty;

	public byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddInt(Stars);
			list.AddInt(ScoreChange);
			list.AddInt(AttackerLevel);
			list.AddInt(AttackerMedals);
			list.AddInt(AttackerNumberOnePosCounter);
			list.AddString(AttackerName);
			return list.ToArray();
		}
	}

	public JObject SaveToJObject => new JObject
	{
		{ "Stars", Stars },
		{ "ScoreChange", ScoreChange },
		{ "AttackerLevel", AttackerLevel },
		{ "AttackerMedals", AttackerMedals },
		{ "AttackerId", AttackerId },
		{ "AttackerNumberOnePosCounter", AttackerNumberOnePosCounter },
		{ "AttackerName", AttackerName }
	};

	public void LoadFromJObject(JObject jobj)
	{
		Stars = jobj.Value<int>("Stars");
		ScoreChange = jobj.Value<int>("ScoreChange");
		AttackerLevel = jobj.Value<int>("AttackerLevel");
		AttackerMedals = jobj.Value<int>("AttackerMedals");
		AttackerId = jobj.Value<long>("AttackerId");
		AttackerNumberOnePosCounter = jobj.Value<int?>("AttackerNumberOnePosCounter") ?? 0;
		AttackerName = jobj.Value<string>("AttackerName") ?? string.Empty;
	}
}
