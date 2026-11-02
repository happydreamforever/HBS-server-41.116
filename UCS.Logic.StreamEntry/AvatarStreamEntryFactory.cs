using System;
using Newtonsoft.Json.Linq;
using UCS.Logic.Clan.StreamEntry.Entries;

namespace UCS.Logic.StreamEntry;

internal static class AvatarStreamEntryFactory
{
	internal static AvatarStreamEntry CreateStreamEntryByType(int type)
	{
		switch (type)
		{
			case 6:
				return new BattleLogSummaryAvatarStreamEntry();
			case 10:
				return new InvasionStreamEntry();
			case 11:
				return new DefenseLogAvatarStreamEntry();
			case 12:
				return new AttackLogAvatarStreamEntry();
			// The coop battle-log family: the client's
			// AvatarStreamEntryFactory covers types 3..30, 60 and 99, and the
			// offline queue's SaveToJObject -> UniversalLoadAndCreate
			// round-trip re-creates exactly what was broadcast - a stored
			// coop entry hitting an unknown-type throw here would drop it
			// from every rejoining member's queue.
			case 30:
				return new CoopAttackStreamEntry();
			case 99:
				return new CoopMissionSummaryStreamEntry();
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
