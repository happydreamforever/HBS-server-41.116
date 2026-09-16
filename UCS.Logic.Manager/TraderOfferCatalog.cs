using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UCS.Core;
using UCS.Files;

namespace UCS.Logic.Manager;

// One row of offers.csv. OfferSlot is stored one-based in the file and converted
// to the zero-based slot the client commands use.
internal sealed class TraderOfferRow
{
	internal int Slot;
	internal int HqLevel;
	internal int PurchaseLimit;
	internal string CostResourceName;
	internal int CostResourceGlobalId;
	internal int CostAmount;
	internal string OfferResourceName;
	internal int OfferResourceGlobalId;
	internal int OfferAmount;

	public override string ToString()
	{
		return $"slot {Slot} HQ {HqLevel}+ limit {PurchaseLimit}: " +
			$"{CostAmount} {CostResourceName} ({CostResourceGlobalId}) -> " +
			$"{OfferAmount} {OfferResourceName} ({OfferResourceGlobalId})";
	}
}

// One named block of offers.csv. The block index is the client's offer instance and
// its global id is 54000000 + index (LogicData builds a global id as
// tableIndex * 1000000 + instanceId, and the offers table is index 54).
internal sealed class TraderOfferSet
{
	internal int Index;
	internal string Name;
	internal readonly List<TraderOfferRow> Rows = new List<TraderOfferRow>();

	internal int GlobalId
	{
		get { return TraderOfferCatalog.FirstOfferGlobalId + Index; }
	}
}

// offers.csv is the only source of Trader shop rows. The 30.125 client resolves a
// box with LogicTraderManager::getOfferForSlot (0x2e4870), which takes the item that
// command 18 stored (the named block, LogicOfferData) and walks that block's rows from
// the last one to the first, keeping the first row whose slot matches the request and
// whose one-based HqLevel the current offer HQ reaches. This class is the server-side
// mirror of that scan; it must not grow a second reward table.
internal static class TraderOfferCatalog
{
	// The client's offers table is index 54, not 55. LogicDataTable::createItem
	// (0x2c23bc) is a tbh jump table over the table index whose entries 54 and 55
	// construct LogicOfferData (0x2c27fe -> _ZN14LogicOfferDataC1EP6CSVRowP14LogicDataTable)
	// and LogicDeepLinkData (0x2c2810), and LogicSetTraderStateCommand::execute
	// resolves the offer with LogicDataTables::getTable(0x36 = 54)->getItemById(id).
	// So an offer id has to be 54 * 1000000 + the block's instance id; an id built on
	// 55 only ever resolved because LogicDataTable::getItemById keeps the low six
	// digits (GlobalID::getInstanceID) and drops the table part.
	internal const int FirstOfferGlobalId = 54000000;
	internal const int OfferSetCount = 10;
	internal const int SlotCount = 3;

	private const int ResourcesTableIndex = 3;
	private const int ResourceGlobalIdBase = 3000000;
	private const int ResourceGlobalIdLimit = 3000099;

	private static readonly object SyncRoot = new object();
	private static List<TraderOfferSet> _sets;
	private static Dictionary<string, int> _resourceIds;
	private static bool _loaded;

	internal static int SetCount
	{
		get
		{
			EnsureLoaded();
			return _sets.Count;
		}
	}

	// The id command 18 carries for a set. LogicSetTraderStateCommand::execute feeds it
	// to LogicDataTables::getTable(54)->getItemById and stores the result as the
	// manager's current offer, which LogicTraderManager::getOfferForSlot reads back
	// through [manager+0x14] -> [+0x60] (the rows of that one block). A null item means
	// every box of the shop resolves to nothing, so this id has to be a real block.
	internal static int GetOfferDataId(int setIndex)
	{
		TraderOfferSet set = GetSet(setIndex);
		return set == null ? -1 : set.GlobalId;
	}

	internal static TraderOfferSet GetSet(int index)
	{
		EnsureLoaded();
		if (index < 0 || index >= _sets.Count)
		{
			return null;
		}
		return _sets[index];
	}

	// The client's backwards scan: the last row of the slot whose HQ requirement
	// the player already meets wins. zeroBasedHqLevel is the value the server put
	// on the wire as HQLevel (the home's own 0-based building level), which is the
	// same number the client stores as traderOfferHqLevel.
	internal static TraderOfferRow ResolveForSlot(int setIndex, int slot, int zeroBasedHqLevel)
	{
		TraderOfferSet set = GetSet(setIndex);
		if (set == null || slot < 0 || slot >= SlotCount)
		{
			return null;
		}

		for (int i = set.Rows.Count - 1; i >= 0; i--)
		{
			TraderOfferRow row = set.Rows[i];
			if (row.Slot != slot)
			{
				continue;
			}
			if (row.HqLevel > zeroBasedHqLevel + 1)
			{
				continue;
			}
			return row;
		}

		return null;
	}

	// Resource names in offers.csv ("Diamonds", "Resource1", "EpicPieceFire",
	// "Ticket", ...) are resolved through the resources table the server already
	// loaded, so a row can never point at a resource the client does not know.
	internal static int GetResourceGlobalId(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return -1;
		}

		int globalId;
		if (ResourceIds.TryGetValue(name, out globalId))
		{
			return globalId;
		}

