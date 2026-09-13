using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Logic;

namespace UCS.Logic.Trader;

internal readonly record struct TraderResourceDelta(int GlobalId, int Amount);

/// <summary>
/// Maps the client's resource global IDs to this HBS ClientAvatar. Positive Trader
/// rewards deliberately bypass building storage caps, matching the native client.
/// </summary>
internal static class TraderResourceWallet
{
	private static readonly Dictionary<string, int> IdByName = new Dictionary<string, int>(StringComparer.Ordinal)
	{
		["Diamonds"] = 3000000,
		["Resource1"] = 3000001,
		["Resource2"] = 3000002,
		["Resource3"] = 3000003,
		["Resource4"] = 3000004,
		["CommonPiece"] = 3000005,
		["RarePiece"] = 3000006,
		["EpicPiece"] = 3000007,
		["CommonPieceIce"] = 3000008,
		["RarePieceIce"] = 3000009,
		["EpicPieceIce"] = 3000010,
		["CommonPieceFire"] = 3000011,
		["RarePieceFire"] = 3000012,
		["EpicPieceFire"] = 3000013,
		["CommonPieceDark"] = 3000014,
		["RarePieceDark"] = 3000015,
		["EpicPieceDark"] = 3000016,
		["PowerStone"] = 3000017,
		["ProtoPart1"] = 3000018,
		["ProtoPart2"] = 3000019,
		["ProtoPart3"] = 3000020,
		["ProtoPart4"] = 3000021,
		["Scrap"] = 3000022,
		["Ticket"] = 3000023
	};

	internal static int ResolveGlobalId(string resourceName)
	{
		return resourceName != null && IdByName.TryGetValue(resourceName, out int id) ? id : -1;
	}

	internal static bool IsUnlocked(ClientAvatar avatar, int globalId)
	{
		return globalId switch
		{
			3000003 => avatar.Cap_Resource3 > 0,
			3000004 => avatar.Cap_Resource4 > 0,
			>= 3000005 and <= 3000017 =>
				HasBuilding(avatar, 1000011, 1) || HasBuilding(avatar, 1000010, 4),
			>= 3000018 and <= 3000021 => HasBuilding(avatar, 1000066, 1),
			>= 3000000 and <= 3000023 => true,
			_ => false
		};
	}

	internal static int GetZeroBasedHqLevel(ClientAvatar avatar)
	{
		JArray buildings = avatar.homeBaseManager?.jsonObject?["buildings"] as JArray;
		if (buildings != null)
		{
			foreach (JToken token in buildings)
			{
				if (token.Value<int?>("data") == 1000000 && !token.Value<bool?>("hb_del").GetValueOrDefault())
				{
					return Math.Max(0, token.Value<int?>("lvl").GetValueOrDefault());
				}
			}
		}
		return Math.Max(0, avatar.HQLevel);
	}

	internal static bool TryApply(
		ClientAvatar avatar,
		IEnumerable<TraderResourceDelta> deltas,
		out string failureReason)
	{
		Dictionary<int, long> combined = new Dictionary<int, long>();
		foreach (TraderResourceDelta delta in deltas)
		{
			if (!TryGet(avatar, delta.GlobalId, out _))
			{
				failureReason = $"unknown resource global ID {delta.GlobalId}";
				return false;
			}
			combined.TryGetValue(delta.GlobalId, out long currentDelta);
			combined[delta.GlobalId] = currentDelta + delta.Amount;
		}

		foreach (KeyValuePair<int, long> item in combined)
		{
			TryGet(avatar, item.Key, out int current);
			long next = current + item.Value;
			if (next < 0)
			{
				failureReason = $"not enough resource {item.Key}";
				return false;
			}
			if (next > int.MaxValue)
			{
				failureReason = $"resource {item.Key} would overflow";
				return false;
			}
		}

		foreach (KeyValuePair<int, long> item in combined)
		{
			TryGet(avatar, item.Key, out int current);
			Set(avatar, item.Key, (int)(current + item.Value));
		}

		failureReason = null;
		return true;
	}

	internal static Dictionary<int, int> Capture(ClientAvatar avatar, IEnumerable<int> globalIds)
	{
		Dictionary<int, int> values = new Dictionary<int, int>();
		foreach (int globalId in globalIds)
		{
			if (!values.ContainsKey(globalId) && TryGet(avatar, globalId, out int value))
			{
				values.Add(globalId, value);
			}
		}
		return values;
	}

	internal static void Restore(ClientAvatar avatar, IReadOnlyDictionary<int, int> values)
	{
		foreach (KeyValuePair<int, int> item in values)
		{
			Set(avatar, item.Key, item.Value);
		}
	}

	internal static bool TryGet(ClientAvatar avatar, int globalId, out int value)
	{
		value = globalId switch
		{
			3000000 => avatar.Resource_Diamonds,
			3000001 => avatar.Resource_Resource1,
			3000002 => avatar.Resource_Resource2,
			3000003 => avatar.Resource_Resource3,
			3000004 => avatar.Resource_Resource4,
			3000005 => avatar.Resource_CommonPiece,
			3000006 => avatar.Resource_RarePiece,
			3000007 => avatar.Resource_EpicPiece,
			3000008 => avatar.Resource_CommonPieceIce,
			3000009 => avatar.Resource_RarePieceIce,
			3000010 => avatar.Resource_EpicPieceIce,
			3000011 => avatar.Resource_CommonPieceFire,
			3000012 => avatar.Resource_RarePieceFire,
			3000013 => avatar.Resource_EpicPieceFire,
			3000014 => avatar.Resource_CommonPieceDark,
			3000015 => avatar.Resource_RarePieceDark,
			3000016 => avatar.Resource_EpicPieceDark,
			3000017 => avatar.Resource_PowerStone,
			3000018 => avatar.Resource_ProtoPart1,
			3000019 => avatar.Resource_ProtoPart2,
			3000020 => avatar.Resource_ProtoPart3,
			3000021 => avatar.Resource_ProtoPart4,
			3000022 => avatar.Resource_Scrap,
			3000023 => avatar.Resource_Ticket,
			_ => 0
		};
		return globalId >= 3000000 && globalId <= 3000023;
	}

	private static void Set(ClientAvatar avatar, int globalId, int value)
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
			default: throw new ArgumentOutOfRangeException(nameof(globalId));
		}
	}

	private static bool HasBuilding(ClientAvatar avatar, int buildingGlobalId, int minimumOneBasedLevel)
	{
		JArray buildings = avatar.homeBaseManager?.jsonObject?["buildings"] as JArray;
		if (buildings == null)
		{
			return false;
		}

		foreach (JToken token in buildings)
		{
			if (token.Value<int?>("data") == buildingGlobalId &&
				!token.Value<bool?>("hb_del").GetValueOrDefault() &&
				token.Value<int?>("lvl").GetValueOrDefault() + 1 >= minimumOneBasedLevel)
			{
				return true;
			}
		}
		return false;
	}
}
