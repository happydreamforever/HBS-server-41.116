using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files;
using UCS.Logic.DataSlots;

namespace UCS.Logic;

// Stock-csv compat: the 2026-10-14 swap replaced the extended private-server
// tables with the stock 30.125 ones. Saves written under the extended tables
// can hold gids past the stock named-row counts (extended-only troops, heroes,
// abilities, buildings). The client resolves save gids against its own csv
// tables the same way this server does (global id = table base + named-row
// index), so an out-of-range gid crashes it on base load - strip those
// entries at load time instead.
internal static class SaveSanitizer
{
	// Tables where the client's gid base provably matches this server's
	// Gamefiles map: 1 buildings, 4 characters, 8 obstacles, 12 traps,
	// 26 spells, 54 hero_abilities. Deliberately NOT validated: decos
	// (client base 275, server 18), artifacts (client base 30, server 29),
	// BoatLevel (28) and MissionCompleted (21) - no server table, and the
	// id spaces differ, so a server-side check there would strip valid
	// content instead of protecting it.
	internal static bool Resolves(int globalId, int tableKey)
	{
		if (globalId / 1000000 != tableKey)
		{
			return false;
		}
		return CSVManager.Tables?.DataTables.TryGetValue(tableKey, out DataTable table) == true
			&& globalId % 1000000 < table.Datas.Count;
	}

	// Level save (Saves/level/*.json): strip buildings/traps/obstacles
	// entries whose "data" gid no longer resolves. Mutates the live
	// jsonObject; the next SaveHomeBase persists the stripped set.
	internal static void SanitizeHomeBase(JObject home, long userId)
	{
		FilterJArray(home?["buildings"] as JArray, 1, "buildings", userId);
		FilterJArray(home?["traps"] as JArray, 12, "traps", userId);
		FilterJArray(home?["obstacles"] as JArray, 8, "obstacles", userId);
	}

	private static void FilterJArray(JArray array, int tableKey, string name, long userId)
	{
		if (array == null)
		{
			return;
		}
		for (int i = array.Count - 1; i >= 0; i--)
		{
			if (array[i] is not JObject entry)
			{
				continue;
			}
			int? gid = entry.Value<int?>("data");
			if (gid.HasValue && !Resolves(gid.Value, tableKey))
			{
				Logger.WriteWarning($"[SaveSanitizer] {name}[{i}] player {userId}: gid {gid} has no stock csv row - dropped.");
				array.RemoveAt(i);
			}
		}
	}

	// Profile slot lists (Saves/pp/*.json): drop slots whose gid no longer
	// resolves. The filtered in-memory list is what the next pp save writes.
	internal static List<DataSlot> FilterSlotList(List<DataSlot> slots, int tableKey, string name, long userId)
	{
		if (slots == null)
		{
			return slots;
		}
		for (int i = slots.Count - 1; i >= 0; i--)
		{
			if (!Resolves(slots[i].Data, tableKey))
			{
				Logger.WriteWarning($"[SaveSanitizer] {name} player {userId}: gid {slots[i].Data} has no stock csv row - dropped.");
				slots.RemoveAt(i);
			}
		}
		return slots;
	}

	// HeroSelectedAbilities pairs a character (Data, table 4) with its chosen
	// ability (Value, table 54); both must resolve.
	internal static List<DataSlot> FilterHeroSelectedAbilities(List<DataSlot> slots, long userId)
	{
		if (slots == null)
		{
			return slots;
		}
		for (int i = slots.Count - 1; i >= 0; i--)
		{
			if (!Resolves(slots[i].Data, 4) || !Resolves(slots[i].Value, 54))
			{
				Logger.WriteWarning($"[SaveSanitizer] HeroSelectedAbilities player {userId}: character {slots[i].Data} / ability {slots[i].Value} has no stock csv row - dropped.");
				slots.RemoveAt(i);
			}
		}
		return slots;
	}
}
