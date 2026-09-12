using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UCS.Files;

namespace UCS.Logic.Manager;

/// <summary>
/// Pure, deterministic reward-card calculations used by the 30.125 client for
/// resource ships with rewardtype 1 (daily/VP) and 2 (task-force/co-op).
///
/// This class calculates what the client displays. The command handler must still
/// validate the selected card and atomically persist the grant and ship removal.
/// </summary>
internal static class ClientResourceShipRewardCalculator
{
	internal const int Diamonds = 3000000;
	internal const int Gold = 3000001;
	internal const int Wood = 3000002;
	internal const int Stone = 3000003;
	internal const int Iron = 3000004;

	private const int CommonPiece = 3000005;
	private const int RarePiece = 3000006;

	internal static IReadOnlyList<ClientDailyRankReward> LoadDailyRanks(string path)
	{
		CsvTable table = new(path);
		List<ClientDailyRankReward> rows = new(table.Rows.Count);

		for (int index = 0; index < table.Rows.Count; index++)
		{
			CsvRow row = table.Rows[index];
			rows.Add(new ClientDailyRankReward(
				index,
				ReadInt(table, row, "VP"),
				ReadInt(table, row, "Diamond"),
				ReadInt(table, row, "Gold"),
				ReadInt(table, row, "Wood"),
				ReadInt(table, row, "Stone"),
				ReadInt(table, row, "Iron"),
				ReadInt(table, row, "CommonPiece"),
				ReadInt(table, row, "RarePiece"),
				ReadInt(table, row, "Intel"),
				ReadInt(table, row, "Ticket")));
		}

		if (rows.Count == 0)
		{
			throw new InvalidDataException("ranks.csv contains no data rows.");
		}

		return rows;
	}

	internal static ClientDailyRewardResult CreateDailyReward(
		IReadOnlyList<ClientDailyRankReward> ranks,
		int victoryPoints,
		int shipCap,
		ClientRewardUnlocks unlocks,
		int dailyMultiplierPercent = 100)
	{
		if (ranks == null || ranks.Count == 0)
		{
			throw new ArgumentException("At least one rank row is required.", nameof(ranks));
		}

		ClientDailyRankReward rank = FindRank(ranks, victoryPoints);
		int seed = unchecked(rank.RankIndex * 31 + shipCap);
		ClientLogicRandom random = new(seed);
		int artifactElement = random.Rand(4) + 1;

		List<ClientRewardCard> bag = new(5);
		AddPositive(bag, Diamonds, rank.Diamond);
		AddPositive(bag, Gold, rank.Gold);
		AddPositive(bag, Wood, rank.Wood);
		if (unlocks.StoneCapacity > 0)
		{
			AddPositive(bag, Stone, rank.Stone);
		}
		if (unlocks.IronCapacity > 0)
		{
			AddPositive(bag, Iron, rank.Iron);
		}

		// Artifact entries never enter the random bag. If a data row contains
		// more than one positive artifact tier, the last entry (Rare) wins.
		ClientRewardCard? artifact = null;
		if (unlocks.ArtifactPiecesUnlocked)
		{
			if (rank.CommonPiece > 0)
			{
				artifact = new ClientRewardCard(
					GetArtifactResourceId(CommonPiece, artifactElement),
					rank.CommonPiece);
			}
			if (rank.RarePiece > 0)
			{
				artifact = new ClientRewardCard(
					GetArtifactResourceId(RarePiece, artifactElement),
					rank.RarePiece);
			}
		}

		List<ClientRewardCard> cards = new(3);
		if (artifact.HasValue)
		{
			cards.Add(artifact.Value);
		}

		for (int draw = 0; draw < 3 && cards.Count < 3; draw++)
		{
			if (bag.Count == 0)
			{
				throw new InvalidDataException(
					"The unlocked daily-reward pool cannot supply three cards.");
			}

			int bagIndex = random.Rand(bag.Count);
			cards.Add(bag[bagIndex]);
			bag.RemoveAt(bagIndex);
		}

		// LogicCalendar returns at least 100 even if no active event supplies a
		// useful multiplier. Normalize here as well so callers cannot diverge.
		int effectiveMultiplierPercent = Math.Max(100, dailyMultiplierPercent);
		for (int index = 0; index < cards.Count; index++)
		{
			ClientRewardCard card = cards[index];
			cards[index] = card with
			{
				Amount = unchecked(card.Amount * effectiveMultiplierPercent) / 100
			};
		}

		return new ClientDailyRewardResult(cards, rank.Intel, rank.Ticket, random.State);
	}

