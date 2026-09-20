using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files.CSV_Logic;
using UCS.Logic.DataSlots;

namespace UCS.Logic.Manager;

// Server-side replica of the cost the client (30.125, libg.so) charges for loading a
// troop loadout, plus the login log that prints kkk's numbers with the arithmetic
// behind them. Nothing here changes what loading costs on this server —
// LoadPresetCommand still applies a loadout without touching the avatar's wallet.
// This is the client's own math, reconstructed from libg.so so the numbers on the
// server console can be checked against the ones the client's loadout popover
// (QuestionPopUp type 0x2f) draws.
//
//   LogicLoadPresetCommand::calculateCost(level)      0x2b2fc7
//   ├─ per TroopPresetComponent (one per landing boat, the 0x18 component list):
//   │    preset gid = component->getGlobalId(index)          (0x18e6ac; -1 = empty slot)
//   │    trainable = getTrainableUnitCount(building, data)   (0x2b31bb, decoded below)
//   │    costBundle += calendar->getTrainingCost(data, level) × trainable
//   │      getTrainingCost 0x2d7301 = copyFrom(data->getTrainingCost(level) 0x2c108d —
//   │      the csv per-level bundle) × getDiscountMultiplier (0x2d7349 — the minimum
//   │      over the calendar's events, 100 when there are none) ÷ 100, where level =
//   │      avatar->getUpgradeLevel(data) (0x2a5111 — the unit_upgrades slot, 0 default)
//   │    if the boat holds a DIFFERENT troop type:
//   │      displacedBundle += getTrainingCost(curType, ·) × (stored + inTraining)
//   ├─ goldCost = costBundle.gold, displaced = displacedBundle.gold
//   ├─ costBundle.remove(gold, displaced) — clamped at 0 → what the gold path charges
//   └─ displaced.remove(gold, goldCost)   — clamped at 0 → the refund, if any
//
//   getTrainableUnitCount(building, data) 0x2b31bb:
//     curType  = storage->hasUnits() ? storage type
//              : production->getTrainingCount() >= 1 ? production->getCurrentlyTrainedUnit()
//              : 0                                                                (0x2b3233)
//     curCount = storage->hasUnits() ? storage count : 0
//     inTrain  = production->getTrainingCount()                  (0x2b329f, ungated)
//     free     = curType == data ? maxCap − housing·(curCount+inTrain) : maxCap
//     return free / housing    (maxCap = storage->getMaxCapacity(); signed division)
//
//   execute(level) 0x2b2c45: net gold ≥ 1 → hasEnoughResources and the gold is spent —
//   or, only when the command's IsInstant byte (this+0x14) is set,
//   getResourceDiamondCost(goldData, net, net) (0x2fb26f) diamonds are spent instead and
//   the gold is not charged; net ≤ 0 → the displaced surplus is given back. With
//   needed == have the diamond formula's ratio term is exactly 200/200 = 1, so
//   the instant deduction = max(1, base(net)) with
//
//     big  = net ≥ 100000                                   (have-based branch)
//     x    = isqrt(have) / (big ? 4 : 2)                    (DIVISOR_1)
//     q    = x > 1024 ? (x·x/(big ? 30 : 150))·x : x·x·x/(big ? 30 : 150)  (DIVISOR_2)
//     base = (isqrt(q) + (big ? 35 : 1)) × 50 / 100         (COIN_MULTIPLIER — gold)
//     diamonds = max(1, base)                               (isqrt helper: 0x3a34fc)
//
//     checked against the shipped csv: 1000 gold → 2 diamonds, 10 000 → 14,
//     100 000 → 81 (big branch).
//
//   The POPOVER shows a different diamond number: the QuestionPopUp ctor prices with
//   calculateResourceDiamondCost (0x2fb39d) = Σ getResourceDiamondCost(getData(i),
//   getAmount(i), available_i) — the cost bundle against the avatar's CURRENT
//   resources, i.e. needed = net gold but have = the wallet. The formula is
//   identical, only the `have` input differs, and with have < needed the ratio term
//   (200·needed/have)/200 grows above 1 — so the displayed estimate is HIGHER than
//   what an instant load actually deducts (kkk's 229 600 gold loadout displays 243
//   with ~34k gold in the wallet; an instant load deducts the 136 of the
//   have == needed price). The log prints both.
//
//   The divisor names are globals.csv rows the client reads at createReferences
//   (0x2c8e41); they are looked up from the server's own copy of that csv, with the
//   shipped values kept as fallback.
internal static class LoadoutCost
{
	private const int LandingBoatGlobalId = 1000017;

