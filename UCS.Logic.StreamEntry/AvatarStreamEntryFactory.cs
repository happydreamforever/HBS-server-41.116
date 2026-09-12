using System;
using Newtonsoft.Json.Linq;

namespace UCS.Logic.StreamEntry;

internal static class AvatarStreamEntryFactory
{
	internal static AvatarStreamEntry CreateStreamEntryByType(int type)
	{
		switch (type)
		{
			case 6:
				return new BattleLogSummaryAvatarStreamEntry();
			case 11:
				return new DefenseLogAvatarStreamEntry();
			case 12:
				return new AttackLogAvatarStreamEntry();
			default:
				throw new Exception($"Unknown AvatarStreamEntryType: {type}");
		}
	}

	internal static AvatarStreamEntry UniversalLoadAndCreate(JObject jobj)
	{
		int type = jobj.Value<int>("StreamEntryType");
		AvatarStreamEntry entry = CreateStreamEntryByType(type);
		entry.LoadFromJObject(jobj);
		return entry;
	}
}
