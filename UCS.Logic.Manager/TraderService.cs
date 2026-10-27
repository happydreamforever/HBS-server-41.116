using System;
using System.Collections.Generic;
using System.Globalization;
using UCS.Core;
using UCS.Packets;
using UCS.Packets.Commands.Server;

namespace UCS.Logic.Manager;

// The values the client keeps in its own avatar for the current Trader visit.
// They are encoded as commodities 17000024..17000031 inside the avatar blob, so
// ClientAvatar does the byte patching and this type only carries the numbers.
internal sealed class TraderCommoditySnapshot
{
	internal long PendingSeed;
	internal int PendingCost;
	internal int FreeRolls;
	internal long OfferTime;
	internal int HqLevel;
	internal int Purchases0;
	internal int Purchases1;
	internal int Purchases2;

	internal static TraderCommoditySnapshot From(TraderVisit visit)
	{
		if (visit == null)
		{
			return new TraderCommoditySnapshot();
		}

		return new TraderCommoditySnapshot
		{
			// A pending opening is reported to the client so its crate button stays
			// locked until command 17 arrives; nothing pending means a clean zero.
			PendingSeed = visit.HasPendingReward ? visit.PendingTime : 0L,
			PendingCost = visit.HasPendingReward ? visit.PendingCost : 0,
			FreeRolls = visit.FreeRolls,
			OfferTime = visit.Start,
			HqLevel = visit.HqLevel,
			Purchases0 = visit.PurchaseCount(0),
			Purchases1 = visit.PurchaseCount(1),
			Purchases2 = visit.PurchaseCount(2)
		};
	}
}

// Server side of the 30.125 Trader.
//
// The client owns no schedule: LogicTraderManager::tick derives its state from the
// two timestamps command 18 carries and the synchronized server time, then
// spawns the world object for that state. The shop rows come from offers.csv and
// the crate comes back as command 17. This class keeps the visit, mirrors every
// mutation the client predicts locally (commands 587 and 529) and answers the
// crate.
//
// Reference: docs/reverse-engineering/TRADER_SHIP_CLIENT_LOGIC_EXACT.md.
internal static class TraderService
{
	// The Trader arrives at a fixed interval; the client never learns the interval,
	// only the window, so the rotation is a server-side choice.
	private const int VisitLengthSeconds = 4 * 24 * 60 * 60;

	// Start the server-side visit window slightly in the past so the visit is already
	// running when the player logs in. Only the server compares against this window
	// (IsActive, the rotation index, the expiry of a stored visit); what the client
	// compares against is ClientWindowStart/ClientWindowEnd below.
	private const int VisitGraceSeconds = 300;

	// The window command 18 carries is NOT the visit window. The client never reads
	// the server clock for the Trader: LogicTraderManager::tick derives "now" itself
	// through LogicGameMode::getServerTimeInSecondsSince1970 as
	//
	//     now = GameMode[0x28] + GameMode[0x2c] + Level[0] + Level[0x48] * 16 / 1000
	//
	// GameMode[0x28]/[0x2c] are written only by GameMode::setStateToLoad, which has no
	// caller anywhere in libg.so, and Level[0] is a member LogicLevel::initializeMembers
	// never touches, so on a device "now" is leftover heap: the test device reports
	// about 836016900 s (1996-06-30), which is 30 years before the server clock. A
	// window expressed in server time therefore always lies in the client's future, the
	// client computes state 1 and every click answers "The Trader is out restocking her
	// supplies" with a 11000+ day countdown.
	//
	// So the wire window is widened to the whole positive 32 bit range. The state gate
	// itself is only "start != -1 && end != -1 && now >= start && now < end" (the -1s
	// are the no-visit sentinel), but start = 1 is also what
	// LogicTraderManager::checkOfferTime needs to keep the offers the avatar
	// commodities carry - it resets free rolls, the HQ snapshot and the purchase
	// counters whenever start >= 1 && traderOfferTimeUpdated < start. TraderVisit
	// keeps the real window, which drives the rotation and every server side check;
	// only the numbers the client compares against its own clock are widened.
	//
	// The one visible cost is the "Trader leaving in ..." label, which counts down to
	// ClientWindowEnd with that same junk clock, so it reads 15179d instead of a couple
	// of days. The clock can be read back out of that label, and the two readings this
	// device produced agree: with end = int.MaxValue the screen said "15179d", and in the
	// earlier run, with the window ending at the client's own now (1789387200), it said
	// "11034d 9h". Both solve to about 836015800 s (1996-06-30), within the same hour, so
	// the value is stable across launches - see ObservedClientClockSeconds, which turns
	// it into the countdown the screen shows.
	//
	// The window stays wide anyway. Narrowing it to clock + a few days would fix the
	// label and nothing else, while making the Trader's existence depend on a number read
	// out of uninitialised memory: the first launch that lands outside the window puts
	// the client back into state 1 and the Trader disappears again, which is the bug this
	// block describes. A cosmetic countdown is not worth that.
	private const int ClientWindowStart = 1;
	private const int ClientWindowEnd = int.MaxValue;