	private const long TestPlayerId = ClientAvatar.HammermanTestPlayerId;

	// globals.csv fallbacks — refreshed from the table itself on first use.
	private static int _div1 = 2;
	private static int _div2 = 150;
	private static int _bigDiv1 = 4;
	private static int _bigDiv2 = 30;
	private static int _coinMultiplier = 50;
	private static bool _globalsReady;

	// One boat's slice of a loadout cost. Every field exists so the log can show the
	// arithmetic, not just the result.
	public sealed class BoatRow
	{
		public int BoatIndex;
		public int TroopGlobalId;
		public string Troop;
		public int TroopLevel;
		public int UnitCost;
		public int Capacity;
		public int Housing;
		public int Trainable;
		public int CurType;
		public string Cur;
		public int CurCount;
		public int TrainCount;
		public int CurLevel;
		public int CurUnitCost;
	}

	public sealed class PresetCost
	{
		public int PresetIndex;
		public string Name;
		public List<BoatRow> Boats = new List<BoatRow>();
		public int CostGold;
		public int DisplacedGold;
		public int NetGold;
		public int RefundGold;
		public int HaveGold;
		public int PopupDiamonds;
		public int InstantDiamonds;
	}

	// Login hook (Authentication, right after OwnHomeDataMessage): for every saved slot,
	// the cost the client's popover would show if kkk hit LOAD right now.
	public static void LogLoginPresetCosts(HomeBaseManager home, ClientAvatar avatar)
	{
		if (avatar == null || home?.jsonObject == null || avatar.UserID != TestPlayerId)
		{
			return;
		}
		try
		{
			EnsureGlobals();
			Logger.Write($"[PresetCost] kkk login: loadout load costs as the client calculates them " +
				$"({LoadoutStore.SlotCount} slots)");
			for (int index = 0; index < LoadoutStore.SlotCount; index++)
			{
				PresetCost cost = CalculatePresetCost(home, avatar, index);
				if (cost != null)
				{
					LogPresetCost(cost);
				}
				else
				{
					Logger.Write($"[PresetCost] loadout {index}: client shows diamonds 0, gold 0 " +
						"(empty slot - no boat stores a troop in it, nothing to load)");
				}
			}
		}
		catch (Exception ex)
		{
			Logger.WriteWarning("[PresetCost] login breakdown failed: " + ex.Message);
		}
	}

