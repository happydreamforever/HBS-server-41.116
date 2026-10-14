using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files;
using UCS.Logic.DataSlots;

namespace UCS.Logic;

// Stock-csv compat: the 2026-10-14 swap replaced the extended private-server
// tables with the stock 30.125 ones. Saves written under the extended tables
// can hold content the stock tables no longer resolve, in three shapes:
//   1. out-of-range gids (extended-only troops, heroes, abilities, buildings)
//     - the client resolves save gids against its own csv tables the same way
//     this server does (global id = table base + named-row index), so an OOR
//     gid crashes it on base load;
//   2. levels past the stock level-row counts (the extended tables allowed
//     HQ 25, boats 24, Zooka 22 ...; stock caps HQ/boat/LandingShip at 22
//     levels) - the client and this server index per-level arrays with them;
//   3. client-space refs with no server table (missions are sent key-only and
//     decoded by readDataReference - an OOR mission gid SEGVs the client).
// All three are fixed at load time; drops/clamps are logged and the next
// save persists them.
internal static class SaveSanitizer
{
	// Tables where the client's gid base provably matches this server's
	// Gamefiles map: 1 buildings, 4 characters, 8 obstacles, 12 traps,
	// 26 spells, 54 hero_abilities. Deliberately NOT validated: decos
	// (client base 275, server 18), artifacts (client base 30, server 29) -
	// the id spaces differ, so a server-table check there would strip valid
	// content instead of protecting it.
	internal static bool Resolves(int globalId, int tableKey)
	{
		return TryGetData(globalId, tableKey, out _);
	}

	private static bool TryGetData(int globalId, int tableKey, out Data data)
	{
		data = null;
		if (globalId / 1000000 != tableKey)
		{
			return false;
		}
		if (CSVManager.Tables?.DataTables.TryGetValue(tableKey, out DataTable table) != true)
		{
			return false;
		}
		int index = globalId % 1000000;
		if (index < 0 || index >= table.Datas.Count)
		{
			return false;
		}
		data = table.Datas[index];
		return true;
	}

	// Client-space tables the server does not register in CSVManager, parsed
	// straight from the same stock csvs the client mounts. A failed parse
	// disables the check (never strips on a missing file).
	private static readonly Dictionary<string, Lazy<Table>> AuxTables = new Dictionary<string, Lazy<Table>>(StringComparer.OrdinalIgnoreCase)
	{
		["missions"] = new Lazy<Table>(() => LoadTable("Gamefiles/csv/missions.csv")),
		["landing_ships"] = new Lazy<Table>(() => LoadTable("Gamefiles/csv/landing_ships.csv"))
	};

	private static Table LoadTable(string path)
	{
		try
		{
			return new Table(path);
		}
		catch
		{
			return null;
		}
	}

	// Level save (Saves/level/*.json): strip buildings/traps/obstacles
	// entries whose "data" gid no longer resolves, and clamp "lvl" into the
	// stock level-row count. Mutates the live jsonObject; the next
	// SaveHomeBase persists the stripped set.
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
			if (!gid.HasValue)
			{
				continue;
			}
			if (!TryGetData(gid.Value, tableKey, out Data data))
			{
				Logger.WriteWarning($"[SaveSanitizer] {name}[{i}] player {userId}: gid {gid} has no stock csv row - dropped.");
				array.RemoveAt(i);
				continue;
			}
			int? lvl = entry.Value<int?>("lvl");
			int max = data.LevelCount - 1;
			if (lvl.HasValue && lvl.Value > max)
			{
				Logger.WriteWarning($"[SaveSanitizer] {name}[{i}] player {userId}: gid {gid} lvl {lvl} past the stock max {max} - clamped.");
				entry["lvl"] = max;
			}
		}
	}

	// BoatsInfo is POSITIONAL: slot i is boat i's cargo (refreshBoatUnitDisplay
	// writes BoatsInfo[boat_index]). Dropping an entry would shift every boat
	// after it and index past the end - replace invalid cargo with the
	// empty-boat convention (Rifleman gid, count 0 - starting_pp.json) and pad
	// to the 8 boats the map supports.
	internal static List<DataSlot> FilterBoatCargo(List<DataSlot> slots, long userId)
	{
		if (slots == null)
		{
			slots = new List<DataSlot>();
		}
		while (slots.Count < 8)
		{
			slots.Add(new DataSlot(4000000, 0));
		}
		for (int i = 0; i < slots.Count; i++)
		{
			if (!Resolves(slots[i].Data, 4))
			{
				Logger.WriteWarning($"[SaveSanitizer] Boats[{i}] player {userId}: gid {slots[i].Data} has no stock csv row - boat emptied.");
				slots[i] = new DataSlot(4000000, 0);
			}
		}
		return slots;
	}

	// BoatLevel values are 0-based boat levels riding the client's
	// landing_ships table (base 28000000, no server table): clamp into the
	// stock LandingShip level count.
	internal static List<DataSlot> ClampBoatLevels(List<DataSlot> slots, long userId)
	{
		if (slots == null)
		{
			return slots;
		}
		Table table = AuxTables["landing_ships"].Value;
		if (table == null || table.GetRowCount() == 0)
		{
			return slots;
		}
		Row ship = table.GetRowAt(0);
		int max = ship._end - ship._start - 1;
		for (int i = 0; i < slots.Count; i++)
		{
			if (slots[i].Value > max)
			{
				Logger.WriteWarning($"[SaveSanitizer] BoatLevel[{i}] player {userId}: lvl {slots[i].Value} past the stock max {max} - clamped.");
				slots[i].Value = max;
			}
		}
		return slots;
	}

	// Upgrade slot lists (unit/spell/hero-ability/trap levels): drop gids the
	// stock table no longer resolves and clamp the level value into its
	// level-row count (LevelCount is 0 for tables without array columns -
	// skip the clamp there).
	internal static List<DataSlot> FilterUnitLevels(List<DataSlot> slots, int tableKey, string name, long userId)
	{
		if (slots == null)
		{
			return slots;
		}
		for (int i = slots.Count - 1; i >= 0; i--)
		{
			if (!TryGetData(slots[i].Data, tableKey, out Data data))
			{
				Logger.WriteWarning($"[SaveSanitizer] {name} player {userId}: gid {slots[i].Data} has no stock csv row - dropped.");
				slots.RemoveAt(i);
				continue;
			}
			int max = data.LevelCount - 1;
			if (max >= 0 && slots[i].Value > max)
			{
				Logger.WriteWarning($"[SaveSanitizer] {name} player {userId}: gid {slots[i].Data} lvl {slots[i].Value} past the stock max {max} - clamped.");
				slots[i].Value = max;
			}
		}
		return slots;
	}

	// Key-only reference lists (missions): the client decodes each gid with
	// readDataReference - an OOR gid is a hard SEGV, so drop it here.
	internal static List<DataSlot> FilterClientRefs(List<DataSlot> slots, string auxTable, int clientBase, string name, long userId)
	{
		if (slots == null)
		{
			return slots;
		}
		Table table = AuxTables[auxTable].Value;
		if (table == null)
		{
			return slots;
		}
		for (int i = slots.Count - 1; i >= 0; i--)
		{
			int index = slots[i].Data - clientBase;
			if (index < 0 || index >= table.GetRowCount())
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
