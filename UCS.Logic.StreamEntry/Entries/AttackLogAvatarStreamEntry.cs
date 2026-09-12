using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.StreamEntry;

internal class AttackLogAvatarStreamEntry : AvatarStreamEntry
{
	public BattleReportData BattleReport = new BattleReportData();

	public OwnAttackData OwnAttack = new OwnAttackData();

	public AttackLogAvatarStreamEntry()
	{
		StreamEntryType = 12;
	}

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			EncodeBase(list);
			list.AddRange(BattleReport.Encode);
			list.AddRange(OwnAttack.Encode);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["BattleReport"] = BattleReport.SaveToJObject;
			saveToJObject["OwnAttack"] = OwnAttack.SaveToJObject;
			return saveToJObject;
		}
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		BattleReport = new BattleReportData();
		BattleReport.LoadFromJObject(jobj.Value<JObject>("BattleReport") ?? new JObject());
		OwnAttack = new OwnAttackData();
		OwnAttack.LoadFromJObject(jobj.Value<JObject>("OwnAttack") ?? new JObject());
	}
}