	// The cost of loading slot `index` — LogicLoadPresetCommand::calculateCost over the
	// landing boats, then the remove() tail. Null when the slot is empty everywhere.
	public static PresetCost CalculatePresetCost(HomeBaseManager home, ClientAvatar avatar, int index)
	{
		if (home?.jsonObject == null || !LoadoutStore.IsValidIndex(index) ||
			avatar.BoatsInfo == null || avatar.BoatLevel == null)
		{
			return null;
		}
		JObject root = home.jsonObject;
		PresetCost result = new PresetCost
		{
			PresetIndex = index,
			Name = PresetName(root, index)
		};
		int storedBoats = 0;
		foreach (JObject boat in FindLandingBoats(root))
		{
			int troopGid = ReadTroop(boat, index);
			if (troopGid == 0)
			{
				// The client's getGlobalId(index) == -1 slot: no troop saved on this boat.
				continue;
			}
			storedBoats++;
			int slot;
			if (!TryGetBoatIndex(boat, avatar, out slot))
			{
				continue;
			}
			Characters troop = CSVManager.Tables.GetWithGlobalID(troopGid) as Characters;
			int housing = troop?.HousingSpace ?? 0;
			if (troop == null || housing <= 0)
			{
				Logger.WriteWarning($"[PresetCost] loadout {index}: troop {troopGid} has no csv row or no " +
					"housing space - boat skipped");
				continue;
			}
			int capacity = BoatCapacity(boat.Value<int?>("lvl") ?? 0);
			if (capacity <= 0)
			{
				continue;
			}

			// getCurrentUnitType / getCurrentUnitCount: stored units, else what the queue
			// is training (the queue only counts when it is not empty).
			DataSlot stored = avatar.BoatsInfo[slot];
			bool hasUnits = stored.Data != 0 && stored.Value > 0;
			int trainCount = TrainCount(boat);
			int curType = hasUnits ? stored.Data : CurrentProductionTroop(boat, trainCount);
			int curCount = hasUnits ? stored.Value : 0;

			BoatRow row = new BoatRow
			{
				BoatIndex = slot,
				TroopGlobalId = troopGid,
				Troop = TroopName(troopGid, troop),
				TroopLevel = UpgradeLevel(avatar, troopGid),
				Capacity = capacity,
				Housing = housing,
				CurType = curType,
				Cur = NameOf(curType),
				CurCount = curCount,
				TrainCount = trainCount
			};
			row.UnitCost = TrainingCostOf(troop, row.TroopLevel);

			// getTrainableUnitCount: free housing / housing space, same-type troops
			// (stored and queued) reduce the free housing first. The client skips the
			// boat entirely when this is 0 — no cost, no displaced value, and execute
			// leaves that boat untouched — so the same skip happens here. A negative
			// cannot happen with consistent data and is clamped before that skip.
			int free = capacity;
			if (curType == troopGid)
			{
				free = capacity - housing * (curCount + trainCount);
			}
			row.Trainable = free / housing;
			if (row.Trainable < 0)
			{
				Logger.WriteWarning($"[PresetCost] loadout {index}: boat {slot} computes {row.Trainable} " +
					$"trainable {row.Troop} (capacity {capacity}, housing {housing}, {curCount}+{trainCount} " +
					"aboard) - clamped to 0");
				row.Trainable = 0;
			}
			if (row.Trainable == 0)
			{
				continue;
			}
			result.CostGold += row.Trainable * row.UnitCost;

			// A boat that has to switch troop type throws away what it held; the client
			// subtracts that value from what it charges.
			if (curType != 0 && curType != troopGid)
			{
				Characters curTroop = CSVManager.Tables.GetWithGlobalID(curType) as Characters;
				if (curTroop != null && curTroop.HousingSpace > 0)
				{
					row.CurLevel = UpgradeLevel(avatar, curType);
					row.CurUnitCost = TrainingCostOf(curTroop, row.CurLevel);
					result.DisplacedGold += (curCount + trainCount) * row.CurUnitCost;
				}
			}
			result.Boats.Add(row);
		}
		if (storedBoats == 0)
		{
			return null;
		}
		int net = result.CostGold - result.DisplacedGold;
		result.NetGold = Math.Max(0, net);
		result.RefundGold = Math.Max(0, -net);
		if (result.NetGold < 1)
		{
			return result;
		}
		// What the popover displays: the cost bundle priced against the avatar's CURRENT
		// resources (calculateResourceDiamondCost 0x2fb39d) — only gold is in the bundle.
		result.HaveGold = Math.Max(0, avatar.Resource_Resource1);
		result.PopupDiamonds = GoldToDiamonds(result.NetGold, result.HaveGold);
		// What an instant load actually deducts: execute prices with have = needed = net.
		result.InstantDiamonds = GoldToDiamonds(result.NetGold, result.NetGold);
		return result;
	}

