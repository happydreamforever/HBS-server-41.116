using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UCS.Core;

namespace UCS.Logic.Clan;

// Fake "operation history" for the member-stats screen, served by
// AllianceMemberStatsMessage (24350) and hand-editable in Config/member_stats.json.
//
// The wire contract is a 4x4 grid of ints per member (AllianceMemberStatEntry::decode,
// libg 0x3177fe), addressed row-major as entry + row*0x10 + col*4 + 0xc:
//
//   row = the time dimension the screen has selected ([AllianceScreenMemberStats+0x4bc],
//         printed as TID_MEMBER_STAT_TIME_DIMENSION_<row>)
//         0 This Week | 1 Last Week | 2 Weekly Average | 3 Grand Total
//   col = the stat column, labelled by the static headers of the
//         "alliance_member_stat_item" clip in this order (client strings in texts.csv):
//         0 Intel collected | 1 Attacks done | 2 Attacks missed | 3 Participation
//
// Participation is a percentage, so it is 0..100. The server simulates no operations, so
// these numbers are test data: the file is the source of truth for the screen, and any
// member missing from it gets a deterministic pseudo-history generated from the avatar id
// (written back to the file, so it can be edited afterwards).
public static class AllianceMemberStatsStore
{
	public const int Rows = 4;
	public const int Cols = 4;

	// Row keys accepted in the JSON file, in wire order.
	private static readonly string[] RowKeys = { "thisWeek", "lastWeek", "weeklyAverage", "grandTotal" };

	private static readonly string StorePath;

	private static readonly object _lock = new object();

	// avatarId -> 16 ints, row-major. Null until EnsureLoaded.
	private static Dictionary<long, int[]> _grids;

	static AllianceMemberStatsStore()
	{
		string exeDirPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config", "member_stats.json");
		string cwdPath = Path.Combine(Directory.GetCurrentDirectory(), "Config", "member_stats.json");
		StorePath = File.Exists(exeDirPath) ? exeDirPath : cwdPath;
		Logger.Write($"[Alliance] member stats store: {StorePath}");
	}

	// Returns the member's 16 grid ints. fromFile is false when the values were generated
	// here because the member has no entry yet (the generated entry is then saved).
	public static int[] GetGrid(long avatarId, string name, int score, out bool fromFile)
	{
		lock (_lock)
		{
			EnsureLoaded();
			if (_grids.TryGetValue(avatarId, out int[] grid))
			{
				fromFile = true;
				return grid;
			}
			grid = Generate(avatarId, score);
			_grids[avatarId] = grid;
			Save();
			Logger.Write($"[Alliance] member_stats.json: generated history for {name}#{avatarId} " +
				$"(edit {StorePath} to change it)");
			fromFile = false;
			return grid;
		}
	}

	private static void EnsureLoaded()
	{
		if (_grids != null)
		{
			return;
		}
		_grids = new Dictionary<long, int[]>();
		try
		{
			if (!File.Exists(StorePath))
			{
				return;
			}
			JObject root = JObject.Parse(File.ReadAllText(StorePath));
			JObject members = root["members"] as JObject;
			if (members == null)
			{
				Logger.Write($"[Alliance] '{StorePath}' has no \"members\" object — ignoring it");
				return;
			}
			foreach (JProperty prop in members.Properties())
			{
				if (!long.TryParse(prop.Name, out long avatarId))
				{
					continue;
				}
				_grids[avatarId] = ReadGrid(avatarId, prop.Value as JObject);
			}
			Logger.Write($"[Alliance] member stats: {_grids.Count} member entr{(_grids.Count == 1 ? "y" : "ies")} from {StorePath}");
		}
		catch (Exception ex)
		{
			Logger.Write($"[Alliance] failed to load '{StorePath}': {ex.Message}");
		}
	}

