using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UCS.Core;
using UCS.Logic.Manager;
using UCS.Packets;
using UCS.Packets.Commands.Server;

namespace UCS.Logic.Trader;

/// <summary>
/// Authoritative Trader transaction service for the inspected HBS snapshot.
/// Device.Process already serializes player commands; the player lock also covers
/// home-message and administrative callers.
/// </summary>
internal static class TraderService
{
	private const int VisitDurationSeconds = 72 * 60 * 60;
	private const int AwayDurationSeconds = 24 * 60 * 60;
	private const int FreeCratesPerVisit = 1;
	private const int PaidCrateTicketCost = 3;

	internal static void PrepareForHome(Device device)
	{
		if (!TryGetContext(device, out Level level, out ClientAvatar avatar))
		{
			return;
		}

		lock (ResourcesManager.GetPlayerLock(avatar.UserID))
		{
			if (EnsureCurrentVisit(avatar, UnixNow()))
			{
				TryPersist(level, "prepare home");
			}
		}
	}

	internal static void SendState(Device device)
	{
		if (!TryGetContext(device, out Level _, out ClientAvatar avatar))
		{
			return;
		}

		TraderPlayerState state;
		lock (ResourcesManager.GetPlayerLock(avatar.UserID))
		{
			EnsureCurrentVisit(avatar, UnixNow());
			state = avatar.Trader.Clone();
		}

		device.SendServerCommand(new SetTraderStateCommand(device)
		{
			ServerCommandId = TraderServerCommandId.Next(),
			ExecuteSubTick = 0,
			StartUnixSeconds = state.VisitStartUnixSeconds,
			EndUnixSeconds = state.VisitEndUnixSeconds,
			OfferDataId = 55000000 + state.OfferSetIndex
		});
	}

	internal static bool TryBuyOffer(Device device, int slotIndex, out string failureReason)
	{
		if (!TryGetContext(device, out Level level, out ClientAvatar avatar))
		{
			failureReason = "player is not logged in";
			return false;
		}

		lock (ResourcesManager.GetPlayerLock(avatar.UserID))
		{
			int now = UnixNow();
			EnsureCurrentVisit(avatar, now);
			TraderPlayerState state = avatar.Trader;
			if (!IsActive(state, now))
			{
				failureReason = "Trader visit is not active";
				return false;
			}
			if (slotIndex < 0 || slotIndex >= state.OfferPurchasesMade.Length)
			{
				failureReason = $"invalid slot {slotIndex}";
				return false;
			}

			TraderOfferRow offer = TraderOfferCatalog.Current.Resolve(
				state.OfferSetIndex,
				slotIndex,
				state.OfferHqLevel,
				resourceId => TraderResourceWallet.IsUnlocked(avatar, resourceId));
			if (offer == null)
			{
				failureReason = "no client-visible offer resolves for this set/HQ/slot";
				return false;
			}
			if (state.OfferPurchasesMade[slotIndex] >= offer.PurchaseLimit)
			{
				failureReason = $"slot {slotIndex} purchase limit reached";
				return false;
			}

			TraderResourceDelta[] deltas =
			{
				new TraderResourceDelta(offer.CostResourceGlobalId, -offer.CostAmount),
				new TraderResourceDelta(offer.RewardResourceGlobalId, offer.RewardAmount)
			};
			Dictionary<int, int> balances = TraderResourceWallet.Capture(
				avatar,
				deltas.Select(value => value.GlobalId));
			TraderPlayerState stateBefore = state.Clone();

			if (!TraderResourceWallet.TryApply(avatar, deltas, out failureReason))
			{
				return false;
			}
			state.OfferPurchasesMade[slotIndex]++;

			try
			{
				Persist(level);
			}
			catch (Exception exception)
			{
				TraderResourceWallet.Restore(avatar, balances);
				avatar.Trader = stateBefore;
				failureReason = "save failed: " + exception.Message;
				return false;
			}

			failureReason = null;
			return true;
		}
	}