	// LogicGamePlayUtil::getResourceDiamondCost(goldData, needed, have), 0x2fb26f, every
	// branch of the original kept — including the order of the divisions in the x > 1024
	// tail, which is what keeps x·x·x from overflowing on the real stack too.
	public static int GoldToDiamonds(int needed, int have)
	{
		if (needed >= 100000000)
		{
			return 0;
		}
		if (have < 1 || have > 100000000)
		{
			return 0;
		}
		bool big = have >= 100000;
		int div1 = big ? _bigDiv1 : _div1;
		int div2 = big ? _bigDiv2 : _div2;
		int adder = big ? 35 : 1;
		if (needed < 0)
		{
			needed = 0;
		}
		int x = Isqrt(have) / div1;
		long cube = x > 1024 ? (long)x * x / div2 * x : (long)x * x * x / div2;
		int q = Isqrt(cube);
		int baseCost = (q + adder) * _coinMultiplier / 100;
		if (have > 10000000)
		{
			needed /= 200;
			have /= 200;
		}
		long ratio = 200L * needed / have;
		return (int)Math.Max(1, (long)baseCost * ratio / 200);
	}

	// The 0x3a34fc helper: an exact integer floor square root (the original seeds a
	// table and runs two Newton steps; any exact isqrt gives the same answers).
	private static int Isqrt(long value)
	{
		if (value <= 0)
		{
			return 0;
		}
		long root = (long)Math.Sqrt(value);
		while (root * root > value)
		{
			root--;
		}
		while ((root + 1) * (root + 1) <= value)
		{
			root++;
		}
		return (int)root;
	}

	private static void LogPresetCost(PresetCost cost)
	{
		// Headline: the two numbers the client's popover shows for this slot.
		int shownDiamonds = cost.NetGold < 1 ? 0 : cost.PopupDiamonds;
		Logger.Write($"[PresetCost] loadout {cost.PresetIndex} '{cost.Name}': " +
			$"client shows diamonds {shownDiamonds}, gold {cost.NetGold}");
		if (cost.Boats.Count > 0)
		{
			Logger.Write("[PresetCost]   the gold, per boat:");
			foreach (BoatRow boat in cost.Boats)
			{
				Logger.Write($"[PresetCost]     boat {boat.BoatIndex}: load {boat.Troop} x{boat.Trainable} = " +
					$"{boat.Trainable} * {boat.UnitCost} = {boat.Trainable * boat.UnitCost} gold " +
					$"({boat.Troop} trains for {boat.UnitCost} gold at level {boat.TroopLevel})");
				if (boat.CurType == boat.TroopGlobalId)
				{
					int used = boat.Housing * (boat.CurCount + boat.TrainCount);
					Logger.Write($"[PresetCost]       space: capacity {boat.Capacity} - {used} " +
						$"({boat.CurCount} stored + {boat.TrainCount} in training, {boat.Housing} housing each) " +
						$"= {boat.Capacity - used} free -> {boat.Trainable} fit");
				}
				else
				{
					Logger.Write($"[PresetCost]       space: full capacity {boat.Capacity} free " +
						$"(boat holds {boat.Cur} x{boat.CurCount}, {boat.TrainCount} in training) " +
						$"-> {boat.Capacity} / {boat.Housing} housing = {boat.Trainable} fit");
				}
				if (boat.CurUnitCost > 0)
				{
					Logger.Write($"[PresetCost]       switching away from {boat.Cur} x{boat.CurCount + boat.TrainCount} " +
						$"(level {boat.CurLevel}, {boat.CurUnitCost} gold each) throws out troops worth " +
						$"{(boat.CurCount + boat.TrainCount) * boat.CurUnitCost} gold");
				}
			}
		}
		if (cost.RefundGold > 0)
		{
			Logger.Write($"[PresetCost]   gold total: boats {cost.CostGold} - thrown-out troops {cost.DisplacedGold} " +
				$"-> the load PAYS BACK {cost.RefundGold} gold");
		}
		else
		{
			Logger.Write($"[PresetCost]   gold total: boats {cost.CostGold} - thrown-out troops {cost.DisplacedGold} " +
				$"= {cost.NetGold} gold  <- the gold the client shows");
		}
		if (cost.NetGold < 1)
		{
			Logger.Write("[PresetCost]   diamonds: 0 - nothing to buy, this loadout loads free of charge");
			return;
		}
		if (cost.HaveGold < 1)
		{
			Logger.Write("[PresetCost]   diamonds the client shows: 0 (the formula returns 0 for an empty wallet)");
			Logger.Write($"[PresetCost]   an instant load would deduct {cost.InstantDiamonds} diamonds " +
				$"(it prices with have = needed = {cost.NetGold}):");
			LogDiamondBreakdown(cost.NetGold, cost.NetGold);
			return;
		}
		Logger.Write($"[PresetCost]   diamonds the client shows: {cost.PopupDiamonds}, " +
			$"priced against the wallet ({cost.HaveGold} gold):");
		LogDiamondBreakdown(cost.NetGold, cost.HaveGold);
		Logger.Write($"[PresetCost]   an instant load actually deducts {cost.InstantDiamonds} diamonds, " +
			$"not {cost.PopupDiamonds}: the charge is priced with have = needed = {cost.NetGold}:");
		LogDiamondBreakdown(cost.NetGold, cost.NetGold);
	}

