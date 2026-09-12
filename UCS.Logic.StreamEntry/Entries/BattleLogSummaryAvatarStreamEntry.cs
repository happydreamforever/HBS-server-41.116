using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.StreamEntry;

internal class BattleLogSummaryAvatarStreamEntry : AvatarStreamEntry
{
	public int TrophiesGained;

	public int TrophiesLost;

	public int AttacksWon;

	public int DefensesWon;

	public BattleLogSummaryAvatarStreamEntry()
	{
		StreamEntryType = 6;
	}

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			EncodeBase(list);
			list.AddInt(TrophiesGained);
			list.AddInt(TrophiesLost);
			list.AddInt(AttacksWon);
			list.AddInt(DefensesWon);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["TrophiesGained"] = TrophiesGained;
			saveToJObject["TrophiesLost"] = TrophiesLost;
			saveToJObject["AttacksWon"] = AttacksWon;
			saveToJObject["DefensesWon"] = DefensesWon;
			return saveToJObject;
		}
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		TrophiesGained = jobj.Value<int>("TrophiesGained");
		TrophiesLost = jobj.Value<int>("TrophiesLost");
		AttacksWon = jobj.Value<int>("AttacksWon");
		DefensesWon = jobj.Value<int>("DefensesWon");
	}
}