	// What this device's client clock reads, recovered from the countdown the client
	// itself prints: LogicTraderManager formats (ClientWindowEnd - clock) as days and
	// hours ("11034d 9h", "15179d"), so the screen reports the one number the server
	// cannot see. 836015800 reproduces both readings exactly and is the value the two
	// independent windows bracket to within the hour.
	//
	// Logging only: it is what the screen mirror below evaluates the client's own state
	// and countdown with. Nothing on the wire depends on it - the window above makes the
	// state 2 for any positive clock - which is the point, since the real value lives in
	// the client's heap.
	private const long ObservedClientClockSeconds = 836015800L;

	private const int FreeRollsPerVisit = 1;
	private const int GachaTicketCost = 3;
	private const int TicketGlobalId = 3000023;
	private const int ScrapGlobalId = 3000022;

	private static readonly object SyncRoot = new object();
	private static List<CrateRewardOption> _cratePool;
	private static int _commandId = 100;

	private sealed class CrateRewardOption
	{
		internal int GlobalId;
		internal string Name;
		internal int Minimum;
		internal int Maximum;
		internal int MinimumHqLevel;
		internal int PerHqLevel;
	}

	// The Trader's own clock: the real server time, deliberately not
	// ClientTimeManager.GetClientUnixTime. The per-player client clock is pinned for
	// test players (100026 sits at 2026-09-14 forever), and a visit measured with a
	// pinned clock never expires: the rotation index never moves and, worse, the free
	// crate is consumed on the visit's first opening and never comes back, so every
	// crate after the first one costs the flat GachaTicketCost forever. That is the
	// "the crate always costs 3 Tickets" report. Nothing the client sees depends on the
	// visit clock (command 18 carries the widened window, and the avatar commodities
	// carry counters, not times), so the Trader can safely run on the server clock even
	// for a pinned player. For everyone else the two clocks are the same number.
	private static long TraderNow()
	{
		return ClientTimeManager.GetServerUnixTime();
	}

	// The current visit, rolled if there is none or the stored one has expired.
	//
	// announceFreeRoll says whether the client is about to be TOLD about the visit by
	// the one channel that can carry its free-crate count, the login avatar blob
	// (commodity 17000026). The free roll is armed only on those announcements: the
	// client's own counter (LogicClientAvatar::getTraderFreeRewardCount) is what prices
	// the crate button, and it only changes when the blob re-arms it or when the
	// client's LogicTraderManager::checkOfferTime fires - which cannot happen here,
	// because the wire window is the constant 1..int.MaxValue and the blob's
	// 17000027 (visit.Start) is always >= 1, so the reset is skipped forever. A visit
	// rolled mid-session is therefore rolled WITHOUT the free roll (the client still
	// shows 0 free and prices the crate at 3 Tickets - charging 0 server-side would
	// silently disagree by 3), and its free crate arrives with the next login instead.
	internal static TraderVisit EnsureVisit(ClientAvatar avatar, bool announceFreeRoll)
	{
		bool rolled;
		return EnsureVisit(avatar, announceFreeRoll, out rolled);
	}

