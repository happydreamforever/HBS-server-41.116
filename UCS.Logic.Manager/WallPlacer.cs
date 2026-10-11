using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace UCS.Logic.Manager;

/// <summary>
/// Places and removes Wall entries (buildings.csv row "Wall", global id
/// 1000019) in a home JSON object. The Wall row has no level rows
/// (LevelCount 1), so entries use "lvl": 0 — the same one-level convention as
/// statues and every other level-less object: BuyBuildingCommand stores lvl 0
/// for fresh placements, UpgradeToMax keeps LevelCount-1 = 0, and
/// MoveBuildingCommand indexes Width/Height[0], both filled by the Wall row.
/// </summary>
public static class WallPlacer
{
	public const int WallGlobalID = 1000019;

	/// <summary>
	/// Collects every tile covered by an entry of buildings/obstacles/decos/
	/// traps as "x,y" strings. <paramref name="buildingSize"/> maps a building
	/// entry to its footprint {width, height}; entries of the other sections
	/// are 1x1. Used to keep walls from dropping onto occupied tiles.
	/// </summary>
	public static HashSet<string> CollectOccupiedTiles(JObject home, Func<JObject, int[]> buildingSize)
	{
		HashSet<string> hashSet = new HashSet<string>();
		string[] array = new string[4] { "buildings", "obstacles", "decos", "traps" };
		string[] array2 = array;
		foreach (string text in array2)
		{
			if (!(home[text] is JArray items))
			{
				continue;
			}
			foreach (JToken item in items)
			{
				if (!(item is JObject obj))
				{
					continue;
				}
				int x = obj.Value<int>("x");
				int y = obj.Value<int>("y");
				int num = 1;
				int num2 = 1;
				if (text == "buildings" && buildingSize != null)
				{
					int[] array3 = buildingSize(obj);
					num = array3[0];
					num2 = array3[1];
				}
				for (int i = 0; i < num; i++)
				{
					for (int j = 0; j < num2; j++)
					{
						hashSet.Add(x + i + "," + (y + j));
					}
				}
			}
		}
		return hashSet;
	}

	/// <summary>
	/// Places walls along the perimeter of the inclusive rectangle
	/// (x1,y1)-(x2,y2); a zero-height or zero-width rectangle degenerates to a
	/// line. Tiles present in <paramref name="occupied"/> are skipped, and at
	/// most <paramref name="maxWalls"/> entries are added per call. Returns
	/// the number of walls placed.
	/// </summary>
	public static int PlaceWalls(JObject home, int x1, int y1, int x2, int y2, HashSet<string> occupied, int maxWalls = 300)
	{
		if (!(home["buildings"] is JArray buildings))
		{
			buildings = new JArray();
			home["buildings"] = buildings;
		}
		if (x1 > x2)
		{
			(x1, x2) = (x2, x1);
		}
		if (y1 > y2)
		{
			(y1, y2) = (y2, y1);
		}
		HashSet<string> hashSet = new HashSet<string>();
		int num = 0;
		void TryPlace(int x, int y)
		{
			if (!hashSet.Add(x + "," + y) || (occupied != null && occupied.Contains(x + "," + y)) || num >= maxWalls)
			{
				return;
			}
			buildings.Add(new JObject
			{
				{ "data", WallGlobalID },
				{ "lvl", 0 },
				{ "x", x },
				{ "y", y }
			});
			num++;
		}
		for (int i = x1; i <= x2; i++)
		{
			TryPlace(i, y1);
			TryPlace(i, y2);
		}
		for (int j = y1 + 1; j < y2; j++)
		{
			TryPlace(x1, j);
			TryPlace(x2, j);
		}
		return num;
	}

	/// <summary>Removes every Wall entry. Returns the number removed.</summary>
	public static int ClearWalls(JObject home)
	{
		if (!(home["buildings"] is JArray buildings))
		{
			return 0;
		}
		int num = 0;
		for (int i = buildings.Count - 1; i >= 0; i--)
		{
			if (buildings[i].Value<int?>("data") == WallGlobalID)
			{
				buildings.RemoveAt(i);
				num++;
			}
		}
		return num;
	}
}