	internal static bool TryOpenCrate(
		Device device,
		out IReadOnlyList<TraderRewardPair> rewards,
		out string failureReason)
	{
		rewards = Array.Empty<TraderRewardPair>();
		if (!TryGetContext(device, out Level level, out ClientAvatar avatar))
		{
			failureReason = "player is not logged in";
			return false;
		}

		lock (ResourcesManager.GetPlayerLock(avatar.UserID))
		{
			int now = UnixNow();
			EnsureCurrentVisit(avatar, now);
			TraderPlayerState state = avatar.Trader;
			if (!IsActive(state, now))
			{
				failureReason = "Trader visit is not active";
				return false;
			}
			if (state.PendingRewardSeed > 0)
			{
				failureReason = "a Trader crate transaction is already pending";
				return false;
			}

			bool useFreeCrate = state.FreeRewardCount > 0;
			int ticketCost = useFreeCrate ? 0 : PaidCrateTicketCost;
			TraderResourceWallet.TryGet(avatar, 3000023, out int tickets);
			if (tickets < ticketCost)
			{
				failureReason = $"not enough Tickets: need {ticketCost}, have {tickets}";
				return false;
			}

			TraderPlayerState stateBefore = state.Clone();
			state.PendingRewardSeed = Math.Max(1, now);
			state.PendingRewardTicketCost = ticketCost;
			if (useFreeCrate)
			{
				state.FreeRewardCount--;
			}

			IReadOnlyList<TraderRewardPair> selected;
			try
			{
				selected = TraderCrateRewardGenerator.Create(avatar, state, state.PendingRewardSeed);
			}
			catch (Exception exception)
			{
				avatar.Trader = stateBefore;
				failureReason = "reward generation failed: " + exception.Message;
				return false;
			}

			List<TraderResourceDelta> deltas = new List<TraderResourceDelta>(selected.Count + 1);
			if (ticketCost > 0)
			{
				deltas.Add(new TraderResourceDelta(3000023, -ticketCost));
			}
			foreach (TraderRewardPair reward in selected)
			{
				deltas.Add(new TraderResourceDelta(reward.ResourceGlobalId, reward.Amount));
			}

			Dictionary<int, int> balances = TraderResourceWallet.Capture(
				avatar,
				deltas.Select(value => value.GlobalId));
			if (!TraderResourceWallet.TryApply(avatar, deltas, out failureReason))
			{
				avatar.Trader = stateBefore;
				return false;
			}

			if (state.GeneralRewardIndex == int.MaxValue)
			{
				TraderResourceWallet.Restore(avatar, balances);
				avatar.Trader = stateBefore;
				failureReason = "Trader general reward index is exhausted";
				return false;
			}
			state.GeneralRewardIndex++;
			state.PendingRewardSeed = 0;
			state.PendingRewardTicketCost = 0;

			try
			{
				Persist(level);
			}
			catch (Exception exception)
			{
				TraderResourceWallet.Restore(avatar, balances);
				avatar.Trader = stateBefore;
				failureReason = "save failed: " + exception.Message;
				return false;
			}

			rewards = selected;
			failureReason = null;
			return true;
		}
	}