	internal static TraderVisit EnsureVisit(ClientAvatar avatar, bool announceFreeRoll, out bool rolled)
	{
		rolled = false;
		if (avatar == null)
		{
			return null;
		}

		long now = TraderNow();
		TraderVisit visit = avatar.Trader;
		if (visit != null && visit.IsActive(now))
		{
			return visit;
		}

		rolled = true;
		visit = RollVisit(avatar, now, announceFreeRoll);
		avatar.Trader = visit;

		TraderOfferSet set = TraderOfferCatalog.GetSet(visit.OfferSet);
		Logger.Write($"[Trader] rolled a visit for player {avatar.UserID}: set {visit.OfferSet} " +
			$"({(set == null ? "?" : set.Name)}), HQ snapshot {visit.HqLevel}, " +
			$"window {visit.Start}..{visit.End}, visit clock {now}, " +
			$"free roll {(announceFreeRoll ? "armed (announced)" : "held (mid-session, announced at next login)")}.");
		VictoryPointManager.PersistAvatar(avatar);
		return visit;
	}

	private static TraderVisit RollVisit(ClientAvatar avatar, long now, bool armFreeRoll)
	{
		long index = now / VisitLengthSeconds;
		if (index < 0)
		{
			index = 0;
		}

		return new TraderVisit
		{
			Start = now - VisitGraceSeconds,
			End = now - VisitGraceSeconds + VisitLengthSeconds,
			OfferSet = (int)(index % TraderOfferCatalog.OfferSetCount),
			// The client snapshots the HQ when a visit starts and keeps using that
			// snapshot, so resolution has to use the same number (17000031).
			HqLevel = avatar.HQLevel,
			FreeRolls = armFreeRoll ? FreeRollsPerVisit : 0
		};
	}

	internal static TraderCommoditySnapshot GetCommoditySnapshot(ClientAvatar avatar)
	{
		// The login blob IS the announcement: 17000026 in it is the free-crate count
		// the client prices the button with, so a visit rolled for this encode carries
		// the free roll.
		return TraderCommoditySnapshot.From(EnsureVisit(avatar, announceFreeRoll: true));
	}

	// Sends command 18, plus the reward of an opening that was never delivered.
	// Called after OwnHomeDataMessage so the client already has the visit's
	// commodities when it processes the state command.
	internal static void SendState(Device device)
	{
		if (device == null || device.Player == null || device.Player.Avatar == null)
		{
			return;
		}

		ClientAvatar avatar = device.Player.Avatar;
		TraderVisit visit = EnsureVisit(avatar, announceFreeRoll: true);
		if (visit == null)
		{
			return;
		}

		SendVisitCommand(device, avatar, visit);

		LogClientScreen(avatar, visit);

		if (visit.HasPendingReward)
		{
			// Finish the opening the client was never told about, then drop it: the
			// client clears its pending seed when it applies command 17, so a second
			// delivery of the same seed would be rejected as an unauthorised reward.
			SendReward(device, visit, visit.PendingGlobalIds, visit.PendingAmounts);
			visit.ClearPending();
			Persist(device);
		}
	}

	// The command-18 half of SendState, kept separate so a visit that re-rolls
	// mid-session can push the new offer set to a client that is already sitting on
	// the Trader screen. Without this push the client would keep displaying the
	// expired visit's three boxes while the server validates the purchase against
	// the new set.
	private static void SendVisitCommand(Device device, ClientAvatar avatar, TraderVisit visit)
	{
		device.SendServerCommand(new SetTraderStateCommand(device)
		{
			ServerCommandId = NextCommandId(),
			ExecuteSubTick = 0,
			// Widened on purpose: the client compares these against its own clock, and
			// that clock is not the server's. See ClientWindowStart/ClientWindowEnd.
			StartUnixSeconds = ClientWindowStart,
			EndUnixSeconds = ClientWindowEnd,
			OfferDataId = TraderOfferCatalog.GetOfferDataId(visit.OfferSet)
		}, forceExecute: true);

		Logger.Write($"[Trader] sent command 18 to player {avatar.UserID}: client window " +
			$"{ClientWindowStart}..{ClientWindowEnd} (state 2 for any client clock in that range), " +
			$"offer data id {TraderOfferCatalog.GetOfferDataId(visit.OfferSet)}, " +
			$"server visit window {visit.Start}..{visit.End}.");
	}