	// One numbered line per step of getResourceDiamondCost (0x2fb26f). Plain ASCII and
	// one operation per line, so the console output can be read against the formula.
	private static void LogDiamondBreakdown(int needed, int have)
	{
		if (have < 1 || have > 100000000)
		{
			Logger.Write("[PresetCost]     the wallet is outside 1..100000000 -> the formula returns 0");
			return;
		}
		if (needed >= 100000000)
		{
			Logger.Write("[PresetCost]     needed is >= 100000000 -> the formula returns 0");
			return;
		}
		bool big = have >= 100000;
		int div1 = big ? _bigDiv1 : _div1;
		int div2 = big ? _bigDiv2 : _div2;
		int adder = big ? 35 : 1;
		Logger.Write($"[PresetCost]     wallet {have} gold is {(big ? "at or above" : "under")} 100000, " +
			$"so the {(big ? "big" : "small")} resource rules apply (divide by {div1} and {div2}, add {adder})");
		if (needed < 0)
		{
			needed = 0;
		}
		int sqrtHave = Isqrt(have);
		int x = sqrtHave / div1;
		Logger.Write($"[PresetCost]     1) integer sqrt of {have} = {sqrtHave}, / {div1} = {x}");
		long cube = x > 1024 ? (long)x * x / div2 * x : (long)x * x * x / div2;
		string cubeText = x > 1024
			? $"({x} * {x} / {div2}) * {x}"
			: $"{x} * {x} * {x} / {div2}";
		Logger.Write($"[PresetCost]     2) {cubeText} = {cube}");
		int q = Isqrt(cube);
		Logger.Write($"[PresetCost]     3) integer sqrt of {cube} = {q}");
		int baseCost = (q + adder) * _coinMultiplier / 100;
		Logger.Write($"[PresetCost]     4) ({q} + {adder}) * {_coinMultiplier} / 100 = {baseCost} " +
			"(the gold multiplier halves it) <- base price");
		int scaledNeeded = needed;
		int scaledHave = have;
		if (have > 10000000)
		{
			scaledNeeded = needed / 200;
			scaledHave = have / 200;
			Logger.Write($"[PresetCost]     5) wallet is over 10000000, needed and have are both " +
				$"divided by 200 -> {scaledNeeded} and {scaledHave}");
		}
		else
		{
			Logger.Write("[PresetCost]     5) wallet is 10000000 or less, no rescaling");
		}
		long ratio = 200L * scaledNeeded / scaledHave;
		Logger.Write($"[PresetCost]     6) 200 * {scaledNeeded} / {scaledHave} = {ratio}");
		long fin = (long)baseCost * ratio / 200;
		Logger.Write($"[PresetCost]     7) {baseCost} * {ratio} / 200 = {fin}, at least 1 " +
			$"-> {Math.Max(1, fin)} diamonds");
	}

	private static void EnsureGlobals()
	{
		if (_globalsReady)
		{
			return;
		}
		_globalsReady = true;
		SetGlobal("RESOURCE_BUYING_COST_DIVISOR_1", ref _div1);
		SetGlobal("RESOURCE_BUYING_COST_DIVISOR_2", ref _div2);
		SetGlobal("BIG_RESOURCE_BUYING_COST_DIVISOR_1", ref _bigDiv1);
		SetGlobal("BIG_RESOURCE_BUYING_COST_DIVISOR_2", ref _bigDiv2);
		SetGlobal("RESOURCE_BUYING_COIN_MULTIPLIER", ref _coinMultiplier);
	}