	private static bool EnsureCurrentVisit(ClientAvatar avatar, int now)
	{
		TraderPlayerState state = avatar.Trader ??= new TraderPlayerState();
		state.Normalize();
		int setCount = TraderOfferCatalog.Current.SetCount;
		bool changed = false;

		if (state.VisitStartUnixSeconds < 0 ||
			state.VisitEndUnixSeconds <= state.VisitStartUnixSeconds ||
			state.OfferSetIndex < 0 || state.OfferSetIndex >= setCount)
		{
			state.VisitStartUnixSeconds = Math.Max(1, now - 1);
			state.VisitEndUnixSeconds = checked(state.VisitStartUnixSeconds + VisitDurationSeconds);
			state.OfferSetIndex = SelectOfferSet(avatar.UserID, state.VisitStartUnixSeconds, setCount);
			ResetForScheduledVisit(state);
			changed = true;
		}
		else if (now >= state.VisitEndUnixSeconds)
		{
			long firstNextStart = (long)state.VisitEndUnixSeconds + AwayDurationSeconds;
			long cycleLength = VisitDurationSeconds + AwayDurationSeconds;
			long offset = Math.Max(0, (long)now - firstNextStart);
			long cycle = offset / cycleLength;
			long nextStart = firstNextStart + cycle * cycleLength;
			if (now >= nextStart + VisitDurationSeconds)
			{
				nextStart += cycleLength;
			}
			if (nextStart > int.MaxValue - VisitDurationSeconds)
			{
				throw new InvalidOperationException("Trader visit timestamp exceeds int32 range.");
			}

			state.VisitStartUnixSeconds = (int)nextStart;
			state.VisitEndUnixSeconds = (int)nextStart + VisitDurationSeconds;
			state.OfferSetIndex = SelectOfferSet(avatar.UserID, state.VisitStartUnixSeconds, setCount);
			ResetForScheduledVisit(state);
			changed = true;
		}

		if (IsActive(state, now) && state.OfferTimeUpdated < state.VisitStartUnixSeconds)
		{
			state.OfferTimeUpdated = now;
			state.OfferHqLevel = TraderResourceWallet.GetZeroBasedHqLevel(avatar);
			state.FreeRewardCount = FreeCratesPerVisit;
			Array.Clear(state.OfferPurchasesMade, 0, state.OfferPurchasesMade.Length);
			state.PendingRewardSeed = 0;
			state.PendingRewardTicketCost = 0;
			changed = true;
		}

		return changed;
	}

	private static void ResetForScheduledVisit(TraderPlayerState state)
	{
		state.OfferTimeUpdated = 0;
		state.OfferHqLevel = 0;
		state.FreeRewardCount = 0;
		Array.Clear(state.OfferPurchasesMade, 0, state.OfferPurchasesMade.Length);
		state.PendingRewardSeed = 0;
		state.PendingRewardTicketCost = 0;
	}

	private static bool IsActive(TraderPlayerState state, int now)
	{
		return state.VisitStartUnixSeconds <= now && now < state.VisitEndUnixSeconds;
	}

	private static int SelectOfferSet(long playerId, int visitStart, int setCount)
	{
		unchecked
		{
			uint value = (uint)playerId ^ (uint)(playerId >> 32) ^ (uint)visitStart;
			value ^= value >> 16;
			value *= 0x7FEB352Du;
			value ^= value >> 15;
			return (int)(value % (uint)setCount);
		}
	}

	private static int UnixNow()
	{
		long now = TimeManager.getLocalTimeStamp();
		return (int)Math.Clamp(now, 1, int.MaxValue);
	}

	private static bool TryGetContext(Device device, out Level level, out ClientAvatar avatar)
	{
		level = device?.Player;
		avatar = level?.Avatar;
		return level != null && avatar != null && avatar.UserID > 0;
	}

	private static void Persist(Level level)
	{
		ClientAvatar avatar = level.Avatar;
		string path = string.IsNullOrEmpty(avatar.PPFilePath)
			? $"Saves/pp/{avatar.UserID}.json"
			: avatar.PPFilePath;
		string directory = Path.GetDirectoryName(path);
		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}

		string json = avatar.SaveTOJSONHBVer;
		string temporaryPath = path + ".trader-" + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			File.WriteAllText(temporaryPath, json);
			File.Move(temporaryPath, path, true);
		}
		finally
		{
			if (File.Exists(temporaryPath))
			{
				File.Delete(temporaryPath);
			}
		}

		PlayerSaveMysqlMirror.Save(level);
	}

	private static void TryPersist(Level level, string operation)
	{
		try
		{
			Persist(level);
		}
		catch (Exception exception)
		{
			Logger.WriteError($"TraderService {operation} save failed: {exception.Message}");
		}
	}
}
