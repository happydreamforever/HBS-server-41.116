using System;
using System.Collections.Generic;
using System.Globalization;
using UCS.Files;

namespace UCS.Logic.Trader;

internal sealed record TraderOfferRow(
	int SlotIndex,
	int MinimumHqLevel,
	int PurchaseLimit,
	int CostResourceGlobalId,
	int CostAmount,
	int RewardResourceGlobalId,
	int RewardAmount);

internal sealed record TraderOfferSet(int Index, string Name, IReadOnlyList<TraderOfferRow> Rows);

/// <summary>
/// Parses the pinned offers.csv and reproduces LogicTraderManager::getOfferForSlot:
/// scan the active set backwards and return the highest eligible HQ row.
/// </summary>
internal sealed class TraderOfferCatalog
{
	private static readonly Lazy<TraderOfferCatalog> CurrentCatalog =
		new Lazy<TraderOfferCatalog>(() => Load("Gamefiles/csv/offers.csv"), true);

	private readonly IReadOnlyList<TraderOfferSet> _sets;

	internal int SetCount => _sets.Count;

	private TraderOfferCatalog(IReadOnlyList<TraderOfferSet> sets)
	{
		_sets = sets;
	}

	internal static TraderOfferCatalog Current => CurrentCatalog.Value;

	internal static TraderOfferCatalog Load(string path)
	{
		Table table = new Table(path);
		List<TraderOfferSet> sets = new List<TraderOfferSet>(table.Rows.Count);

		for (int setIndex = 0; setIndex < table.Rows.Count; setIndex++)
		{
			Row group = table.Rows[setIndex];
			List<TraderOfferRow> rows = new List<TraderOfferRow>(group._end - group._start);
			for (int physicalRow = group._start; physicalRow < group._end; physicalRow++)
			{
				int slot = ReadInt(table, "OfferSlot", physicalRow) - 1;
				int hq = ReadInt(table, "HqLevel", physicalRow);
				int limit = ReadInt(table, "PurchaseLimit", physicalRow);
				int costId = TraderResourceWallet.ResolveGlobalId(Read(table, "CostResource", physicalRow));
				int rewardId = TraderResourceWallet.ResolveGlobalId(Read(table, "OfferResource", physicalRow));
				int costAmount = ReadInt(table, "CostAmount", physicalRow);
				int rewardAmount = ReadInt(table, "OfferAmount", physicalRow);

				if (slot < 0 || slot > 2 || hq < 1 || limit < 0 ||
					costAmount < 0 || rewardAmount < 0 || costId < 0 || rewardId < 0)
				{
					throw new InvalidOperationException(
						$"Invalid Trader offer row {physicalRow + 3} in {path}.");
				}

				rows.Add(new TraderOfferRow(
					slot,
					hq,
					limit,
					costId,
					costAmount,
					rewardId,
					rewardAmount));
			}
			sets.Add(new TraderOfferSet(setIndex, group.Name, rows));
		}

		if (sets.Count == 0)
		{
			throw new InvalidOperationException($"Trader offer catalog {path} is empty.");
		}
		return new TraderOfferCatalog(sets);
	}

	internal TraderOfferRow Resolve(
		int setIndex,
		int slotIndex,
		int zeroBasedHqLevel,
		Func<int, bool> isResourceUnlocked)
	{
		if (setIndex < 0 || setIndex >= _sets.Count || slotIndex < 0 || slotIndex > 2)
		{
			return null;
		}

		IReadOnlyList<TraderOfferRow> rows = _sets[setIndex].Rows;
		for (int i = rows.Count - 1; i >= 0; i--)
		{
			TraderOfferRow row = rows[i];
			if (row.SlotIndex != slotIndex || row.MinimumHqLevel > zeroBasedHqLevel + 1)
			{
				continue;
			}
			if (!isResourceUnlocked(row.CostResourceGlobalId) ||
				!isResourceUnlocked(row.RewardResourceGlobalId))
			{
				continue;
			}
			return row;
		}
		return null;
	}

	private static string Read(Table table, string column, int row)
	{
		Column value = table.Columns[column];
		if (value == null)
		{
			throw new InvalidOperationException($"offers.csv has no {column} column.");
		}
		return value._data[row];
	}

	private static int ReadInt(Table table, string column, int row)
	{
		string text = Read(table, column, row);
		if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
		{
			throw new InvalidOperationException(
				$"offers.csv row {row + 3} has invalid integer {column}='{text}'.");
		}
		return value;
	}
}