		return -1;
	}

	internal static string GetResourceName(int globalId)
	{
		if (globalId < ResourceGlobalIdBase || globalId > ResourceGlobalIdLimit)
		{
			return "?";
		}

		try
		{
			Data data = CSVManager.Tables.GetWithGlobalID(globalId);
			if (data != null)
			{
				return data.GetName();
			}
		}
		catch (Exception)
		{
		}

		return "?";
	}

	private static Dictionary<string, int> ResourceIds
	{
		get
		{
			if (_resourceIds == null)
			{
				Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
				try
				{
					foreach (Data data in CSVManager.Tables.Get(ResourcesTableIndex).Datas)
					{
						string name = data.GetName();
						if (!string.IsNullOrEmpty(name) && !index.ContainsKey(name))
						{
							index.Add(name, data.Id);
						}
					}
				}
				catch (Exception ex)
				{
					Logger.WriteError($"[Trader] resources table is unavailable, offers.csv resource ids cannot be resolved: {ex.Message}");
				}

				Logger.Write($"[Trader] resolved {index.Count} resource global ids from Gamefiles/csv/resources.csv.");
				_resourceIds = index;
			}

			return _resourceIds;
		}
	}

	private static void EnsureLoaded()
	{
		if (_loaded)
		{
			return;
		}

		lock (SyncRoot)
		{
			if (_loaded)
			{
				return;
			}

			_sets = new List<TraderOfferSet>();
			try
			{
				_sets = LoadOfferSets();
			}
			catch (Exception ex)
			{
				Logger.WriteError($"[Trader] Gamefiles/csv/offers.csv could not be read: {ex}");
			}

			int rows = 0;
			foreach (TraderOfferSet set in _sets)
			{
				rows += set.Rows.Count;
			}
			Logger.Write($"[Trader] loaded {_sets.Count} offer sets / {rows} rows from Gamefiles/csv/offers.csv.");
			// The index is what command 18 sends and what getOfferForSlot resolves, so
			// the mapping is worth having in the log when a shop looks wrong.
			for (int i = 0; i < _sets.Count; i++)
			{
				Logger.Write($"[Trader]   offer set {i}: id {_sets[i].GlobalId}, \"{_sets[i].Name}\", {_sets[i].Rows.Count} rows.");
			}

			_loaded = true;
		}
	}

	// The file has a header, a type row, then ten blocks. A block starts on the row
	// that carries a name and an offer slot (the name field of the following rows is
	// empty), so the blocks are delimited by content and not by a fixed row count. The
	// slot test is what keeps the type row from opening a block of its own: the client
	// numbers the blocks from zero, and the offer id command 18 carries is
	// 54000000 + that number, so a phantom block would misalign every set.
	private static List<TraderOfferSet> LoadOfferSets()
	{
		List<TraderOfferSet> sets = new List<TraderOfferSet>();
		string path = Path.Combine("Gamefiles", "csv", "offers.csv");
		if (!File.Exists(path))
		{
			throw new FileNotFoundException($"missing {path}");
		}

		string[] header = null;
		TraderOfferSet current = null;
		int cName = -1, cSlot = -1, cHq = -1, cLimit = -1;
		int cCostResource = -1, cCostAmount = -1, cOfferResource = -1, cOfferAmount = -1;

		foreach (string line in File.ReadAllLines(path))
		{
			string[] row = SplitLine(line);
			if (header == null)
			{
				header = row;
				cName = Column(header, "Name");
				cSlot = Column(header, "OfferSlot");
				cHq = Column(header, "HqLevel");
				cLimit = Column(header, "PurchaseLimit");
				cCostResource = Column(header, "CostResource");
				cCostAmount = Column(header, "CostAmount");
				cOfferResource = Column(header, "OfferResource");
				cOfferAmount = Column(header, "OfferAmount");
				continue;
			}

			string name = Value(row, cName);
			int slot = Int(row, cSlot);
			if (slot <= 0)
			{
				// The type row ("String","int",...) carries a name but no offer, and so
				// does a trailing empty line. Neither may open a block: the client keys
				// an offer id on the block's position in the file (54000000 + index), so
				// a phantom block would shift every set by one and the shop would be
				// resolved from the previous block - visible as a Trader log that does
				// not match the screen, and as purchases charged at the wrong price.
				continue;
			}

			if (name.Length > 0)
			{
				current = new TraderOfferSet { Index = sets.Count, Name = name };
				sets.Add(current);
			}

			if (current == null)
			{
				continue;
			}

			TraderOfferRow offer = new TraderOfferRow
			{
				Slot = slot - 1,
				HqLevel = Int(row, cHq),
				PurchaseLimit = Int(row, cLimit),
				CostResourceName = Value(row, cCostResource),
				CostAmount = Int(row, cCostAmount),
				OfferResourceName = Value(row, cOfferResource),
				OfferAmount = Int(row, cOfferAmount)
			};
			offer.CostResourceGlobalId = GetResourceGlobalId(offer.CostResourceName);
			offer.OfferResourceGlobalId = GetResourceGlobalId(offer.OfferResourceName);
			if (offer.CostResourceGlobalId < 0 || offer.OfferResourceGlobalId < 0)
			{
				Logger.WriteWarning($"[Trader] offers.csv row \"{current.Name}\" slot {slot} references an unknown " +
					$"resource ({offer.CostResourceName} / {offer.OfferResourceName}) and is ignored.");
				continue;
			}

			current.Rows.Add(offer);
		}

		return sets;
	}

	// Quoted fields are real in these files, so this cannot be a plain Split(',').
	private static string[] SplitLine(string line)
	{
		return CsvLine.Split(line);
	}

	private static int Column(string[] header, string name)
	{
		for (int i = 0; i < header.Length; i++)
		{
			if (string.Equals(header[i].Trim(), name, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}

		return -1;
	}

	private static string Value(string[] row, int column)
	{
		if (column < 0 || column >= row.Length)
		{
			return string.Empty;
		}
		return row[column].Trim();
	}

	private static int Int(string[] row, int column)
	{
		int value;
		if (int.TryParse(Value(row, column), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
		{
			return value;
		}

		return 0;
	}
}
