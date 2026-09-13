using System;
using System.Collections.Generic;
using UCS.Logic;

namespace UCS.Logic.Trader;

internal readonly record struct TraderRewardPair(int ResourceGlobalId, int Amount);

/// <summary>
/// Private-server crate policy. The official 30.125 client contains no crate loot
/// table, so these weights are intentionally server-owned. The result is deterministic
/// for player, pending timestamp, and reward index, which makes retry diagnostics easy.
/// </summary>
internal static class TraderCrateRewardGenerator
{
	private sealed record Rule(
		int ResourceGlobalId,
		int Weight,
		int MinimumHqLevel,
		int BaseAmount,
		int AmountPerHqLevel,
		int JitterPercent);

	private static readonly Rule[] Rules =
	{
		new Rule(3000000, 12, 1, 3, 1, 15),
		new Rule(3000001, 28, 1, 10000, 10000, 15),
		new Rule(3000002, 28, 1, 10000, 10000, 15),
		new Rule(3000003, 18, 6, 5000, 7500, 15),
		new Rule(3000004, 16, 9, 3000, 5000, 15),
		new Rule(3000005, 4, 5, 1, 0, 0),
		new Rule(3000008, 4, 5, 1, 0, 0),
		new Rule(3000011, 4, 5, 1, 0, 0),
		new Rule(3000014, 4, 5, 1, 0, 0),
		new Rule(3000006, 3, 9, 1, 0, 0),
		new Rule(3000009, 3, 9, 1, 0, 0),
		new Rule(3000012, 3, 9, 1, 0, 0),
		new Rule(3000015, 3, 9, 1, 0, 0),
		new Rule(3000007, 2, 13, 1, 0, 0),
		new Rule(3000010, 2, 13, 1, 0, 0),
		new Rule(3000013, 2, 13, 1, 0, 0),
		new Rule(3000016, 2, 13, 1, 0, 0),
		new Rule(3000017, 4, 6, 1, 0, 0),
		new Rule(3000018, 2, 15, 1, 0, 0),
		new Rule(3000019, 2, 15, 1, 0, 0),
		new Rule(3000020, 2, 15, 1, 0, 0),
		new Rule(3000021, 2, 15, 1, 0, 0),
		new Rule(3000022, 3, 22, 1, 0, 0),
		new Rule(3000023, 8, 1, 1, 0, 0)
	};

	internal static IReadOnlyList<TraderRewardPair> Create(
		ClientAvatar avatar,
		TraderPlayerState state,
		int pendingUnixSeconds)
	{
		int hqLevel = TraderResourceWallet.GetZeroBasedHqLevel(avatar) + 1;
		List<Rule> candidates = new List<Rule>();
		foreach (Rule rule in Rules)
		{
			if (rule.MinimumHqLevel <= hqLevel &&
				TraderResourceWallet.IsUnlocked(avatar, rule.ResourceGlobalId))
			{
				candidates.Add(rule);
			}
		}

		if (candidates.Count < 3)
		{
			throw new InvalidOperationException("Trader crate has fewer than three unlocked reward rules.");
		}

		TraderPolicyRandom random = new TraderPolicyRandom(MixSeed(
			pendingUnixSeconds,
			avatar.UserID,
			state.GeneralRewardIndex));
		List<TraderRewardPair> rewards = new List<TraderRewardPair>(3);

		for (int card = 0; card < 3; card++)
		{
			int totalWeight = 0;
			foreach (Rule candidate in candidates)
			{
				totalWeight += candidate.Weight;
			}

			int value = random.Rand(totalWeight);
			int selectedIndex = 0;
			for (; selectedIndex < candidates.Count - 1; selectedIndex++)
			{
				if (value < candidates[selectedIndex].Weight)
				{
					break;
				}
				value -= candidates[selectedIndex].Weight;
			}

			Rule selected = candidates[selectedIndex];
			candidates.RemoveAt(selectedIndex);
			rewards.Add(new TraderRewardPair(
				selected.ResourceGlobalId,
				CalculateAmount(selected, hqLevel, random)));
		}

		return rewards;
	}

	private static int CalculateAmount(Rule rule, int hqLevel, TraderPolicyRandom random)
	{
		long nominal = rule.BaseAmount + (long)rule.AmountPerHqLevel * hqLevel;
		if (rule.JitterPercent > 0)
		{
			int span = rule.JitterPercent * 2 + 1;
			int percent = 100 - rule.JitterPercent + random.Rand(span);
			nominal = nominal * percent / 100;
		}
		return (int)Math.Clamp(nominal, 1, int.MaxValue);
	}

	private static int MixSeed(int pendingUnixSeconds, long playerId, int rewardIndex)
	{
		unchecked
		{
			uint value = (uint)pendingUnixSeconds;
			value ^= (uint)playerId;
			value ^= (uint)(playerId >> 32);
			value ^= (uint)rewardIndex * 0x9E3779B9u;
			value ^= value >> 16;
			value *= 0x7FEB352Du;
			value ^= value >> 15;
			value *= 0x846CA68Bu;
			value ^= value >> 16;
			return (int)value;
		}
	}

	private sealed class TraderPolicyRandom
	{
		private int _state;

		internal TraderPolicyRandom(int seed)
		{
			_state = seed;
		}

		internal int Rand(int maximum)
		{
			if (maximum < 1)
			{
				return 0;
			}
			unchecked
			{
				if (_state == 0)
				{
					_state = -1;
				}
				_state ^= _state << 13;
				_state ^= _state >> 17;
				_state ^= _state << 5;
				return _state >= 0 ? _state % maximum : -_state % maximum;
			}
		}
	}
}