	// Command 587. The client applies the purchase predictively; this mirrors the
	// same offers.csv row, so both sides end up with the same cost, reward and
	// per-slot counter.
	internal static bool BuyOffer(Device device, int slot)
	{
		if (device == null || device.Player == null || device.Player.Avatar == null)
		{
			Logger.WriteWarning($"[Trader] buy for slot {slot} ignored: no logged-in player.");
			return false;
		}

		ClientAvatar avatar = device.Player.Avatar;
		bool rolled;
		TraderVisit visit = EnsureVisit(avatar, announceFreeRoll: false, out rolled);
		if (rolled)
		{
			// The visit the client is looking at just expired under it; tell it about
			// the replacement before validating the purchase against the new set.
			SendVisitCommand(device, avatar, visit);
		}
		if (!IsVisitActive(avatar, visit, "buy"))
		{
			return false;
		}

		TraderOfferRow row = TraderOfferCatalog.ResolveForSlot(visit.OfferSet, slot, visit.HqLevel);
		if (row == null)
		{
			Logger.WriteWarning($"[Trader] player {avatar.UserID} buy slot {slot} ignored: " +
				$"set {visit.OfferSet} has no eligible row for HQ snapshot {visit.HqLevel}.");
			return false;
		}

		if (visit.PurchaseCount(slot) >= row.PurchaseLimit)
		{
			Logger.WriteWarning($"[Trader] player {avatar.UserID} buy slot {slot} ignored: " +
				$"limit {row.PurchaseLimit} already reached.");
			return false;
		}

		int balance = GetResource(avatar, row.CostResourceGlobalId);
		if (balance < row.CostAmount)
		{
			Logger.WriteWarning($"[Trader] player {avatar.UserID} buy slot {slot} ignored: " +
				$"needs {row.CostAmount} {ClientTexts.ResourceName(row.CostResourceGlobalId, row.CostResourceName)} " +
				$"but has {balance}.");
			return false;
		}

		lock (ResourcesManager.GetPlayerLock(avatar.UserID))
		{
			SetResource(avatar, row.CostResourceGlobalId, balance - row.CostAmount);
			SetResource(avatar, row.OfferResourceGlobalId, GetResource(avatar, row.OfferResourceGlobalId) + row.OfferAmount);
			visit.AddPurchase(slot);
			PersistInsideLock(device);
		}

		Logger.Write($"[Trader] player {avatar.UserID} bought box {slot + 1} of set {visit.OfferSet}: " +
			$"-{row.CostAmount} {ClientTexts.ResourceName(row.CostResourceGlobalId, row.CostResourceName)}, " +
			$"+{row.OfferAmount} {ClientTexts.ResourceName(row.OfferResourceGlobalId, row.OfferResourceName)}, " +
			$"purchases now {visit.PurchaseCount(slot)}/{row.PurchaseLimit}.");
		return true;
	}

	// Command 529, the crate. The client sends no slot, seed or cost: it only marks
	// its own pending transaction, so the server decides the contents.
	internal static bool OpenCrate(Device device)
	{
		if (device == null || device.Player == null || device.Player.Avatar == null)
		{
			Logger.WriteWarning("[Trader] crate opening ignored: no logged-in player.");
			return false;
		}

		ClientAvatar avatar = device.Player.Avatar;
		bool rolled;
		TraderVisit visit = EnsureVisit(avatar, announceFreeRoll: false, out rolled);
		if (rolled)
		{
			// Same as in BuyOffer: the client's screen still shows the expired visit,
			// so push the new offer set before answering the crate. The free roll of
			// this mid-session visit is deliberately NOT armed (see EnsureVisit): the
			// client has already priced its own press at 3 Tickets, and the crate
			// below must charge what the client charged.
			SendVisitCommand(device, avatar, visit);
		}
		if (!IsVisitActive(avatar, visit, "crate"))
		{
			return false;
		}

		// The client refuses command 529 while its own pending seed is positive, so a
		// record still sitting here means the client already applied its reward.
		if (visit.HasPendingReward)
		{
			visit.ClearPending();
		}

		long now = TraderNow();
		int cost = visit.FreeRolls > 0 ? 0 : GachaTicketCost;
		if (cost > 0)
		{
			int tickets = GetResource(avatar, TicketGlobalId);
			if (tickets < cost)
			{
				Logger.WriteWarning($"[Trader] player {avatar.UserID} crate ignored: needs {cost} " +
					$"{ClientTexts.ResourceName(TicketGlobalId, "Tickets")} but has {tickets}.");
				return false;
			}
		}

		visit.Rolls++;
		List<int> globalIds;
		List<int> amounts;
		BuildCrateRewards(avatar, visit, out globalIds, out amounts);

		lock (ResourcesManager.GetPlayerLock(avatar.UserID))
		{
			if (cost > 0)
			{
				SetResource(avatar, TicketGlobalId, GetResource(avatar, TicketGlobalId) - cost);
			}

			for (int i = 0; i < globalIds.Count; i++)
			{
				SetResource(avatar, globalIds[i], GetResource(avatar, globalIds[i]) + amounts[i]);
			}

			if (visit.FreeRolls > 0)
			{
				visit.FreeRolls--;
			}

			visit.PendingTime = now;
			visit.PendingCost = cost;
			visit.PendingGlobalIds = new List<int>(globalIds);
			visit.PendingAmounts = new List<int>(amounts);
			PersistInsideLock(device);
		}

		Logger.Write($"[Trader] player {avatar.UserID} opened crate #{visit.Rolls} of set {visit.OfferSet} " +
			$"for {cost} Tickets: {Describe(globalIds, amounts)}.");
		SendReward(device, visit, globalIds, amounts);
		return true;
	}