	private static void SetGlobal(string name, ref int field)
	{
		Globals row = CSVManager.Tables.GetGlobalsWithName(name);
		if (row != null)
		{
			field = row.NumberValue;
		}
	}

	// ---------------------------------------------------------------- helpers

	// Same lookups LoadoutStore uses for the landing boats; duplicated here because that
	// class keeps them private and this one must not disturb it.

	private static IEnumerable<JObject> FindLandingBoats(JObject root)
	{
		if (root["buildings"] is JArray buildings)
		{
			foreach (JToken token in buildings)
			{
				if (token is JObject building && building.Value<int?>("data") == LandingBoatGlobalId)
				{
					yield return building;
				}
			}
		}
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
		if (index < 0 || avatar.BoatsInfo == null || avatar.BoatLevel == null ||
			index >= avatar.BoatsInfo.Count || index >= avatar.BoatLevel.Count)
		{
			return false;
		}
		slot = index;
		return true;
	}

	// LogicUnitStorageComponent::getMaxCapacity of a landing boat = the buildings.csv
	// HousingSpace of its level (the lookup LoadoutStore.BoatCapacity does too).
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
		catch
		{
			return 0;
		}
	}

	// getUnitCountInTraining reads getTrainingCount straight off the production
	// component (0x2b329f — no hasUnits gate).
	private static int TrainCount(JObject boat)
	{
		return (boat["unit_prod"] as JArray)?.Count ?? 0;
	}

	// getCurrentlyTrainedUnit — only when the queue is not empty (0x2b3233 gates it on
	// getTrainingCount() >= 1); the first queue slot is the unit being trained.
	private static int CurrentProductionTroop(JObject boat, int trainCount)
	{
		if (trainCount < 1)
		{
			return 0;
		}
		JToken slot = (boat["unit_prod"] as JArray)?[0];
		return slot?["id"]?.Value<int>() ?? 0;
	}

	// avatar->getUpgradeLevel(data): the unit_upgrades slot, 0 when never upgraded. The
	// server's copy of that list is Avatar.CharacterLevel (armory completions bump it in
	// HomeBaseManager.TickTimers).
	private static int UpgradeLevel(ClientAvatar avatar, int troopGid)
	{
		return avatar.CharacterLevel?.GetValueByGlobalID(troopGid) ?? 0;
	}

	// LogicCombatItemData::getTrainingCost(level) (0x2c108d) indexes the csv per-level
	// cost array; the gold entry is the whole bundle on this csv. The client asserts on
	// an out-of-bounds level; the server clamps and says so.
	private static int TrainingCostOf(Characters troop, int level)
	{
		string[] costs = troop.TrainingCost;
		if (costs == null || costs.Length == 0)
		{
			return 0;
		}
		if (level < 0)
		{
			level = 0;
		}
		if (level >= costs.Length)
		{
			Logger.WriteWarning($"[PresetCost] {troop.Name} has no training cost for level {level} " +
				$"(csv has {costs.Length}) - using the last one");
			level = costs.Length - 1;
		}
		return int.TryParse(costs[level], out int cost) ? cost : 0;
	}

	private static string TroopName(int troopGid, Characters troop)
	{
		return string.IsNullOrEmpty(troop.Name) ? troopGid.ToString() : troop.Name;
	}

	private static string NameOf(int troopGid)
	{
		if (troopGid == 0)
		{
			return "nothing";
		}
		Characters troop = CSVManager.Tables.GetWithGlobalID(troopGid) as Characters;
		return troop == null ? troopGid.ToString() : TroopName(troopGid, troop);
	}

	private static string PresetName(JObject root, int index)
	{
		if (root["troop_preset_names"] is JArray names && index < names.Count)
		{
			string name = names[index]?.Value<string>();
			if (!string.IsNullOrEmpty(name))
			{
				return name;
			}
		}
		return "Loadout " + index;
	}
}
