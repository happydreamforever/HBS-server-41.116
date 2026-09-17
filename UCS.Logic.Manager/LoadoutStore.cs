using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files.CSV_Logic;
using UCS.Logic.DataSlots;

namespace UCS.Logic.Manager;

// Persistence for the client's two loadout features ("troop loadouts" and "building
// loadouts" / base layouts). Both of them live in the home level JSON and nowhere else:
// OwnHomeDataMessage ships homeBaseManager.jsonObject (compressed) and the client rebuilds
// its LogicLevel from it, so a loadout that is not written here is gone after a relogin.
//
// The three key groups, and the client code that reads each one back (client 30.125,
// libg.so; the loaders format the very same strings the savers do):
//
//   troop loadout   LogicTroopPresetComponent   per LANDING BOAT   "p0".."p5" = troop global id
//   building layout LogicLayoutComponent        per BUILDING       "l0x".."l5y" = saved x/y
//   their names     LogicLevel::saveToJSON      at the root        "troop_preset_names", "layout_names"
//
// Slot count and index range are the client's: PRESET_COUNT = 6 and both accessors assert
// index < 6 (LogicLayoutComponent::getPositionLayout / setPositionLayout).
//
// Loading a preset does not cost anything here: the server keeps no timer or diamond state
// for it, and the client applies its own copy of the change locally anyway.
internal static class LoadoutStore
{
	public const int SlotCount = 6;

	// Buildings row whose isLandingBoat() is true — the only row that gets a
	// LogicTroopPresetComponent, and the one the boat code elsewhere uses too.
	private const int LandingBoatGlobalId = 1000017;

	private const string TroopPresetNamesKey = "troop_preset_names";
	private const string LayoutNamesKey = "layout_names";

	// The arrays whose members are placed on the map and therefore take part in a layout.
	// "obstacles" is deliberately absent (obstacles are cleared, not arranged) and so is
	// "resource_ships" (those are driven by the trader/dive-boat schedule).
	private static readonly string[] LayoutArrays = { "buildings", "traps", "decos" };

	public static bool IsValidIndex(int index)
	{
		return index >= 0 && index < SlotCount;
	}

	// ---------------------------------------------------------------- troop loadouts

	// What the client stores for one boat (LogicSavePresetCommand::execute): the troop the
	// boat holds, else the troop it is currently training, else 0 for an empty slot.
	public static void SaveTroopPreset(HomeBaseManager home, ClientAvatar avatar, int index, string name)
	{
		if (!IsValidIndex(index))
		{
			Logger.WriteWarning($"[Preset] save refused: slot {index} is outside 0..{SlotCount - 1}");
			return;
		}
		JObject root = home.jsonObject;
		List<string> stored = new List<string>();
		int boats = 0;
		foreach (JObject boat in FindLandingBoats(root))
		{
			int troop = TroopOfBoat(boat, avatar);
			int boatIndex = boat.Value<int?>("boat_index") ?? -1;
			boat["p" + index] = troop;
			stored.Add("boat" + boatIndex + "=" + troop);
			boats++;
		}
		SetName(root, TroopPresetNamesKey, index, name);
		home.SaveHomeBase();
		Logger.Write($"[Preset] saved troop loadout {index} '{name}' to {boats} landing boat(s) " +
			$"[{string.Join(", ", stored)}]");
	}