	private static bool IsVisitActive(ClientAvatar avatar, TraderVisit visit, string action)
	{
		long now = TraderNow();
		if (visit != null && visit.IsActive(now))
		{
			return true;
		}

		Logger.WriteWarning($"[Trader] player {avatar.UserID} {action} ignored: no active Trader visit " +
			$"(visit clock {now}, window {(visit == null ? "none" : visit.Start + ".." + visit.End)}).");
		return false;
	}

	private static void SendReward(Device device, TraderVisit visit, List<int> globalIds, List<int> amounts)
	{
		device.SendServerCommand(new TraderRewardsCommand(device)
		{
			ServerCommandId = NextCommandId(),
			ExecuteSubTick = 0,
			// 0 is the conservative visualisation: this build never reads the member,
			// and the reward screen lays itself out from the pair count.
			RewardVisualizationType = 0,
			// -1 is the ordinary crate path: it is the only category that clears the
			// client's pending seed, and it must be the only one used for a roll.
			RewardCategory = -1,
			ResourceGlobalIds = new List<int>(globalIds),
			Amounts = new List<int>(amounts)
		}, forceExecute: true);

		Logger.Write($"[Trader] sent 24111/type 17 to player {device.Player.Avatar.UserID} " +
			$"(visit set {visit.OfferSet}): {Describe(globalIds, amounts)}.");
	}

	private static string Describe(List<int> globalIds, List<int> amounts)
	{
		string text = string.Empty;
		for (int i = 0; i < globalIds.Count; i++)
		{
			int amount = i < amounts.Count ? amounts[i] : 0;
			text += (i > 0 ? ", " : string.Empty) +
				$"{amount} {ClientTexts.ResourceName(globalIds[i], TraderOfferCatalog.GetResourceName(globalIds[i]))} " +
				$"({globalIds[i]})";
		}
		return text.Length == 0 ? "(nothing)" : text;
	}