	// Reads one member's entry. Row keys are matched case-insensitively; a row may also be
	// given as "row0".."row3". A short or missing row is zero-filled rather than rejected,
	// so a half-edited file still renders.
	private static int[] ReadGrid(long avatarId, JObject entry)
	{
		int[] grid = new int[Rows * Cols];
		if (entry == null)
		{
			Logger.Write($"[Alliance] member_stats.json: entry {avatarId} is not an object — using zeros");
			return grid;
		}
		for (int row = 0; row < Rows; row++)
		{
			JArray values = null;
			foreach (JProperty prop in entry.Properties())
			{
				string key = prop.Name;
				if (key.Equals(RowKeys[row], StringComparison.OrdinalIgnoreCase) ||
					key.Equals("row" + row, StringComparison.OrdinalIgnoreCase))
				{
					values = prop.Value as JArray;
					break;
				}
			}
			if (values == null)
			{
				continue;
			}
			for (int col = 0; col < Cols && col < values.Count; col++)
			{
				JValue value = values[col] as JValue;
				grid[row * Cols + col] = value?.Value == null ? 0 : Convert.ToInt32(value.Value);
			}
			if (values.Count != Cols)
			{
				Logger.Write($"[Alliance] member_stats.json: {avatarId} '{RowKeys[row]}' has " +
					$"{values.Count} value(s), expected {Cols} — the rest are 0");
			}
		}
		return grid;
	}

	private static void Save()
	{
		try
		{
			string directory = Path.GetDirectoryName(StorePath);
			if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
			{
				Directory.CreateDirectory(directory);
			}
			JObject members = new JObject();
			foreach (KeyValuePair<long, int[]> kv in _grids.OrderBy(k => k.Key))
			{
				JObject entry = new JObject();
				for (int row = 0; row < Rows; row++)
				{
					JArray values = new JArray();
					for (int col = 0; col < Cols; col++)
					{
						values.Add(kv.Value[row * Cols + col]);
					}
					entry[RowKeys[row]] = values;
				}
				members[kv.Key.ToString()] = entry;
			}
			JObject root = new JObject
			{
				["_README"] = new JArray(
					"Fake operation history for the member-stats screen (24350). Safe to edit by hand.",
					"Rows = the screen's time dimension: thisWeek, lastWeek, weeklyAverage, grandTotal.",
					"Columns = [intelCollected, attacksDone, attacksMissed, participationPercent].",
					"A member missing from this file gets a generated entry written here on first request."),
				["members"] = members
			};
			File.WriteAllText(StorePath, root.ToString(Formatting.Indented));
		}
		catch (Exception ex)
		{
			Logger.Write($"[Alliance] failed to save '{StorePath}': {ex.Message}");
		}
	}

	// Deterministic pseudo-history derived from the avatar id, so a member's numbers are
	// stable across restarts and still look like a real player's. Purely test data.
	private static int[] Generate(long avatarId, int score)
	{
		uint seed = (uint)(avatarId * 2654435761u);
		int weeks = 3 + (int)(seed % 6);                                  // 3..8 weeks of history
		int doneTotal = 18 + (int)(seed % 37);                            // 18..54 attacks
		int missTotal = (int)((seed >> 3) % 6);                           // 0..5 missed
		int intelTotal = doneTotal * (2 + (int)((seed >> 5) % 3)) + Math.Max(0, score) / 10;
		int doneWeek = Math.Max(1, doneTotal / 4 + (int)(seed % 3) - 1);
		int missWeek = (int)((seed >> 7) % 2);
		int intelWeek = doneWeek * (2 + (int)((seed >> 5) % 3)) + Math.Max(0, score) / 60;
		int doneLast = Math.Max(0, doneWeek - 1 + (int)((seed >> 9) % 3));
		int missLast = (int)((seed >> 11) % 2);
		int intelLast = doneLast * (2 + (int)((seed >> 5) % 3)) + Math.Max(0, score) / 60;

		int[] grid = new int[Rows * Cols];
		WriteRow(grid, 0, intelWeek, doneWeek, missWeek);
		WriteRow(grid, 1, intelLast, doneLast, missLast);
		WriteRow(grid, 2, intelTotal / weeks, doneTotal / weeks, missTotal / weeks);
		WriteRow(grid, 3, intelTotal, doneTotal, missTotal);
		return grid;
	}

	private static void WriteRow(int[] grid, int row, int intel, int done, int missed)
	{
		int total = done + missed;
		grid[row * Cols + 0] = intel;
		grid[row * Cols + 1] = done;
		grid[row * Cols + 2] = missed;
		grid[row * Cols + 3] = total == 0 ? 0 : (int)Math.Round(100.0 * done / total);
	}
}
