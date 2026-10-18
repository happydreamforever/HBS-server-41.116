using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files;
using UCS.Files.CSV_Logic;
using UCS.Helpers;

namespace UCS.Logic.Manager;

internal sealed class DeepseaReward
{
	internal int ResourceGlobalId;
	internal int Amount;
	internal int RewardDepth;
	internal bool Bonus;

	/// <summary>Element was randomized by the &gt;=85 roll; the client shows this as "Mystery".</summary>
	internal bool Mystery;
}

internal sealed class DeepseaMission
{
	internal int RequiredDepth;
	internal int DurationSeconds;
	internal int GoldCost;
	internal int MissionQuota;
	internal readonly List<DeepseaReward> Rewards = new List<DeepseaReward>(3);
}

internal sealed class DeepseaSite
{
	internal int TileIndex;
	internal int RegionIndex;
	internal int NodeIndex;
	internal int Seed;
	internal int SiteDepth;
	internal int ArtifactType;
	internal int SubmarineLevel;
	internal int SubmarineMaxDepth;
	internal readonly List<DeepseaMission> Missions = new List<DeepseaMission>(6);
}

// Mirrors LogicPlayerMap::createDeepseaMissions and createReward in the
// 30.125 client. The client derives the six choices from the map-node seed;
// the server must use the same sequence when validating and claiming one.
internal static class DeepseaMissionManager
{
	private const int DeepseaBuildingGlobalId = 1000048;
	private const int WeaponLabGlobalId = 1000066;

	private const int DiamondResourceId = 3000000;
	private const int GoldResourceId = 3000001;
	private const int WoodResourceId = 3000002;
	private const int StoneResourceId = 3000003;
	private const int IronResourceId = 3000004;

	private const int DiamondWeight = 20;
	private const int ResourceWeight = 40;
	private const int DiamondParameter1 = 40000;
	private const int DiamondParameter2 = 500;
	private const int ResourceParameter1 = 10;
	private const int ResourceParameter2 = 600;
	private const int PowerStoneParameter1 = 70;
	private const int PowerStoneParameter2 = 130;

	internal static bool TryCreateSite(ClientAvatar avatar, int tileIndex, out DeepseaSite site, out string error)
	{
		site = null;
		error = null;
		if (avatar == null)
		{
			error = "player avatar is unavailable";
			return false;
		}

		PlayerMapState map = avatar.EnsurePlayerMapState();
		if (!map.TryGetDeepseaSite(tileIndex, out Regions region, out int regionIndex, out int nodeIndex))
		{
			error = $"tile {tileIndex} is not an explored deep-sea site";
			return false;
		}
		if (map.IsDeepseaTileExhausted(tileIndex))
		{
			error = $"deep-sea tile {tileIndex} is exhausted";
			return false;
		}

		int siteDepth = GetArrayValue(region.DeepseaDepth, nodeIndex, 0);
		if (siteDepth < 20)
		{
			error = $"deep-sea tile {tileIndex} has invalid depth {siteDepth}";
			return false;
		}
		if (!TryGetSubmarine(avatar, out int submarineLevel, out int submarineMaxDepth))
		{
			error = "the player's submarine is missing";
			return false;
		}

		site = new DeepseaSite
		{
			TileIndex = tileIndex,
			RegionIndex = regionIndex,
			NodeIndex = nodeIndex,
			Seed = nodeIndex,
			SiteDepth = siteDepth,
			ArtifactType = NormalizeArtifactType(GetArrayValue(region.ArtifactType, nodeIndex, 1)),
			SubmarineLevel = submarineLevel,
			SubmarineMaxDepth = submarineMaxDepth
		};
		CreateMissions(avatar, site);
		return true;
	}

	internal static bool TryApplyRewards(ClientAvatar avatar, DeepseaMission mission, out string summary, out string error)
	{
		summary = string.Empty;
		error = null;
		if (avatar == null || mission == null)
		{
			error = "mission reward state is unavailable";
			return false;
		}

		try
		{
			foreach (DeepseaReward reward in mission.Rewards)
			{
				AddResource(avatar, reward.ResourceGlobalId, reward.Amount);
			}
			summary = FormatRewards(mission);
			return true;
		}
		catch (Exception ex)
		{
			error = "could not apply deep-sea rewards: " + ex.Message;
			return false;
		}
	}

