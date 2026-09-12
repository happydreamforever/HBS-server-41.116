using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.StreamEntry;

internal class DefenseLogAvatarStreamEntry : AvatarStreamEntry
{
	public BattleReportData BattleReport = new BattleReportData();

	public EnemyAttackData EnemyAttack = new EnemyAttackData();

	public DefenseLogAvatarStreamEntry()
	{
		StreamEntryType = 11;
	}

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			EncodeBase(list);
			list.AddRange(BattleReport.Encode);
			list.AddRange(EnemyAttack.Encode);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["BattleReport"] = BattleReport.SaveToJObject;
			saveToJObject["EnemyAttack"] = EnemyAttack.SaveToJObject;
			return saveToJObject;
		}
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		BattleReport = new BattleReportData();
		BattleReport.LoadFromJObject(jobj.Value<JObject>("BattleReport") ?? new JObject());
		EnemyAttack = new EnemyAttackData();
		EnemyAttack.LoadFromJObject(jobj.Value<JObject>("EnemyAttack") ?? new JObject());
	}
}