	// The Trader popup, rendered from the same inputs the client has and in the client's
	// own strings (ClientTexts), so a log line can be compared with a screenshot. That is
	// the point of it: the shop used to be described in csv vocabulary ("set 7", "slot 0",
	// "1000 Diamonds -> 30 Ticket"), which is exactly why a shop resolved from the wrong
	// offers.csv block could look plausible here and wrong on the device. The bracketed
	// tail of each line keeps the server-side numbers for debugging, and "(Buy with ...)"
	// is the popup's own phrasing transcribed from the screen - it is composed in code,
	// not a TID in texts.csv.
	private static void LogClientScreen(ClientAvatar avatar, TraderVisit visit)
	{
		// LogicTraderManager::tick: start != -1 && end != -1 && now >= start && now < end.
		// The -1 pair is the client's no-visit sentinel, which is why the gate is not a
		// "start >= 1" test, and "now" is the clock recovered below.
		bool state2 = ClientWindowStart != -1 && ClientWindowEnd != -1 &&
			ObservedClientClockSeconds >= ClientWindowStart && ObservedClientClockSeconds < ClientWindowEnd;

		Logger.Write($"[Trader] screen for player {avatar.UserID}: client state {(state2 ? 2 : 1)} from window " +
			$"{ClientWindowStart}..{ClientWindowEnd} and client clock {ObservedClientClockSeconds}. " +
			$"[server window {visit.Start}..{visit.End}, set {visit.OfferSet}, HQ snapshot {visit.HqLevel}]");

		if (!state2)
		{
			Logger.Write($"[Trader]   {ClientTexts.Get("TID_TRADER_IS_AWAY_MESSAGE")}");
			return;
		}

		Logger.Write($"[Trader]   {ClientTexts.Get("TID_TRADER_CRATE_NAME")}");
		if (visit.HasPendingReward)
		{
			Logger.Write($"[Trader]     {ClientTexts.Get("TID_TRADER_CRATE_PENDING")}");
		}
		else
		{
			string cost = visit.FreeRolls > 0
				? ClientTexts.Get("TID_FREE")
				: $"{GachaTicketCost} {ClientTexts.ResourceName(TicketGlobalId, "Ticket")}";
			Logger.Write($"[Trader]     {ClientTexts.Get("TID_BUTTON_BUY_OFFER")}: {cost}   " +
				$"[free rolls {visit.FreeRolls}, rolls {visit.Rolls}]");
		}

		Logger.Write($"[Trader]   {ClientTexts.Get("TID_OFFERS")}");
		for (int slot = 0; slot < TraderOfferCatalog.SlotCount; slot++)
		{
			TraderOfferRow row = TraderOfferCatalog.ResolveForSlot(visit.OfferSet, slot, visit.HqLevel);
			if (row == null)
			{
				Logger.Write($"[Trader]     {ClientTexts.Get("TID_NO_TRADER_OFFER_PURCHASES_LEFT")}   " +
					$"[slot {slot}: offers.csv has no row this HQ snapshot reaches]");
				continue;
			}

			// TID_OFFERS_AVAILABLE is "x<number> Available" and the popup replaces both
			// the number and, when the limit is spent, the whole label with "Sold out!".
			int left = row.PurchaseLimit - visit.PurchaseCount(slot);
			string availability = left > 0
				? ClientTexts.Get("TID_OFFERS_AVAILABLE").Replace("<number>", left.ToString(CultureInfo.InvariantCulture))
				: ClientTexts.Get("TID_NO_TRADER_OFFER_PURCHASES_LEFT");
			Logger.Write($"[Trader]     {ClientTexts.ResourceName(row.OfferResourceGlobalId, row.OfferResourceName)} " +
				$"{row.OfferAmount} (Buy with " +
				$"{row.CostAmount} {ClientTexts.ResourceName(row.CostResourceGlobalId, row.CostResourceName)}) " +
				$"{availability}   [{row}, bought {visit.PurchaseCount(slot)}/{row.PurchaseLimit}]");
		}

		Logger.Write($"[Trader]   {ClientTexts.Get("TID_TRADER_LEAVING_IN_MESSAGE").Replace("<time>", CountdownText())}" +
			$"   [client window end {ClientWindowEnd} - client clock {ObservedClientClockSeconds}]");
		Logger.Write($"[Trader]   {GetResource(avatar, TicketGlobalId)} " +
			$"{ClientTexts.ResourceName(TicketGlobalId, "Ticket")}, {GetResource(avatar, ScrapGlobalId)} " +
			$"{ClientTexts.ResourceName(ScrapGlobalId, "Scrap")}   [the two counters under the popup]");
	}

	// TID_TRADER_LEAVING_IN_MESSAGE's <time>: LogicTraderManager formats the remainder as
	// days and hours, which is where the screen's "11034d 9h" and "15179d" come from.
	private static string CountdownText()
	{
		long seconds = ClientWindowEnd - ObservedClientClockSeconds;
		long days = seconds / 86400;
		long hours = seconds % 86400 / 3600;
		return hours > 0 ? $"{days}d {hours}h" : $"{days}d";
	}