	internal static string FormatRewards(DeepseaMission mission)
	{
		return mission == null
			? string.Empty
			: string.Join(", ", mission.Rewards.Select(reward => $"{reward.ResourceGlobalId}x{reward.Amount}"));
	}

	/// <summary>
	/// Regenerates the site for <paramref name="tileIndex"/> and logs the mission list, so the
	/// server-side values can be compared with what the client shows on screen (the client
	/// regenerates the same list locally from the seed sent in the map-node data).
	/// </summary>
	internal static void DumpSite(ClientAvatar avatar, int tileIndex)
	{
		if (!TryCreateSite(avatar, tileIndex, out DeepseaSite site, out string error))
		{
			Logger.WriteDebug($"[Deepsea][Site] tile={tileIndex} dump skipped: {error}.");
		}
	}

	internal static void Persist(Level player)
	{
		if (player?.Avatar == null)
		{
			return;
		}
		string path = string.IsNullOrEmpty(player.Avatar.PPFilePath)
			? $"Saves/pp/{player.Avatar.UserID}.json"
			: player.Avatar.PPFilePath;
		string directory = Path.GetDirectoryName(path);
		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}
		File.WriteAllText(path, player.Avatar.SaveTOJSONHBVer);
		PlayerSaveMysqlMirror.Save(player);
	}

	internal static int CountCompletedMissions(int mask)
	{
		int count = 0;
		for (int i = 0; i < 6; i++)
		{
			if ((mask & (1 << i)) != 0)
			{
				count++;
			}
		}
		return count;
	}

	internal static string FormatDuration(int seconds)
	{
		TimeSpan duration = TimeSpan.FromSeconds(Math.Max(0, seconds));
		return duration.Days > 0
			? $"{duration.Days}d {duration.Hours}h"
			: $"{duration.Hours}h";
	}

	private static void CreateMissions(ClientAvatar avatar, DeepseaSite site)
	{
		LogicRandom random = new LogicRandom(site.Seed);
		LogicRandom prototypeRandom = new LogicRandom(unchecked(site.Seed + 153));
		int missionCountBase = 2 + IntegerSqrt(site.SiteDepth) / 4;
		int missionCount = Math.Min(6, missionCountBase * (100 + random.Next(21)) / 100);
		int missionQuota = Math.Min(missionCount, ((40 + random.Next(31)) * missionCount / 100) + 1);
		bool canReceivePrototypeParts = site.SubmarineLevel >= 1 && HasBuilding(avatar, WeaponLabGlobalId);

		for (int i = 0; i < missionCount; i++)
		{
			DeepseaMission mission = new DeepseaMission
			{
				MissionQuota = missionQuota,
				RequiredDepth = 20 + random.Next(site.SiteDepth - 19)
			};

			int direction = 0;
			for (int attempt = 0; attempt <= 150 && IsTooCloseToExistingMission(site.Missions, mission.RequiredDepth); attempt++)
			{
				if (direction == 0)
				{
					direction = -1 + 2 * random.Next(2);
				}
				mission.RequiredDepth += direction;
				if (mission.RequiredDepth > site.SiteDepth)
				{
					mission.RequiredDepth = 20;
				}
				else if (mission.RequiredDepth < 20)
				{
					mission.RequiredDepth = site.SiteDepth;
				}
			}

			for (int rewardIndex = 0; rewardIndex < 3; rewardIndex++)
			{
				bool bonus = random.Next(100) < 31;
				int scale = random.Next(301) + (bonus ? 1200 : 1000);
				int rewardDepth = mission.RequiredDepth * scale / 1000;
				DeepseaReward reward = CreateReward(avatar, site.ArtifactType, rewardDepth, bonus, random);
				if (canReceivePrototypeParts && bonus)
				{
					int prototypeAmount = rewardDepth / GetGlobal("DEEPSEA_PROTO_PARAMETER", 75);
					int prototypeRoll = prototypeRandom.Next(100);
					if (prototypeAmount >= 1 && prototypeRoll < GetGlobal("DEEPSEA_PROTO_PERCENTAGE", 30))
					{
						reward.ResourceGlobalId = 3000018 + prototypeRandom.Next(4);
						reward.Amount = prototypeAmount;
					}
				}
				mission.Rewards.Add(reward);
			}

			mission.GoldCost = checked(mission.RequiredDepth * mission.RequiredDepth * GetGlobal("DEEPSEA_PRICE_PARAMETER_1", 50) +
				GetGlobal("DEEPSEA_PRICE_PARAMETER_2", 0));
			mission.DurationSeconds = CalculateDurationSeconds(mission.RequiredDepth);
			site.Missions.Add(mission);
		}

		site.Missions.Sort((left, right) => left.RequiredDepth.CompareTo(right.RequiredDepth));

		// The client regenerates this exact list locally from the seed it is
		// sent (nodeIndex), so this dump should match the on-screen missions
		// one-to-one: depth in meters, duration, gold cost, reward names.
		// Bonus rewards (the 1200 scale roll) are what the mission screen
		// shows as "?" mystery crates, so they are labeled accordingly.
		Logger.WriteDebug(
			$"[Deepsea][Site] tile={site.TileIndex} seed={site.Seed} siteDepth={site.SiteDepth} " +
			$"missions={site.Missions.Count} quota={missionQuota} protoEligible={canReceivePrototypeParts}");
		for (int i = 0; i < site.Missions.Count; i++)
		{
			DeepseaMission mission = site.Missions[i];
			string rewards = string.Join(", ", mission.Rewards.Select(DescribeReward));
			Logger.WriteDebug(
				$"[Deepsea][Site]   #{i} depth={mission.RequiredDepth * 10}m duration={FormatDuration(mission.DurationSeconds)} " +
				$"gold={mission.GoldCost} rewards=[{rewards}]");
		}
	}

	private static string DescribeReward(DeepseaReward reward)
	{
		string description = $"{GetRewardName(reward.ResourceGlobalId)} {reward.Amount}";
		if (reward.Bonus)
		{
			// The "?" crate on the mission screen; the content is the bonus roll.
			return $"Mystery ({description})";
		}
		if (reward.Mystery)
		{
			// Element randomized by the >=85 roll; the screen shows the drawn element.
			return $"{description} (randomized element)";
		}
		return description;
	}

	private static string GetRewardName(int resourceGlobalId)
	{
		switch (resourceGlobalId)
		{
			case DiamondResourceId: return "Diamonds";
			case GoldResourceId: return "Gold";
			case WoodResourceId: return "Wood";
			case StoneResourceId: return "Stone";
			case IronResourceId: return "Iron";
		}
		if (resourceGlobalId >= 3000005 && resourceGlobalId <= 3000016)
		{
			string[] elements = { "Life", "Ice", "Fire", "Dark" };
			string[] tiers = { "Fragment", "Shard", "Crystal" };
			return $"{elements[(resourceGlobalId - 3000005) / 3]} {tiers[(resourceGlobalId - 3000005) % 3]}";
		}
		if (resourceGlobalId >= 3000018 && resourceGlobalId <= 3000021)
		{
			return $"Proto Part {resourceGlobalId - 3000017}";
		}
		return $"id {resourceGlobalId}";
	}

	private static DeepseaReward CreateReward(ClientAvatar avatar, int artifactType, int rewardDepth, bool bonus,
		LogicRandom random)
	{
		DeepseaReward reward = new DeepseaReward
		{
			RewardDepth = rewardDepth,
			Bonus = bonus
		};
		int categoryRoll = random.Next(DiamondWeight + ResourceWeight + 40);
		if (categoryRoll < DiamondWeight)
		{
			reward.ResourceGlobalId = DiamondResourceId;
			reward.Amount = Math.Max(1,
				IntegerSqrt(checked(rewardDepth * DiamondParameter1)) / 100 - DiamondParameter2 / 100);
			return reward;
		}
		if (categoryRoll < DiamondWeight + ResourceWeight)
		{
			int resourceNumber;
			if (avatar.Cap_Resource3 <= 0)
			{
				resourceNumber = 2;
			}
			else
			{
				resourceNumber = random.Next(avatar.Cap_Resource4 > 0 ? 3 : 2) + 2;
			}
			reward.ResourceGlobalId = 3000000 + resourceNumber;
			int closestNpcLoot = 0;
			reward.Amount = ReduceAccuracy(checked(rewardDepth * (closestNpcLoot + ResourceParameter2) / ResourceParameter1));
			return reward;
		}

		int element = artifactType;
		bool mystery = random.Next(100) >= 85;
		if (mystery)
		{
			element = ((element + random.Next(3)) % 4) + 1;
		}
		int tier;
		if (rewardDepth < PowerStoneParameter1)
		{
			tier = 0;
			reward.Amount = Math.Max(1,
				(6 * rewardDepth - 2 * PowerStoneParameter1 + PowerStoneParameter1) /
				(PowerStoneParameter1 - 20));
		}
		else if (rewardDepth < PowerStoneParameter2)
		{
			tier = 1;
			reward.Amount = Math.Max(1,
				(6 * rewardDepth - 7 * PowerStoneParameter1 + PowerStoneParameter2) /
				(PowerStoneParameter2 - PowerStoneParameter1));
		}
		else
		{
			tier = 2;
			reward.Amount = Math.Max(1,
				(200 + 2 * rewardDepth - 3 * PowerStoneParameter2) /
				(200 - PowerStoneParameter2));
		}
		reward.ResourceGlobalId = 3000005 + (element - 1) * 3 + tier;
		reward.Mystery = mystery;
		return reward;
	}

	private static int CalculateDurationSeconds(int requiredDepth)
	{
		// Test hook (deepseaDurationSeconds in Config/server.properties): 0 = the
		// real depth->hours formula; >0 replaces every mission's duration with
		// this many seconds. The client's mission picker still shows the formula
		// duration (it regenerates the list locally from the node seed) - the
		// ACTUAL dive runs for this long, because the post-start countdown comes
		// from the server's encoded end time, not from the picker.
		int overrideSeconds = GetSettingInt("deepseaDurationSeconds", 0);
		if (overrideSeconds > 0)
		{
			return overrideSeconds;
		}
		int parameter1 = GetGlobal("DEEPSEA_TIME_PARAMETER_1", 360000);
		int parameter2 = GetGlobal("DEEPSEA_TIME_PARAMETER_2", 2080);
		int hours = IntegerSqrt(checked(requiredDepth * parameter1)) / 100 - parameter2 / 100;
		return Math.Max(0, checked(hours * 3600));
	}

	private static bool TryGetSubmarine(ClientAvatar avatar, out int level, out int maxDepth)
	{
		level = 0;
		maxDepth = 0;
		if (avatar.homeBaseManager?.jsonObject?["buildings"] is not JArray buildings)
		{
			return false;
		}
		Buildings definition = CSVManager.Tables.GetWithGlobalID(DeepseaBuildingGlobalId) as Buildings;
		if (definition?.DeepseaDepth == null || definition.DeepseaDepth.Length == 0)
		{
			return false;
		}
		foreach (JToken building in buildings)
		{
			if (building.Value<int?>("data") != DeepseaBuildingGlobalId)
			{
				continue;
			}
			int storedLevel = Math.Max(0, building.Value<int?>("lvl") ?? 0);
			int depthIndex = Math.Min(storedLevel, definition.DeepseaDepth.Length - 1);
			level = storedLevel + 1;
			maxDepth = definition.DeepseaDepth[depthIndex];
			return true;
		}
		return false;
	}

	private static void AddResource(ClientAvatar avatar, int globalId, int amount)
	{
		if (amount <= 0)
		{
			return;
		}
		switch (globalId)
		{
			case DiamondResourceId: avatar.Resource_Diamonds = SaturatingAdd(avatar.Resource_Diamonds, amount); break;
			case GoldResourceId: avatar.Resource_Resource1 = CappedAdd(avatar.Resource_Resource1, amount, avatar.Cap_Resource1); break;
			case WoodResourceId: avatar.Resource_Resource2 = CappedAdd(avatar.Resource_Resource2, amount, avatar.Cap_Resource2); break;
			case StoneResourceId: avatar.Resource_Resource3 = CappedAdd(avatar.Resource_Resource3, amount, avatar.Cap_Resource3); break;
			case IronResourceId: avatar.Resource_Resource4 = CappedAdd(avatar.Resource_Resource4, amount, avatar.Cap_Resource4); break;
			case 3000005: avatar.Resource_CommonPiece = SaturatingAdd(avatar.Resource_CommonPiece, amount); break;
			case 3000006: avatar.Resource_RarePiece = SaturatingAdd(avatar.Resource_RarePiece, amount); break;
			case 3000007: avatar.Resource_EpicPiece = SaturatingAdd(avatar.Resource_EpicPiece, amount); break;
			case 3000008: avatar.Resource_CommonPieceIce = SaturatingAdd(avatar.Resource_CommonPieceIce, amount); break;
			case 3000009: avatar.Resource_RarePieceIce = SaturatingAdd(avatar.Resource_RarePieceIce, amount); break;
			case 3000010: avatar.Resource_EpicPieceIce = SaturatingAdd(avatar.Resource_EpicPieceIce, amount); break;
			case 3000011: avatar.Resource_CommonPieceFire = SaturatingAdd(avatar.Resource_CommonPieceFire, amount); break;
			case 3000012: avatar.Resource_RarePieceFire = SaturatingAdd(avatar.Resource_RarePieceFire, amount); break;
			case 3000013: avatar.Resource_EpicPieceFire = SaturatingAdd(avatar.Resource_EpicPieceFire, amount); break;
			case 3000014: avatar.Resource_CommonPieceDark = SaturatingAdd(avatar.Resource_CommonPieceDark, amount); break;
			case 3000015: avatar.Resource_RarePieceDark = SaturatingAdd(avatar.Resource_RarePieceDark, amount); break;
			case 3000016: avatar.Resource_EpicPieceDark = SaturatingAdd(avatar.Resource_EpicPieceDark, amount); break;
			case 3000018: avatar.Resource_ProtoPart1 = SaturatingAdd(avatar.Resource_ProtoPart1, amount); break;
			case 3000019: avatar.Resource_ProtoPart2 = SaturatingAdd(avatar.Resource_ProtoPart2, amount); break;
			case 3000020: avatar.Resource_ProtoPart3 = SaturatingAdd(avatar.Resource_ProtoPart3, amount); break;
			case 3000021: avatar.Resource_ProtoPart4 = SaturatingAdd(avatar.Resource_ProtoPart4, amount); break;
			default: throw new InvalidOperationException($"unsupported deep-sea reward resource {globalId}");
		}
	}

	private static int ReduceAccuracy(int amount)
	{
		int unit = amount <= 9999 ? 100 : amount <= 99999 ? 1000 : amount <= 999999 ? 10000 : 100000;
		return amount - amount % unit;
	}

	private static int CappedAdd(int current, int amount, int cap)
	{
		int result = SaturatingAdd(current, amount);
		return cap > 0 ? Math.Min(result, cap) : result;
	}

	private static int SaturatingAdd(int current, int amount)
	{
		long result = (long)current + amount;
		return result > int.MaxValue ? int.MaxValue : (int)result;
	}

	private static bool IsTooCloseToExistingMission(IEnumerable<DeepseaMission> missions, int depth)
	{
		return missions.Any(mission => Math.Abs(mission.RequiredDepth - depth) <= 8);
	}

	private static bool HasBuilding(ClientAvatar avatar, int globalId)
	{
		if (avatar.homeBaseManager?.jsonObject?["buildings"] is not JArray buildings)
		{
			return false;
		}
		return buildings.Any(building => building.Value<int?>("data") == globalId);
	}

	private static int GetArrayValue(int[] values, int index, int fallback)
	{
		return values != null && index >= 0 && index < values.Length ? values[index] : fallback;
	}

	private static int NormalizeArtifactType(int artifactType)
	{
		return artifactType >= 1 && artifactType <= 4 ? artifactType : 1;
	}

	private static int GetSettingInt(string key, int fallback)
	{
		Dictionary<string, string> settings = ConfigurationManager.AppSettings;
		if (settings != null && settings.TryGetValue(key, out string value) && int.TryParse(value, out int parsed))
		{
			return parsed;
		}
		return fallback;
	}

	private static int GetGlobal(string name, int fallback)
	{
		Globals value = CSVManager.Tables.GetGlobalsWithName(name);
		return value?.NumberValue ?? fallback;
	}

	private static int IntegerSqrt(int value)
	{
		return (int)Math.Floor(Math.Sqrt(Math.Max(0, value)));
	}

	private sealed class LogicRandom
	{
		private int state;

		internal LogicRandom(int seed)
		{
			state = seed == 0 ? -1 : seed;
		}

		internal int Next(int maximum)
		{
			if (maximum < 1)
			{
				return 0;
			}
			unchecked
			{
				state ^= state << 13;
				state ^= state >> 17;
				state ^= state << 5;
				int positive = state == int.MinValue ? int.MaxValue : Math.Abs(state);
				return positive % maximum;
			}
		}
	}
}