	internal static ClientCoopRewardResult CreateCoopReward(
		int score,
		int shipSeed,
		int coopMultiplierPercent,
		ClientRewardUnlocks unlocks,
		ClientNpcLoot closestNpcLoot,
		ClientCoopRewardParameters parameters)
	{
		if (parameters.DiamondProbability < 0 || parameters.ResourceProbability < 0)
		{
			throw new ArgumentOutOfRangeException(
				nameof(parameters), "Reward probabilities cannot be negative.");
		}
		int weightSum = parameters.DiamondProbability + parameters.ResourceProbability;
		if (weightSum < 1 || parameters.DiamondParameter1 == 0 ||
			parameters.ResourceParameter1 == 0)
		{
			throw new ArgumentException("Invalid co-op reward parameters.", nameof(parameters));
		}

		int depth = Math.Max(10, Math.Min(300, score));
		ClientLogicRandom random = new(shipSeed);
		random.Rand(4); // Artifact element is always rolled, although co-op excludes pieces.

		List<ClientRewardCard> cards = new(3);
		for (int slot = 0; slot < 3; slot++)
		{
			int retryCount = 0;
			while (true)
			{
				int weightedRoll = random.Rand(weightSum);
				bool diamonds = weightedRoll < parameters.DiamondProbability;
				if (slot == 0)
				{
					// The native code consumes the weighted roll before forcing slot 0.
					diamonds = true;
				}

				ClientRewardCard candidate = diamonds
					? CreateCoopDiamond(depth, coopMultiplierPercent, parameters)
					: CreateCoopResource(
						depth,
						coopMultiplierPercent,
						unlocks,
						closestNpcLoot,
						parameters,
						random);

				bool unique = true;
				for (int previous = 0; previous < cards.Count; previous++)
				{
					if (cards[previous].ResourceGlobalId == candidate.ResourceGlobalId)
					{
						unique = false;
						break;
					}
				}

				if (slot == 0 || unique || retryCount > 19)
				{
					// Exact native limit: initial candidate plus at most 20 retries;
					// candidate 21 is accepted even if it is still a duplicate.
					cards.Add(candidate);
					break;
				}

				retryCount++;
			}
		}

		return new ClientCoopRewardResult(cards, random.State);
	}

	private static ClientDailyRankReward FindRank(
		IReadOnlyList<ClientDailyRankReward> ranks,
		int victoryPoints)
	{
		for (int index = ranks.Count - 1; index >= 0; index--)
		{
			if (ranks[index].VictoryPoints <= victoryPoints)
			{
				return ranks[index];
			}
		}

		throw new InvalidDataException("No rank row is valid for the supplied victory points.");
	}

	private static void AddPositive(List<ClientRewardCard> pool, int resourceId, int amount)
	{
		if (amount > 0)
		{
			pool.Add(new ClientRewardCard(resourceId, amount));
		}
	}

	private static int GetArtifactResourceId(int neutralResourceId, int element)
	{
		if (element < 1 || element > 4)
		{
			throw new ArgumentOutOfRangeException(nameof(element));
		}
		return neutralResourceId + (element - 1) * 3;
	}

