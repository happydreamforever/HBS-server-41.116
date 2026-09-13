using System;
using Newtonsoft.Json.Linq;

namespace UCS.Logic.Trader;

/// <summary>
/// Durable server-side state for one player's Trader visit.
/// The commodity values mirrored to the 30.125 client are derived from this object.
/// </summary>
internal sealed class TraderPlayerState
{
	internal int VisitStartUnixSeconds = -1;
	internal int VisitEndUnixSeconds = -1;
	internal int OfferSetIndex = -1;
	internal int OfferHqLevel;
	internal int OfferTimeUpdated;
	internal int FreeRewardCount;
	internal int[] OfferPurchasesMade = new int[3];
	internal int GeneralRewardIndex;
	internal int[] CategoryRewardIndices = new int[20];
	internal int PendingRewardSeed;
	internal int PendingRewardTicketCost;

	internal TraderPlayerState Clone()
	{
		return new TraderPlayerState
		{
			VisitStartUnixSeconds = VisitStartUnixSeconds,
			VisitEndUnixSeconds = VisitEndUnixSeconds,
			OfferSetIndex = OfferSetIndex,
			OfferHqLevel = OfferHqLevel,
			OfferTimeUpdated = OfferTimeUpdated,
			FreeRewardCount = FreeRewardCount,
			OfferPurchasesMade = (int[])OfferPurchasesMade.Clone(),
			GeneralRewardIndex = GeneralRewardIndex,
			CategoryRewardIndices = (int[])CategoryRewardIndices.Clone(),
			PendingRewardSeed = PendingRewardSeed,
			PendingRewardTicketCost = PendingRewardTicketCost
		};
	}

	internal JObject Save()
	{
		Normalize();
		return new JObject
		{
			["VisitStartUnixSeconds"] = VisitStartUnixSeconds,
			["VisitEndUnixSeconds"] = VisitEndUnixSeconds,
			["OfferSetIndex"] = OfferSetIndex,
			["OfferHqLevel"] = OfferHqLevel,
			["OfferTimeUpdated"] = OfferTimeUpdated,
			["FreeRewardCount"] = FreeRewardCount,
			["OfferPurchasesMade"] = new JArray(OfferPurchasesMade),
			["GeneralRewardIndex"] = GeneralRewardIndex,
			["CategoryRewardIndices"] = new JArray(CategoryRewardIndices),
			["PendingRewardSeed"] = PendingRewardSeed,
			["PendingRewardTicketCost"] = PendingRewardTicketCost
		};
	}

	internal static TraderPlayerState Load(JToken token)
	{
		TraderPlayerState state = new TraderPlayerState();
		if (token is not JObject json)
		{
			return state;
		}

		state.VisitStartUnixSeconds = ReadInt(json, "VisitStartUnixSeconds", -1);
		state.VisitEndUnixSeconds = ReadInt(json, "VisitEndUnixSeconds", -1);
		state.OfferSetIndex = ReadInt(json, "OfferSetIndex", -1);
		state.OfferHqLevel = ReadInt(json, "OfferHqLevel", 0);
		state.OfferTimeUpdated = ReadInt(json, "OfferTimeUpdated", 0);
		state.FreeRewardCount = ReadInt(json, "FreeRewardCount", 0);
		state.GeneralRewardIndex = ReadInt(json, "GeneralRewardIndex", 0);
		state.PendingRewardSeed = ReadInt(json, "PendingRewardSeed", 0);
		state.PendingRewardTicketCost = ReadInt(json, "PendingRewardTicketCost", 0);
		state.OfferPurchasesMade = ReadArray(json["OfferPurchasesMade"], 3);
		state.CategoryRewardIndices = ReadArray(json["CategoryRewardIndices"], 20);
		state.Normalize();
		return state;
	}

	internal void Normalize()
	{
		OfferPurchasesMade = ResizeAndClamp(OfferPurchasesMade, 3);
		CategoryRewardIndices = ResizeAndClamp(CategoryRewardIndices, 20);
		OfferHqLevel = Math.Max(0, OfferHqLevel);
		OfferTimeUpdated = Math.Max(0, OfferTimeUpdated);
		FreeRewardCount = Math.Max(0, FreeRewardCount);
		GeneralRewardIndex = Math.Max(0, GeneralRewardIndex);
		PendingRewardSeed = Math.Max(0, PendingRewardSeed);
		PendingRewardTicketCost = Math.Max(0, PendingRewardTicketCost);
	}

	private static int ReadInt(JObject json, string name, int defaultValue)
	{
		JToken value = json[name];
		return value != null && value.Type == JTokenType.Integer
			? value.Value<int>()
			: defaultValue;
	}

	private static int[] ReadArray(JToken token, int length)
	{
		int[] result = new int[length];
		if (token is not JArray values)
		{
			return result;
		}

		for (int i = 0; i < length && i < values.Count; i++)
		{
			if (values[i].Type == JTokenType.Integer)
			{
				result[i] = Math.Max(0, values[i].Value<int>());
			}
		}
		return result;
	}

	private static int[] ResizeAndClamp(int[] source, int length)
	{
		int[] result = new int[length];
		if (source != null)
		{
			for (int i = 0; i < length && i < source.Length; i++)
			{
				result[i] = Math.Max(0, source[i]);
			}
		}
		return result;
	}
}
