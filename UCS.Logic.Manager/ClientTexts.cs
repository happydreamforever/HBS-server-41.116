using System;
using System.Collections.Generic;
using System.IO;
using UCS.Core;

namespace UCS.Logic.Manager;

// The client's own strings, so the Trader popup can be logged in the client's words
// instead of described in csv words.
//
// Gamefiles/csv/texts.csv is the same file the client ships as
// app-assets/csv/texts.csv: one row per TID with a column per language. The Trader
// screen is built from these:
//
//   TID_TRADER_CRATE_NAME              "Trader Crate"
//   TID_OFFERS                         "Extra offers:"
//   TID_OFFERS_AVAILABLE               "x<number> Available"
//   TID_NO_TRADER_OFFER_PURCHASES_LEFT "Sold out!"
//   TID_TRADER_LEAVING_IN_MESSAGE      "Trader leaving in <time>"
//   TID_TRADER_IS_AWAY_MESSAGE         "The Trader is out restocking her supplies."
//   TID_BUTTON_BUY_OFFER / TID_FREE    "Buy" / "Free"
//
// Resource names need the same treatment, and this is the part that matters: the
// resources table calls the four main resources "Resource1".."Resource4" and the
// Trader's token "Scrap", while the UI renders the TID of the row - Gold, Wood, Stone,
// Iron, Hero Tokens, Trader Tickets. Logging the csv names is how a shop resolved from
// the wrong offers.csv block could read as plausible in the log and wrong on the
// screen, so the screen mirror resolves names the way the client does.
//
// Logging only: nothing here is ever sent to the client.
internal static class ClientTexts
{
	// The resources table index is 3, so its global ids start here; the low six digits
	// are the row's position in resources.csv.
	private const int ResourceGlobalIdBase = 3000000;
	private const string EnglishColumn = "EN";

	private static readonly object SyncRoot = new object();
	private static Dictionary<string, string> _strings;
	private static Dictionary<int, string> _resourceTids;

	// The English text of a TID, or an empty string when the file has no such row (the
	// caller decides the fallback: the client's own fallback language is English).
	internal static string Get(string tid)
	{
		if (string.IsNullOrEmpty(tid))
		{
			return string.Empty;
		}

		string text;
		return Strings.TryGetValue(tid, out text) ? text : string.Empty;
	}

	// What the client renders for a resource global id: the TID of that row, or the
	// name the caller already had when the row or its TID is missing.
	internal static string ResourceName(int resourceGlobalId, string fallbackName)
	{
		Dictionary<int, string> tids = ResourceTids;
		string tid;
		if (tids.TryGetValue(resourceGlobalId - ResourceGlobalIdBase, out tid))
		{
			string text = Get(tid);
			if (text.Length > 0)
			{
				return text;
			}
		}

		return fallbackName;
	}

	private static Dictionary<string, string> Strings
	{
		get
		{
			if (_strings == null)
			{
				lock (SyncRoot)
				{
					if (_strings == null)
					{
						Dictionary<string, string> index = new Dictionary<string, string>(StringComparer.Ordinal);
						try
						{
							LoadStrings(index);
						}
						catch (Exception ex)
						{
							Logger.WriteError($"[Trader] Gamefiles/csv/texts.csv could not be read, the screen log " +
								$"falls back to csv names: {ex.Message}");
						}

						Logger.Write($"[Trader] loaded {index.Count} client strings from Gamefiles/csv/texts.csv " +
							$"({EnglishColumn} column).");
						_strings = index;
					}
				}
			}

			return _strings;
		}
	}

	private static Dictionary<int, string> ResourceTids
	{
		get
		{
			if (_resourceTids == null)
			{
				lock (SyncRoot)
				{
					if (_resourceTids == null)
					{
						LoadResources();
					}
				}
			}

			return _resourceTids;
		}
	}

	// Row 1 is the column names and row 2 the types; both the client and this reader
	// skip the type row, which is why resource instance 0 is the first data row. No row
	// of resources.csv has an empty name, so the position in the file is the instance id.
	private static void LoadStrings(Dictionary<string, string> index)
	{
		string path = Path.Combine("Gamefiles", "csv", "texts.csv");
		if (!File.Exists(path))
		{
			throw new FileNotFoundException($"missing {path}");
		}

		string[] lines = File.ReadAllLines(path);
		if (lines.Length < 3)
		{
			return;
		}

		string[] header = CsvLine.Split(lines[0]);
		int column = -1;
		for (int i = 0; i < header.Length; i++)
		{
			if (string.Equals(header[i].Trim(), EnglishColumn, StringComparison.OrdinalIgnoreCase))
			{
				column = i;
				break;
			}
		}

		if (column < 0)
		{
			// TID first, then one column per language: English is the second column.
			column = 1;
		}

		for (int i = 2; i < lines.Length; i++)
		{
			string[] row = CsvLine.Split(lines[i]);
			if (row.Length <= column)
			{
				continue;
			}

			string tid = row[0].Trim();
			if (tid.Length == 0 || index.ContainsKey(tid))
			{
				continue;
			}

			index.Add(tid, row[column]);
		}
	}

	private static void LoadResources()
	{
		Dictionary<int, string> tids = new Dictionary<int, string>();
		try
		{
			string path = Path.Combine("Gamefiles", "csv", "resources.csv");
			string[] lines = File.ReadAllLines(path);
			int instance = 0;
			for (int i = 2; i < lines.Length; i++)
			{
				string[] row = CsvLine.Split(lines[i]);
				if (row.Length < 2 || row[0].Trim().Length == 0)
				{
					continue;
				}

				tids[instance] = row[1].Trim();
				instance++;
			}

			Logger.Write($"[Trader] mapped {instance} resource rows to their TIDs for the screen log.");
		}
		catch (Exception ex)
		{
			Logger.WriteError($"[Trader] Gamefiles/csv/resources.csv could not be read, the screen log falls " +
				$"back to csv resource names: {ex.Message}");
		}

		_resourceTids = tids;
	}
}