	private static ClientRewardCard CreateCoopDiamond(
		int depth,
		int multiplier,
		ClientCoopRewardParameters parameters)
	{
		int squareInput = unchecked(depth * parameters.DiamondParameter1);
		int amount = IntegerSquareRoot(squareInput) / 100 - parameters.DiamondParameter2 / 100;
		amount = unchecked(amount * multiplier) / 100;
		if (amount < 1)
		{
			amount = 1;
		}
		return new ClientRewardCard(Diamonds, amount);
	}

	private static ClientRewardCard CreateCoopResource(
		int depth,
		int multiplier,
		ClientRewardUnlocks unlocks,
		ClientNpcLoot loot,
		ClientCoopRewardParameters parameters,
		ClientLogicRandom random)
	{
		int resourceCount = unlocks.StoneCapacity == 0
			? 2
			: unlocks.IronCapacity == 0 ? 3 : 4;
		int resourceKind = random.Rand(resourceCount);
		int resourceId = Gold + resourceKind;
		int lootAmount = loot.GetAmount(resourceKind);
		int amount = unchecked(depth * unchecked(lootAmount + parameters.ResourceParameter2));
		amount /= parameters.ResourceParameter1;
		if (resourceKind == 0)
		{
			amount = unchecked(amount * 2);
		}
		amount = unchecked(amount * multiplier) / 100;
		return new ClientRewardCard(resourceId, amount);
	}

	private static int IntegerSquareRoot(int value)
	{
		if (value <= 0)
		{
			return 0;
		}

		uint remainder = (uint)value;
		uint result = 0;
		uint bit = 1u << 30;
		while (bit > remainder)
		{
			bit >>= 2;
		}
		while (bit != 0)
		{
			if (remainder >= result + bit)
			{
				remainder -= result + bit;
				result = (result >> 1) + bit;
			}
			else
			{
				result >>= 1;
			}
			bit >>= 2;
		}
		return (int)result;
	}

	private static int ReadInt(CsvTable table, CsvRow row, string columnName)
	{
		CsvColumn column = table.Columns[columnName];
		if (column == null)
		{
			throw new InvalidDataException($"Required CSV column '{columnName}' is missing.");
		}
		string value = column._data[row._start];
		if (string.IsNullOrEmpty(value))
		{
			return 0;
		}
		if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
		{
			throw new InvalidDataException(
				$"CSV value '{value}' in column '{columnName}' is not an Int32.");
		}
		return parsed;
	}
}

internal readonly record struct ClientRewardCard(int ResourceGlobalId, int Amount);

internal readonly record struct ClientRewardUnlocks(
	int StoneCapacity,
	int IronCapacity,
	bool ArtifactPiecesUnlocked);

internal readonly record struct ClientNpcLoot(int Gold, int Wood, int Stone, int Iron)
{
	internal int GetAmount(int resourceKind)
	{
		return resourceKind switch
		{
			0 => Gold,
			1 => Wood,
			2 => Stone,
			3 => Iron,
			_ => throw new ArgumentOutOfRangeException(nameof(resourceKind))
		};
	}
}

internal sealed record ClientDailyRankReward(
	int RankIndex,
	int VictoryPoints,
	int Diamond,
	int Gold,
	int Wood,
	int Stone,
	int Iron,
	int CommonPiece,
	int RarePiece,
	int Intel,
	int Ticket);

internal sealed record ClientDailyRewardResult(
	IReadOnlyList<ClientRewardCard> Cards,
	int Intel,
	int Tickets,
	int FinalRandomState);

internal readonly record struct ClientCoopRewardParameters(
	int DiamondProbability,
	int DiamondParameter1,
	int DiamondParameter2,
	int ResourceProbability,
	int ResourceParameter1,
	int ResourceParameter2)
{
	internal static ClientCoopRewardParameters Version30125 { get; } =
		new(20, 40000, 500, 40, 10, 600);
}

internal sealed record ClientCoopRewardResult(
	IReadOnlyList<ClientRewardCard> Cards,
	int FinalRandomState);