	// Restores the slot into the avatar's boat lists and into the level JSON's boat "units",
	// which is what the client draws on the beach. Mirrors LogicLoadPresetCommand.
	public static void LoadTroopPreset(HomeBaseManager home, ClientAvatar avatar, int index)
	{
		if (!IsValidIndex(index))
		{
			Logger.WriteWarning($"[Preset] load refused: slot {index} is outside 0..{SlotCount - 1}");
			return;
		}
		if (avatar.BoatsInfo == null || avatar.BoatLevel == null)
		{
			Logger.WriteWarning("[Preset] load refused: the avatar has no boat lists");
			return;
		}
		JObject root = home.jsonObject;
		JArray boats = avatar.BoatsInfo.SaveDataSlotList();
		JArray levels = avatar.BoatLevel.SaveDataSlotList();
		List<string> applied = new List<string>();
		int restored = 0;
		foreach (JObject boat in FindLandingBoats(root))
		{
			int slot;
			if (!TryGetBoatIndex(boat, avatar, out slot))
			{
				continue;
			}
			int level = boat.Value<int?>("lvl") ?? 0;
			int troop = ReadTroop(boat, index);
			int count = 0;
			if (troop != 0)
			{
				int capacity = BoatCapacity(level);
				int space = TroopHousingSpace(troop);
				count = (space > 0) ? capacity / space : 0;
				if (count < 1)
				{
					// A boat this small could not have been loaded with this troop; store
					// one anyway, so the loadout is visible instead of silently emptying
					// the boat. Logged because it means CSV and slot disagree.
					count = 1;
					Logger.WriteWarning($"[Preset] troop {troop} does not fit boat {slot} at level " +
						$"{level} ({capacity} space, {space} needed) — storing 1");
				}
			}
			boats[slot]["global_id"] = troop;
			boats[slot]["value"] = count;
			levels[slot]["value"] = level;
			applied.Add($"boat{slot}={troop}x{count}");
			restored++;
		}
		avatar.BoatsInfo = DataSlotList.LoadDataSlotList(boats);
		avatar.BoatLevel = DataSlotList.LoadDataSlotList(levels);
		avatar.refreshBoatUnitDisplay();
		home.SaveHomeBase();
		// The boat lists live in the avatar profile, not in the home JSON, and the profile is
		// otherwise only written on logout — and the next login rebuilds the level JSON's boat
		// "units" from it, so an unsaved profile would undo the loadout.
		PersistAvatar(avatar);
		Logger.Write($"[Preset] loaded troop loadout {index} into {restored} landing boat(s) " +
			$"[{string.Join(", ", applied)}]");
	}

	// ---------------------------------------------------------------- building loadouts

	// Snapshots every placed object's position into the slot (LogicSaveLayoutCommand).
	public static void SaveLayout(HomeBaseManager home, int index, string name)
	{
		if (!IsValidIndex(index))
		{
			Logger.WriteWarning($"[Layout] save refused: slot {index} is outside 0..{SlotCount - 1}");
			return;
		}
		JObject root = home.jsonObject;
		int count = 0;
		foreach (JObject placed in FindPlacedObjects(root))
		{
			int x = placed.Value<int?>("x") ?? 0;
			int y = placed.Value<int?>("y") ?? 0;
			placed["l" + index + "x"] = x;
			placed["l" + index + "y"] = y;
			count++;
		}
		SetName(root, LayoutNamesKey, index, name);
		home.SaveHomeBase();
		Logger.Write($"[Layout] saved base layout {index} '{name}': {count} object(s)");
	}

	// Puts the slot's positions back and makes it the active layout
	// (LogicLoadLayoutCommand).
	public static void LoadLayout(HomeBaseManager home, ClientAvatar avatar, int index)
	{
		if (!IsValidIndex(index))
		{
			Logger.WriteWarning($"[Layout] load refused: slot {index} is outside 0..{SlotCount - 1}");
			return;
		}
		JObject root = home.jsonObject;
		int moved = 0;
		int untouched = 0;
		foreach (JObject placed in FindPlacedObjects(root))
		{
			JToken x = placed["l" + index + "x"];
			JToken y = placed["l" + index + "y"];
			if (x == null || y == null)
			{
				// Placed after this slot was saved (or the slot was never saved at all):
				// leave it where it is rather than dumping it at 0,0.
				untouched++;
				continue;
			}
			placed["x"] = x.Value<int>();
			placed["y"] = y.Value<int>();
			moved++;
		}
		if (avatar != null)
		{
			avatar.m_vActiveLayout = index;
		}
		home.SaveHomeBase();
		Logger.Write($"[Layout] loaded base layout {index}: {moved} object(s) moved, " +
			$"{untouched} without a saved position left in place");
	}

	// ---------------------------------------------------------------- helpers

	private static IEnumerable<JObject> FindLandingBoats(JObject root)
	{
		JArray buildings = root["buildings"] as JArray;
		if (buildings == null)
		{
			yield break;
		}
		foreach (JToken token in buildings)
		{
			if (token is JObject building && building.Value<int?>("data") == LandingBoatGlobalId)
			{
				yield return building;
			}
		}
	}

