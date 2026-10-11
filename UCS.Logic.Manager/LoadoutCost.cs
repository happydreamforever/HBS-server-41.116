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
//   THE DIAMOND NUMBER THE POPOVER SHOWS (QuestionPopUp ctor for a LogicCommand,
//   0x261938, type-0x2f branch — decoded and verified against kkk's device, where
//   217800 gold shows 271 and 286900 gold shows 287 regardless of the wallet):
//
//     shown = getResourceDiamondCost(goldData, net, net)          (the instant gold part)
//           + Σ per boat with trainable > 0:                      (getTroopsToTrain 0x2b332d —
//                                                                  one LogicDataSlot{data, trainable}
//                                                                  per boat, NOT merged per troop)
//                SpeedUpCost(TrainingTime(level) × trainable)    (getSpeedUpCostTrainTroops
//                                                                  0x2fae70, data variant)
//           + Σ per boat whose CURRENT troop already equals the
//             preset troop (getBoatsWithCorrectTroop 0x2b3408,
//             curType via 0x2b3233) with a non-empty queue:
//                SpeedUpCost(queueTotalSeconds) × remaining / total   (0x2faf6c variant:
//                getTotalSecondsForAllUnits / getTotalRemainingSeconds)
//
//     SpeedUpCost(seconds) = LogicGlobals::getSpeedUpCost 0x2cbe96:
//       m = seconds / 60                       (integer division, floor)
//       s = isqrt(m × 50)
//       e = isqrt(s × s × s)
//       return max(1, e / SPEED_UP_COST_DIVISOR)                  (globals.csv, 16)
//     then (getSpeedUpCostWithMultiplier 0x2faf0c + the callers):
//       cost = ceil( floor(SpeedUpCost(T) × DIAMOND_COST_MULTIPLIER_TRAIN_TROOPS / 100)
//                    × remaining / total )                        (mult global: 100)
//       diamonds = ceil(cost × discount / 100)                    (calendar discount, 100
//                                                                  with no events)
//
//     Device-verified sums: loadout0 131 (gold) + 140 (training) = 271; loadout1
//     157 + 130 = 287; the earlier 229600 run 136 + 107 = 243. The wallet plays no
//     part — kkk's 0/10/1000/100000-gold wallets all showed the same numbers.
//
//   The global names are globals.csv rows the client reads at createReferences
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
	private static int _trainMult = 100;
	private static int _speedUpDivisor = 16;
	// LogicCalendar::getDiscountMultiplier — the server has no calendar discount events,
	// so the client always computes 100 here too.
	private const int CalendarDiscount = 100;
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
		// training speed-up (the diamond part of the popover)
		public int UnitTime;
		public int TrainSeconds;
		public int SpeedUpDiamonds;
		// queue speed-up (second loop — boats already holding the preset troop)
		public int QueueTotalSeconds;
		public int QueueRemainingSeconds;
		public int QueueSpeedUpDiamonds;
	}

	public sealed class PresetCost
	{
		public int PresetIndex;
		public string Name;
		public List<BoatRow> Boats = new List<BoatRow>();
		public List<BoatRow> QueueBoats = new List<BoatRow>();
		public int CostGold;
		public int DisplacedGold;
		public int NetGold;
		public int RefundGold;
		public int TrainDiamonds;
		public int QueueDiamonds;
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

			// The diamond part, loop one: every boat with trainable > 0 also prices the
			// instant training of its new troops (getTroopsToTrain / getSpeedUpCostTrainTroops).
			row.UnitTime = troop.TrainingTime;
			row.TrainSeconds = row.UnitTime * row.Trainable;
			row.SpeedUpDiamonds = SpeedUpDiamonds(row.TrainSeconds, row.TrainSeconds);
			result.TrainDiamonds += row.SpeedUpDiamonds;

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

		// The diamond part, loop two: boats whose CURRENT troop already equals the preset
		// troop (getBoatsWithCorrectTroop 0x2b3408, curType via 0x2b3233) speed up their
		// production queue instead. No trainable gate on this loop — but a queue price
		// needs a queue (getCurrentlyTrainedUnit != 0, else the call returns 0).
		foreach (JObject boat in FindLandingBoats(root))
		{
			int troopGid = ReadTroop(boat, index);
			if (troopGid == 0 || !TryGetBoatIndex(boat, avatar, out int slot))
			{
				continue;
			}
			int trainCount = TrainCount(boat);
			DataSlot stored = avatar.BoatsInfo[slot];
			bool hasUnits = stored.Data != 0 && stored.Value > 0;
			int curType = hasUnits ? stored.Data : CurrentProductionTroop(boat, trainCount);
			if (curType != troopGid || trainCount < 1)
			{
				continue;
			}
			Characters queuedTroop = CSVManager.Tables.GetWithGlobalID(curType) as Characters;
			if (queuedTroop == null || queuedTroop.TrainingTime <= 0)
			{
				continue;
			}
			BoatRow row = new BoatRow
			{
				BoatIndex = slot,
				TroopGlobalId = troopGid,
				Troop = TroopName(troopGid, queuedTroop),
				CurType = curType,
				Cur = TroopName(curType, queuedTroop),
				TrainCount = trainCount
			};
			// getTotalSecondsForAllUnits is the running total of the queue's training
			// times; getTotalRemainingSeconds is the current unit's timer plus the
			// full time of the units behind it. The server's unit_prod entries carry
			// each queued unit's remaining seconds as t (equal to the full time while
			// nothing ticks), which is exactly the unticked-queue case.
			int totalSeconds = 0;
			int remainingSeconds = 0;
			foreach (JToken entry in (JArray)boat["unit_prod"])
			{
				int id = entry?["id"]?.Value<int>() ?? 0;
				Characters queued = CSVManager.Tables.GetWithGlobalID(id) as Characters;
				int seconds = queued != null ? queued.TrainingTime : 0;
				totalSeconds += seconds;
				remainingSeconds += entry?["t"]?.Value<int>() ?? seconds;
			}
			row.QueueTotalSeconds = totalSeconds;
			row.QueueRemainingSeconds = remainingSeconds;
			row.QueueSpeedUpDiamonds = totalSeconds > 0 ? SpeedUpDiamonds(totalSeconds, remainingSeconds) : 0;
			result.QueueDiamonds += row.QueueSpeedUpDiamonds;
			result.QueueBoats.Add(row);
		}

		int net = result.CostGold - result.DisplacedGold;
		result.NetGold = Math.Max(0, net);
		result.RefundGold = Math.Max(0, -net);
		// The gold part of the displayed number: execute prices with have = needed = net
		// (getResourceDiamondCost(goldData, net, net)); 0 when there is no gold charge.
		result.InstantDiamonds = result.NetGold < 1 ? 0 : GoldToDiamonds(result.NetGold, result.NetGold);
		result.PopupDiamonds = result.InstantDiamonds + result.TrainDiamonds + result.QueueDiamonds;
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

	// LogicGamePlayUtil::getSpeedUpCostWithMultiplier (0x2faf0c) wrapped around
	// LogicGlobals::getSpeedUpCost (0x2cbe96) — the training-TIME diamond table:
	//
	//   SpeedUpCost(seconds) = max(1, isqrt(isqrt(seconds / 60 * 50)^3) / SPEED_UP_COST_DIVISOR)
	//   cost     = floor(SpeedUpCost(total) * DIAMOND_COST_MULTIPLIER_TRAIN_TROOPS / 100)
	//   scaled   = cost * remaining;  rounded up when total does not divide it evenly
	//   diamonds = ceil(scaled * calendar discount / 100)   (discount is 100 here)
	//
	// The data-variant caller (0x2fae70) passes remaining == total, so the ratio term
	// is 1; the queue variant (0x2faf6c) passes the queue's remaining seconds.
	public static int SpeedUpDiamonds(int totalSeconds, int remainingSeconds)
	{
		if (totalSeconds <= 0)
		{
			return 0;
		}
		int tableCost = SpeedUpCost(totalSeconds);
		long withMult = (long)tableCost * _trainMult / 100;
		long scaled = withMult * remainingSeconds;
		int cost = (int)(scaled / totalSeconds);
		if (scaled % totalSeconds != 0)
		{
			cost++;
		}
		return (cost * CalendarDiscount + 99) / 100;
	}

	// LogicGlobals::getSpeedUpCost (0x2cbe96): the client's speed-up table. The tail
	// max(1, ·) is a real call in the original (the 0x3a32cc std::max helper).
	public static int SpeedUpCost(int seconds)
	{
		long minutes = seconds / 60;
		long scaled = minutes * 50;
		int root = Isqrt(scaled);
		long cube = (long)root * root * root;
		return (int)Math.Max(1, Isqrt(cube) / _speedUpDivisor);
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
		Logger.Write($"[PresetCost] loadout {cost.PresetIndex} '{cost.Name}': " +
			$"client shows diamonds {cost.PopupDiamonds}, gold {cost.NetGold}");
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
		// The diamond number is the instant gold price PLUS the training speed-up prices
		// (the client's QuestionPopUp ctor sums them; the wallet plays no part).
		Logger.Write($"[PresetCost]   diamonds the client shows: {cost.PopupDiamonds} = " +
			$"{cost.InstantDiamonds} instant gold + {cost.TrainDiamonds} training speed-up" +
			(cost.QueueDiamonds > 0 ? $" + {cost.QueueDiamonds} queue speed-up" : ""));
		if (cost.NetGold < 1)
		{
			Logger.Write("[PresetCost]     gold part: 0 - nothing to buy, only the training is priced");
		}
		else
		{
			Logger.Write($"[PresetCost]     gold part: instant deduction for {cost.NetGold} gold " +
				"(priced with have = needed = the gold itself):");
			LogDiamondBreakdown(cost.NetGold, cost.NetGold);
		}
		if (cost.TrainDiamonds > 0)
		{
			Logger.Write("[PresetCost]     training speed-up, per boat (instantly training the new troops):");
			foreach (BoatRow boat in cost.Boats)
			{
				long minutes = boat.TrainSeconds / 60;
				int root = Isqrt(minutes * 50);
				int speed = Isqrt((long)root * root * root);
				Logger.Write($"[PresetCost]       boat {boat.BoatIndex}: {boat.Troop} x{boat.Trainable}: " +
					$"{boat.UnitTime} s * {boat.Trainable} = {boat.TrainSeconds} s = {minutes} min; " +
					$"sqrt({minutes} * 50) = {root}; sqrt({root}^3) = {speed}; " +
					$"{speed} / {_speedUpDivisor} = {speed / _speedUpDivisor}, at least 1 " +
					$"-> {boat.SpeedUpDiamonds} diamonds");
			}
		}
		if (cost.QueueBoats.Count > 0)
		{
			Logger.Write("[PresetCost]     queue speed-up, per boat (boats already holding their preset troop):");
			foreach (BoatRow boat in cost.QueueBoats)
			{
				Logger.Write($"[PresetCost]       boat {boat.BoatIndex}: {boat.Cur} x{boat.TrainCount} in training: " +
					$"total {boat.QueueTotalSeconds} s, remaining {boat.QueueRemainingSeconds} s -> " +
					$"{boat.QueueSpeedUpDiamonds} diamonds");
			}
		}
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
		SetGlobal("DIAMOND_COST_MULTIPLIER_TRAIN_TROOPS", ref _trainMult);
		SetGlobal("SPEED_UP_COST_DIVISOR", ref _speedUpDivisor);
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