	// 2..4 explicit pairs, computed from the visit so a reconnect or a resend cannot
	// reroll them. The original server's weights are not in the client binary (the
	// base LogicAvatarChangeListener::deliverTraderReward only frees the array), so
	// this table is a server-side choice; every id is a real resource global id,
	// which is exactly what LogicTraderRewardsCommand::execute validates.
	private static void BuildCrateRewards(ClientAvatar avatar, TraderVisit visit, out List<int> globalIds, out List<int> amounts)
	{
		globalIds = new List<int>();
		amounts = new List<int>();

		List<CrateRewardOption> eligible = new List<CrateRewardOption>();
		foreach (CrateRewardOption option in CratePool)
		{
			if (option.MinimumHqLevel <= visit.HqLevel)
			{
				eligible.Add(option);
			}
		}

		if (eligible.Count == 0)
		{
			return;
		}

		Random random = new Random(CrateSeed(avatar.UserID, visit));
		for (int i = eligible.Count - 1; i > 0; i--)
		{
			int j = random.Next(i + 1);
			CrateRewardOption swap = eligible[i];
			eligible[i] = eligible[j];
			eligible[j] = swap;
		}

		int pairs = 2 + random.Next(3);
		if (pairs > eligible.Count)
		{
			pairs = eligible.Count;
		}

		for (int i = 0; i < pairs; i++)
		{
			CrateRewardOption option = eligible[i];
			int amount = option.Minimum + random.Next(option.Maximum - option.Minimum + 1);
			if (option.PerHqLevel > 0)
			{
				amount *= visit.HqLevel + 1;
			}

			globalIds.Add(option.GlobalId);
			amounts.Add(amount);
		}
	}

	private static int CrateSeed(long userId, TraderVisit visit)
	{
		unchecked
		{
			long seed = userId * 2654435761L + visit.Start * 2246822519L + (visit.Rolls + 1) * 3266489917L;
			return (int)(seed & 0x7FFFFFFF);
		}
	}

	private static List<CrateRewardOption> CratePool
	{
		get
		{
			if (_cratePool == null)
			{
				lock (SyncRoot)
				{
					if (_cratePool == null)
					{
						List<CrateRewardOption> pool = new List<CrateRewardOption>();
						AddOption(pool, "Ticket", 1, 3, 0);
						AddOption(pool, "Diamonds", 5, 25, 0);
						AddOption(pool, "Resource1", 15000, 25000, 0, 1);
						AddOption(pool, "Resource2", 15000, 25000, 0, 1);
						AddOption(pool, "Resource3", 15000, 25000, 0, 1);
						AddOption(pool, "Resource4", 15000, 25000, 0, 1);
						AddOption(pool, "CommonPiece", 2, 6, 3);
						AddOption(pool, "CommonPieceIce", 2, 6, 3);
						AddOption(pool, "CommonPieceFire", 2, 6, 3);
						AddOption(pool, "CommonPieceDark", 2, 6, 3);
						AddOption(pool, "PowerStone", 1, 3, 5);
						AddOption(pool, "RarePiece", 2, 5, 5);
						AddOption(pool, "RarePieceIce", 2, 5, 5);
						AddOption(pool, "RarePieceFire", 2, 5, 5);
						AddOption(pool, "RarePieceDark", 2, 5, 5);
						AddOption(pool, "EpicPiece", 1, 3, 9);
						AddOption(pool, "EpicPieceIce", 1, 3, 9);
						AddOption(pool, "EpicPieceFire", 1, 3, 9);
						AddOption(pool, "EpicPieceDark", 1, 3, 9);
						AddOption(pool, "ProtoPart1", 1, 1, 12);
						AddOption(pool, "ProtoPart2", 1, 1, 12);
						AddOption(pool, "ProtoPart3", 1, 1, 12);
						AddOption(pool, "ProtoPart4", 1, 1, 12);
						AddOption(pool, "Scrap", 1, 2, 12);
						Logger.Write($"[Trader] crate pool holds {pool.Count} reward options.");
						_cratePool = pool;
					}
				}
			}

			return _cratePool;
		}
	}

	private static void AddOption(List<CrateRewardOption> pool, string resourceName, int minimum, int maximum, int minimumHqLevel, int perHqLevel = 0)
	{
		int globalId = TraderOfferCatalog.GetResourceGlobalId(resourceName);
		if (globalId < 0)
		{
			Logger.WriteWarning($"[Trader] crate reward \"{resourceName}\" is not a resource in this client and is skipped.");
			return;
		}

		pool.Add(new CrateRewardOption
		{
			GlobalId = globalId,
			Name = resourceName,
			Minimum = minimum,
			Maximum = maximum,
			MinimumHqLevel = minimumHqLevel,
			PerHqLevel = perHqLevel
		});
	}