	private static IEnumerable<JObject> FindPlacedObjects(JObject root)
	{
		foreach (string arrayName in LayoutArrays)
		{
			JArray array = root[arrayName] as JArray;
			if (array == null)
			{
				continue;
			}
			foreach (JToken token in array)
			{
				if (token is JObject placed && placed["x"] != null && placed["y"] != null)
				{
					yield return placed;
				}
			}
		}
	}

	private static int TroopOfBoat(JObject boat, ClientAvatar avatar)
	{
		int slot;
		if (TryGetBoatIndex(boat, avatar, out slot))
		{
			// An unbuilt or empty boat is not Data == 0: a profile that never trained in a
			// slot still carries the default troop with a count of 0, and the client's own
			// save treats "count 0" as "no units" (LogicUnitStorageComponent::hasUnits).
			DataSlot stored = avatar.BoatsInfo[slot];
			if (stored.Data != 0 && stored.Value > 0)
			{
				return stored.Data;
			}
		}
		// Same fallback as the client: the unit this boat is currently producing.
		JToken production = boat["unit_prod"];
		if (production != null && production["id"] != null)
		{
			return production.Value<int>("id");
		}
		return 0;
	}

	private static int ReadTroop(JObject boat, int index)
	{
		JToken troop = boat["p" + index];
		return troop == null ? 0 : troop.Value<int>();
	}

	private static bool TryGetBoatIndex(JObject boat, ClientAvatar avatar, out int slot)
	{
		slot = -1;
		int index = boat.Value<int?>("boat_index") ?? -1;
		// Both lists are indexed by boat_index below, so both have to be long enough.
		if (index < 0 || avatar.BoatsInfo == null || avatar.BoatLevel == null ||
			index >= avatar.BoatsInfo.Count || index >= avatar.BoatLevel.Count)
		{
			Logger.WriteWarning($"[Preset] landing boat without a usable boat_index ({index}) — skipped");
			return false;
		}
		slot = index;
		return true;
	}

	private static int BoatCapacity(int boatLevel)
	{
		try
		{
			Buildings boats = CSVManager.Tables.GetWithGlobalID(LandingBoatGlobalId) as Buildings;
			int[] space = boats?.HousingSpace;
			if (space == null || boatLevel < 0 || boatLevel >= space.Length)
			{
				return 0;
			}
			return space[boatLevel];
		}
		catch (Exception ex)
		{
			Logger.WriteWarning($"[Preset] no housing space for landing boat level {boatLevel}: {ex.Message}");
			return 0;
		}
	}

	// The profile file is the one LogPlayerOut writes; keep the copy in Saves/pp (and its
	// mirror) current as soon as the boat lists change, not only at logout.
	private static void PersistAvatar(ClientAvatar avatar)
	{
		try
		{
			string path = string.IsNullOrEmpty(avatar.PPFilePath)
				? $"Saves/pp/{avatar.UserID}.json"
				: avatar.PPFilePath;
			string json = avatar.SaveTOJSONHBVer;
			File.WriteAllText(path, json);
			PlayerSaveMysqlMirror.SaveJsonFile(path, json);
		}
		catch (Exception ex)
		{
			Logger.WriteWarning($"[Preset] could not persist the avatar profile: {ex.Message}");
		}
	}

	private static int TroopHousingSpace(int troopGlobalId)
	{
		try
		{
			Characters troop = CSVManager.Tables.GetWithGlobalID(troopGlobalId) as Characters;
			return troop?.HousingSpace ?? 0;
		}
		catch (Exception ex)
		{
			Logger.WriteWarning($"[Preset] unknown troop {troopGlobalId} in a loadout: {ex.Message}");
			return 0;
		}
	}

	// "layout_names" / "troop_preset_names" are a plain array of strings at the root of the
	// level. The client's own vector is grown on demand and holes render as the default
	// "Loadout <n>" name, so growing to index + 1 is exactly what the client does itself.
	private static void SetName(JObject root, string key, int index, string name)
	{
		JArray names = root[key] as JArray;
		if (names == null)
		{
			names = new JArray();
			root[key] = names;
		}
		while (names.Count <= index)
		{
			names.Add(string.Empty);
		}
		names[index] = name ?? string.Empty;
	}
}
