using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace UCS.Logic.Manager;

// One Trader visit. The client keeps the visit in LogicTraderManager (start, end,
// offer set) and the visit counters as avatar commodities; neither survives a
// server restart on its own, so the server owns the record and re-sends it as
// command 18 after every login.
//
// Everything the client is told about a visit is derived from this object:
//   * command 18 carries Start, End and the set's global id,
//   * commodities 17000024..17000031 carry the pending crate, the free roll
//     count, the visit start, the per-slot purchase counters and the HQ snapshot.
// Resolving a box therefore has to use HqLevel (the snapshot taken when the visit
// rolled) and not the player's current HQ, or the client and the server would pick
// different rows after an HQ upgrade mid-visit.
internal sealed class TraderVisit
{
	internal long Start;
	internal long End;
	internal int OfferSet = -1;
	internal int HqLevel;
	internal int[] Purchases = new int[TraderOfferCatalog.SlotCount];
	internal int FreeRolls;
	internal int Rolls;

	// An opening whose reward has been chosen but not yet delivered. PendingTime is
	// the synchronized timestamp the client will report as traderPendingRewardSeed.
	internal long PendingTime;
	internal int PendingCost;
	internal List<int> PendingGlobalIds = new List<int>();
	internal List<int> PendingAmounts = new List<int>();

	internal bool IsActive(long now)
	{
		return OfferSet >= 0 && End > Start && now >= Start && now < End;
	}

	internal bool HasPendingReward
	{
		get { return PendingTime > 0 && PendingGlobalIds.Count > 0; }
	}

	internal int PurchaseCount(int slot)
	{
		if (slot < 0 || slot >= Purchases.Length)
		{
			return 0;
		}
		return Purchases[slot];
	}

	internal void AddPurchase(int slot)
	{
		if (slot < 0 || slot >= Purchases.Length)
		{
			return;
		}
		Purchases[slot]++;
	}

	internal void ClearPending()
	{
		PendingTime = 0;
		PendingCost = 0;
		PendingGlobalIds = new List<int>();
		PendingAmounts = new List<int>();
	}

	internal JObject Save()
	{
		JArray purchases = new JArray();
		for (int i = 0; i < Purchases.Length; i++)
		{
			purchases.Add(Purchases[i]);
		}

		JArray ids = new JArray();
		JArray amounts = new JArray();
		for (int i = 0; i < PendingGlobalIds.Count && i < PendingAmounts.Count; i++)
		{
			ids.Add(PendingGlobalIds[i]);
			amounts.Add(PendingAmounts[i]);
		}

		return new JObject
		{
			{ "start", Start },
			{ "end", End },
			{ "offer_set", OfferSet },
			{ "hq_level", HqLevel },
			{ "purchases", purchases },
			{ "free_rolls", FreeRolls },
			{ "rolls", Rolls },
			{ "pending_time", PendingTime },
			{ "pending_cost", PendingCost },
			{ "pending_ids", ids },
			{ "pending_amounts", amounts }
		};
	}

	// Never throws: a save written by an older build, or a half-written file, must
	// not stop a login. A visit that cannot be read is simply rolled again.
	internal static TraderVisit Load(JToken token)
	{
		if (!(token is JObject jObject))
		{
			return null;
		}

		try
		{
			TraderVisit visit = new TraderVisit
			{
				Start = jObject.Value<long?>("start") ?? 0L,
				End = jObject.Value<long?>("end") ?? 0L,
				OfferSet = jObject.Value<int?>("offer_set") ?? -1,
				HqLevel = jObject.Value<int?>("hq_level") ?? 0,
				FreeRolls = jObject.Value<int?>("free_rolls") ?? 0,
				Rolls = jObject.Value<int?>("rolls") ?? 0,
				PendingTime = jObject.Value<long?>("pending_time") ?? 0L,
				PendingCost = jObject.Value<int?>("pending_cost") ?? 0
			};

			JArray purchases = jObject["purchases"] as JArray;
			if (purchases != null)
			{
				for (int i = 0; i < purchases.Count && i < visit.Purchases.Length; i++)
				{
					visit.Purchases[i] = purchases[i].Value<int>();
				}
			}

			JArray ids = jObject["pending_ids"] as JArray;
			JArray amounts = jObject["pending_amounts"] as JArray;
			if (ids != null && amounts != null)
			{
				for (int i = 0; i < ids.Count && i < amounts.Count; i++)
				{
					visit.PendingGlobalIds.Add(ids[i].Value<int>());
					visit.PendingAmounts.Add(amounts[i].Value<int>());
				}
			}

			if (visit.OfferSet < 0 || visit.OfferSet >= TraderOfferCatalog.OfferSetCount)
			{
				return null;
			}

			return visit;
		}
		catch (Exception)
		{
			return null;
		}
	}
}