	// Global id -> avatar field. The ids are the client's resource global ids
	// (3000000 + the row index of csv/resources.csv).
	internal static int GetResource(ClientAvatar avatar, int globalId)
	{
		switch (globalId)
		{
			case 3000000: return avatar.Resource_Diamonds;
			case 3000001: return avatar.Resource_Resource1;
			case 3000002: return avatar.Resource_Resource2;
			case 3000003: return avatar.Resource_Resource3;
			case 3000004: return avatar.Resource_Resource4;
			case 3000005: return avatar.Resource_CommonPiece;
			case 3000006: return avatar.Resource_RarePiece;
			case 3000007: return avatar.Resource_EpicPiece;
			case 3000008: return avatar.Resource_CommonPieceIce;
			case 3000009: return avatar.Resource_RarePieceIce;
			case 3000010: return avatar.Resource_EpicPieceIce;
			case 3000011: return avatar.Resource_CommonPieceFire;
			case 3000012: return avatar.Resource_RarePieceFire;
			case 3000013: return avatar.Resource_EpicPieceFire;
			case 3000014: return avatar.Resource_CommonPieceDark;
			case 3000015: return avatar.Resource_RarePieceDark;
			case 3000016: return avatar.Resource_EpicPieceDark;
			case 3000017: return avatar.Resource_PowerStone;
			case 3000018: return avatar.Resource_ProtoPart1;
			case 3000019: return avatar.Resource_ProtoPart2;
			case 3000020: return avatar.Resource_ProtoPart3;
			case 3000021: return avatar.Resource_ProtoPart4;
			case 3000022: return avatar.Resource_Scrap;
			case 3000023: return avatar.Resource_Ticket;
			default:
				Logger.WriteWarning($"[Trader] resource global id {globalId} has no avatar field.");
				return 0;
		}
	}

	internal static void SetResource(ClientAvatar avatar, int globalId, int value)
	{
		switch (globalId)
		{
			case 3000000: avatar.Resource_Diamonds = value; break;
			case 3000001: avatar.Resource_Resource1 = value; break;
			case 3000002: avatar.Resource_Resource2 = value; break;
			case 3000003: avatar.Resource_Resource3 = value; break;
			case 3000004: avatar.Resource_Resource4 = value; break;
			case 3000005: avatar.Resource_CommonPiece = value; break;
			case 3000006: avatar.Resource_RarePiece = value; break;
			case 3000007: avatar.Resource_EpicPiece = value; break;
			case 3000008: avatar.Resource_CommonPieceIce = value; break;
			case 3000009: avatar.Resource_RarePieceIce = value; break;
			case 3000010: avatar.Resource_EpicPieceIce = value; break;
			case 3000011: avatar.Resource_CommonPieceFire = value; break;
			case 3000012: avatar.Resource_RarePieceFire = value; break;
			case 3000013: avatar.Resource_EpicPieceFire = value; break;
			case 3000014: avatar.Resource_CommonPieceDark = value; break;
			case 3000015: avatar.Resource_RarePieceDark = value; break;
			case 3000016: avatar.Resource_EpicPieceDark = value; break;
			case 3000017: avatar.Resource_PowerStone = value; break;
			case 3000018: avatar.Resource_ProtoPart1 = value; break;
			case 3000019: avatar.Resource_ProtoPart2 = value; break;
			case 3000020: avatar.Resource_ProtoPart3 = value; break;
			case 3000021: avatar.Resource_ProtoPart4 = value; break;
			case 3000022: avatar.Resource_Scrap = value; break;
			case 3000023: avatar.Resource_Ticket = value; break;
			default:
				Logger.WriteWarning($"[Trader] resource global id {globalId} cannot be stored.");
				break;
		}
	}

	private static int NextCommandId()
	{
		lock (SyncRoot)
		{
			_commandId++;
			if (_commandId > 2000000)
			{
				_commandId = 100;
			}
			return _commandId;
		}
	}

	private static void Persist(Device device)
	{
		ClientAvatar avatar = device.Player.Avatar;
		lock (ResourcesManager.GetPlayerLock(avatar.UserID))
		{
			PersistInsideLock(device);
		}
	}

	private static void PersistInsideLock(Device device)
	{
		try
		{
			// One acknowledged player update contains resources, purchase/free
			// roll counters, pending reward and the paired home.
			PlayerSaveMysqlMirror.Save(device.Player);
		}
		catch (Exception ex)
		{
			Logger.WriteError($"[Trader] could not persist player {device.Player.Avatar.UserID}: {ex}");
			throw;
		}
	}
}
