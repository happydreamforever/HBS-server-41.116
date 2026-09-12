using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files.CSV_Logic;
using UCS.Helpers;

namespace UCS.Logic.Manager;

public class NpcBaseGenerator
{
	private const int TRY_LIMIT = 1000;

	private static Random rand;

	private int[,] grid;

	private int gridWidth;

	private int gridHeight;

	private int initialAvailableGridCount;

	private int placementZoneX;

	private int placementZoneY;

	private int placementZoneW;

	private int placementZoneH;

	private bool hasPlacementZone;

	private NpcBaseGeneratorConfig npcConfig;

	private JArray generatedObjects = new JArray();

	public NpcBaseGenerator(NpcBaseGeneratorConfig npcCfg)
	{
		npcConfig = npcCfg;
		gridWidth = npcCfg.GridWidth;
		gridHeight = npcCfg.GridHeight;

		if (npcCfg.Seed < 0)
		{
			npcCfg.Seed = new Random().Next();
		}
		rand = new Random(npcCfg.Seed);
	}

	public string Generate()
	{
		Logger.WriteDebug($"[NpcBaseGenerator] Type={npcConfig.NpcType} HQ={npcConfig.HQLevel} Exp={npcConfig.ExpLevel} Seed={npcConfig.Seed}");

		grid = LoadOrGenerateGrid();
		generatedObjects = new JArray();

		ComputePlacementZone();
		ApplyPreloadedBase();
		PlaceLayoutBuildingsFromGrid();

		if (!HasHQPlaced())
		{
			PlaceHQ();
		}

		switch (npcConfig.NpcType)
		{
			case NpcBaseType.ResourceBase:
				GenerateResourceBase();
				break;
			case NpcBaseType.GearheartBase:
				GenerateGearheartBase();
				break;
			case NpcBaseType.HammerManBase:
				GenerateHammerManBase();
				break;
			case NpcBaseType.DrTBase:
				GenerateDrTBase();
				break;
		}

		PlaceMines();

		return ClassifyAndBuildJson();
	}

	private int[,] LoadOrGenerateGrid()
	{
		if (!string.IsNullOrEmpty(npcConfig.LevelLayout))
		{
			string path = "Config/maps/" + npcConfig.LevelLayout + ".csv";
			if (File.Exists(path))
			{
				int[,] loaded = ReadCSV(path);
				gridHeight = loaded.GetLength(0);
				gridWidth = loaded.GetLength(1);
				initialAvailableGridCount = CountAvailableCells(loaded);
				Logger.WriteDebug($"[NpcBaseGenerator] Loaded layout {npcConfig.LevelLayout} ({gridWidth}x{gridHeight}), available cells={initialAvailableGridCount}");
				return loaded;
			}
			Logger.WriteDebug($"[NpcBaseGenerator] Layout file not found: {path}, using procedural grid.");
		}

		int[,] procedural = GenerateProceduralGrid();
		gridHeight = procedural.GetLength(0);
		gridWidth = procedural.GetLength(1);
		initialAvailableGridCount = CountAvailableCells(procedural);
		return procedural;
	}

	private int[,] GenerateProceduralGrid()
	{
		int w = Math.Max(gridWidth, 4);
		int h = Math.Max(gridHeight, 4);
		int[,] g = new int[h, w];

		if (npcConfig.ProceduralIsland)
		{
			int cx = w / 2;
			int cy = h / 2;
			double baseRadius = Math.Min(w, h) * 0.44;
			for (int y = 0; y < h; y++)
			{
				for (int x = 0; x < w; x++)
				{
					double dx = x - cx;
					double dy = y - cy;
					double dist = Math.Sqrt(dx * dx + dy * dy);
					double wobble = 0.8 + 0.4 * ProceduralNoise(x, y);
					g[y, x] = (dist <= baseRadius * wobble) ? 1 : 0;
				}
			}
		}
		else
		{
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++)
					g[y, x] = 1;
		}
		return g;
	}

	private static double ProceduralNoise(int x, int y)
	{
		double v = Math.Sin(x * 12.9898 + y * 78.233) * 43758.5453;
		return v - Math.Floor(v);
	}

	private void PlaceLayoutBuildingsFromGrid()
	{
		for (int y = 0; y < grid.GetLength(0); y++)
		{
			for (int x = 0; x < grid.GetLength(1); x++)
			{
				int cell = grid[y, x];
				if (cell < 100)
				{
					continue;
				}

				int w = GetSizeWidth(cell);
				int h = GetSizeHeight(cell);
				if (!CheckPositionAvailable(x, y, w, h))
				{
					continue;
				}

				int lvl = MaxLevelForHQ(cell, npcConfig.HQLevel);
				AddObject(cell, lvl, x, y);
				OccupyPosition(x, y, w, h);
			}
		}
	}

	private void ApplyPreloadedBase()
	{
		if (string.IsNullOrWhiteSpace(npcConfig.PreloadedBaseJson))
		{
			return;
		}

		try
		{
			JObject preloaded = JObject.Parse(npcConfig.PreloadedBaseJson);
			ApplyPreloadedArray(preloaded["buildings"] as JArray);
			ApplyPreloadedArray(preloaded["traps"] as JArray);
			ApplyPreloadedArray(preloaded["obstacles"] as JArray);
			ApplyPreloadedArray(preloaded["decos"] as JArray);
		}
		catch (Exception ex)
		{
			Logger.WriteDebug($"[NpcBaseGenerator] Failed to parse PreloadedBaseJson: {ex.Message}");
		}
	}

	private void ApplyPreloadedArray(JArray arr)
	{
		if (arr == null)
		{
			return;
		}

		for (int i = 0; i < arr.Count; i++)
		{
			if (arr[i] is not JObject obj)
			{
				continue;
			}

			int dataId = obj.Value<int>("data");
			int lvl = obj.Value<int?>("lvl") ?? MaxLevelForHQ(dataId, npcConfig.HQLevel);
			int w = GetSizeWidth(dataId);
			int h = GetSizeHeight(dataId);

			int x;
			int y;
			if (obj.Property("x") != null && obj.Property("y") != null)
			{
				x = obj.Value<int>("x");
				y = obj.Value<int>("y");
			}
			else
			{
				int[] pos = GetShapedAvailablePosition(w, h);
				if (pos == null)
				{
					continue;
				}
				x = pos[0];
				y = pos[1];
			}

			if (!CheckPositionAvailable(x, y, w, h))
			{
				continue;
			}

			JObject placed = (JObject)obj.DeepClone();
			placed["x"] = x;
			placed["y"] = y;
			placed["lvl"] = lvl;
			generatedObjects.Add(placed);
			OccupyPosition(x, y, w, h);
		}
	}

	private bool HasHQPlaced()
	{
		for (int i = 0; i < generatedObjects.Count; i++)
		{
			int dataId = generatedObjects[i].Value<int>("data");
			if (IsHQBuilding(dataId))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsHQBuilding(int globalId)
	{
		if (globalId / 1000000 != 1)
		{
			return false;
		}
		Buildings bld = CSVManager.Tables.GetWithGlobalID(globalId) as Buildings;
		return bld != null && bld.BuildingClass == "Town Hall";
	}

	private int GetHQBuildingId()
	{
		string name = npcConfig.NpcType switch
		{
			NpcBaseType.ResourceBase => "HQ",
			NpcBaseType.GearheartBase => "GearheartbossHQ",
			NpcBaseType.HammerManBase => "HammermanbossHQ",
			NpcBaseType.DrTBase => "Terror Core",
			_ => "HQ"
		};

		Buildings bld = CSVManager.Tables.GetBuildingsWithName(name);
		return bld?.GetGlobalID() ?? 1000000;
	}

	private void PlaceHQ()
	{
		int hqId = GetHQBuildingId();
		int hqLevel = Math.Max(0, npcConfig.HQLevel - 1);
		int w = GetSizeWidth(hqId);
		int h = GetSizeHeight(hqId);
		int[] pos = GetHQPosition(w, h);
		if (pos != null)
		{
			AddObject(hqId, hqLevel, pos[0], pos[1]);
			OccupyPosition(pos[0], pos[1], w, h);
		}
	}

	private void ComputePlacementZone()
	{
		int minX = int.MaxValue;
		int minY = int.MaxValue;
		int maxX = 0;
		int maxY = 0;
		bool any = false;

		for (int y = 0; y < grid.GetLength(0); y++)
		{
			for (int x = 0; x < grid.GetLength(1); x++)
			{
				if (!CheckGridAvailable(x, y))
				{
					continue;
				}
				any = true;
				minX = Math.Min(minX, x);
				maxX = Math.Max(maxX, x);
				minY = Math.Min(minY, y);
				maxY = Math.Max(maxY, y);
			}
		}

		if (!any)
		{
			hasPlacementZone = false;
			return;
		}

		int fullW = maxX - minX + 1;
		int fullH = maxY - minY + 1;
		int marginX = Math.Max(1, fullW / 8);
		int marginY = Math.Max(1, fullH / 8);

		placementZoneX = minX + marginX;
		placementZoneY = minY + marginY;
		placementZoneW = Math.Max(1, fullW - marginX * 2);
		placementZoneH = Math.Max(1, fullH - marginY * 2);
		hasPlacementZone = true;
	}

	private int[] GetHQPosition(int w, int h)
	{
		if (hasPlacementZone)
		{
			int x = placementZoneX + Math.Max(0, (placementZoneW - w) / 2);
			int y = placementZoneY + Math.Max(0, (placementZoneH - h) / 2);
			if (CheckPositionAvailable(x, y, w, h))
			{
				return new int[] { x, y };
			}
		}
		return GetShapedAvailablePosition(w, h);
	}

	private int[] GetShapedAvailablePosition(int w, int h)
	{
		if (hasPlacementZone)
		{
			int zoneEndX = placementZoneX + placementZoneW;
			int zoneEndY = placementZoneY + placementZoneH;
			int startRow = rand.Next(0, Math.Max(1, placementZoneH));
			for (int rowOffset = 0; rowOffset < placementZoneH; rowOffset++)
			{
				int y = placementZoneY + (startRow + rowOffset) % placementZoneH;
				if (y + h > zoneEndY)
				{
					continue;
				}

				int startCol = rand.Next(0, Math.Max(1, placementZoneW));
				for (int colOffset = 0; colOffset < placementZoneW; colOffset++)
				{
					int x = placementZoneX + (startCol + colOffset) % placementZoneW;
					if (x + w > zoneEndX)
					{
						continue;
					}
					if (CheckPositionAvailable(x, y, w, h))
					{
						return new int[] { x, y };
					}
				}
			}
		}

		return GetRandomAvailablePosition(w, h);
	}

	// --- Resource Base ---
	private void GenerateResourceBase()
	{
		int targetExp = GetExpTargetForLevel(npcConfig.ExpLevel);
		int currentExp = CountPlacedBuildingXp();

		int[] resourceBuildingIds = GetResourceBuildingIds();
		int resourceLevel = npcConfig.ResourceBaseLevel ?? Math.Max(1, npcConfig.HQLevel);

		foreach (int id in resourceBuildingIds)
		{
			int lvl = Math.Min(resourceLevel - 1, MaxLevelForHQ(id, npcConfig.HQLevel));
			int xp = GetXpGain(id, lvl);
			if (currentExp + xp <= targetExp)
			{
				PlaceBuilding(id, lvl);
				currentExp += xp;
			}
		}

		int[] defenseIds = GetDefenseBuildingIds();
		FillWithBudget(defenseIds, targetExp, ref currentExp);

		int[] storageIds = GetStorageBuildingIds();
		foreach (int id in storageIds)
		{
			int lvl = MaxLevelForHQ(id, npcConfig.HQLevel);
			int xp = GetXpGain(id, lvl);
			if (currentExp + xp <= targetExp)
			{
				PlaceBuilding(id, lvl);
				currentExp += xp;
			}
		}

		Logger.WriteDebug($"[ResourceBase] Total XP: {currentExp}/{targetExp}");
	}

	private int[] GetResourceBuildingIds()
	{
		if (npcConfig.ResourceBaseType == ResourceType.Wood)
			return new int[] { 1000001, 1000002 };
		if (npcConfig.ResourceBaseType == ResourceType.Stone)
			return new int[] { 1000001, 1000003 };
		if (npcConfig.ResourceBaseType == ResourceType.Metal)
			return new int[] { 1000001, 1000004 };
		return new int[] { 1000001, 1000002, 1000003, 1000004 };
	}

	// --- Gearheart Base ---
	private void GenerateGearheartBase()
	{
		int targetExp = GetExpTargetForLevel(npcConfig.ExpLevel);
		int currentExp = CountPlacedBuildingXp();

		PlaceBuilding(1000054, 0);
		PlaceBuilding(1000026, MaxLevelForHQ(1000026, npcConfig.HQLevel));

		int[] defenseIds = new int[] { 1000020, 1000021, 1000022, 1000023, 1000024, 1000025, 1000027, 1000029, 1000050 };
		FillWithBudget(defenseIds, targetExp, ref currentExp);

		Logger.WriteDebug($"[GearheartBase] Total XP: {currentExp}/{targetExp}");
	}

	// --- HammerMan Base ---
	private void GenerateHammerManBase()
	{
		int targetExp = GetExpTargetForLevel(npcConfig.ExpLevel);
		int currentExp = CountPlacedBuildingXp();

		PlaceBuilding(1000026, MaxLevelForHQ(1000026, npcConfig.HQLevel));

		int[] defenseIds = new int[] { 1000021, 1000022, 1000023, 1000024, 1000025, 1000027, 1000029, 1000050 };
		FillWithBudget(defenseIds, targetExp, ref currentExp);

		int[] wallIds = new int[] { 1000020 };
		FillWithBudget(wallIds, targetExp, ref currentExp);

		Logger.WriteDebug($"[HammerManBase] Total XP: {currentExp}/{targetExp}");
	}

	// --- DrT Base ---
	private void GenerateDrTBase()
	{
		int targetExp = GetExpTargetForLevel(npcConfig.ExpLevel);
		int currentExp = CountPlacedBuildingXp();

		PlaceBuilding(1000026, MaxLevelForHQ(1000026, npcConfig.HQLevel));

		int[] defenseIds = new int[] { 1000021, 1000022, 1000023, 1000024, 1000025, 1000027, 1000029, 1000050 };
		FillWithBudget(defenseIds, targetExp, ref currentExp);

		Logger.WriteDebug($"[DrTBase] Total XP: {currentExp}/{targetExp}");
	}

	private int CountPlacedBuildingXp()
	{
		int total = 0;
		for (int i = 0; i < generatedObjects.Count; i++)
		{
			int dataId = generatedObjects[i].Value<int>("data");
			int lvl = generatedObjects[i].Value<int>("lvl");
			total += GetXpGain(dataId, lvl);
		}
		return total;
	}

	// --- XP Budget Fill ---
	private void FillWithBudget(int[] buildingIds, int targetExp, ref int currentExp)
	{
		int maxAttempts = 200;
		int failCount = 0;

		while (currentExp < targetExp && failCount < maxAttempts)
		{
			int id = buildingIds[rand.Next(buildingIds.Length)];
			int lvl = MaxLevelForHQ(id, npcConfig.HQLevel);
			int xp = GetXpGain(id, lvl);

			if (xp <= 0)
			{
				failCount++;
				continue;
			}

			if (currentExp + xp > targetExp)
			{
				int lowerLvl = FindLevelForTargetXp(id, targetExp - currentExp);
				if (lowerLvl >= 0)
				{
					lvl = lowerLvl;
					xp = GetXpGain(id, lvl);
				}
				else
				{
					failCount++;
					continue;
				}
			}

			int w = GetSizeWidth(id);
			int h = GetSizeHeight(id);
			int[] pos = GetShapedAvailablePosition(w, h);
			if (pos != null)
			{
				AddObject(id, lvl, pos[0], pos[1]);
				OccupyPosition(pos[0], pos[1], w, h);
				currentExp += xp;
				failCount = 0;
			}
			else
			{
				failCount++;
			}
		}
	}

	private void PlaceBuilding(int globalId, int level)
	{
		int w = GetSizeWidth(globalId);
		int h = GetSizeHeight(globalId);
		int[] pos = GetShapedAvailablePosition(w, h);
		if (pos != null)
		{
			AddObject(globalId, level, pos[0], pos[1]);
			OccupyPosition(pos[0], pos[1], w, h);
		}
	}

	// --- Mines ---
	private void PlaceMines()
	{
		int baseCellCount = initialAvailableGridCount > 0 ? initialAvailableGridCount : AvailableGridCount();
		double totalDensity = npcConfig.MineDensity + npcConfig.BoomMineDensity + npcConfig.ShockMineDensity;
		if (totalDensity > 1.0)
		{
			Logger.WriteDebug($"[NpcBaseGenerator] Total mine density {totalDensity} > 1, skipping mine placement.");
			return;
		}

		int mineCount = (int)Math.Floor(baseCellCount * npcConfig.MineDensity);
		int boomCount = (int)Math.Floor(baseCellCount * npcConfig.BoomMineDensity);
		int shockCount = (int)Math.Floor(baseCellCount * npcConfig.ShockMineDensity);

		Logger.WriteDebug($"[NpcBaseGenerator] Placing mines: normal={mineCount} boom={boomCount} shock={shockCount} (base cells={baseCellCount})");

		PlaceMineGroup(12000000, mineCount);
		PlaceMineGroup(12000001, boomCount);
		PlaceMineGroup(12000002, shockCount);
	}

	private void PlaceMineGroup(int mineId, int count)
	{
		for (int i = 0; i < count; i++)
		{
			int[] pos = GetRandomAvailablePosition(1, 1);
			if (pos != null)
			{
				int lvl = MaxLevelForHQ(mineId, npcConfig.HQLevel);
				AddObject(mineId, lvl, pos[0], pos[1]);
				OccupyPosition(pos[0], pos[1], 1, 1);
			}
			else
			{
				break;
			}
		}
	}

	// --- JSON Output ---
	private string ClassifyAndBuildJson()
	{
		JObject result = new JObject
		{
			{ "blocking_mask", 0 },
			{ "buildings", new JArray() },
			{ "traps", new JArray() },
			{ "obstacles", new JArray() },
			{ "decos", new JArray() }
		};

		for (int i = 0; i < generatedObjects.Count; i++)
		{
			int dataId = generatedObjects[i].Value<int>("data");
			int prefix = dataId / 1000000;

			switch (prefix)
			{
				case 1:
					if (IsBuilding(dataId))
					{
						generatedObjects[i]["res_time"] = 0;
						((JArray)result["buildings"]).Add(generatedObjects[i]);
					}
					break;
				case 12:
					((JArray)result["traps"]).Add(generatedObjects[i]);
					break;
				case 8:
					((JArray)result["obstacles"]).Add(generatedObjects[i]);
					break;
				case 18:
					((JArray)result["decos"]).Add(generatedObjects[i]);
					break;
			}
		}

		return result.ToString();
	}

	// --- Helpers ---
	private void AddObject(int dataId, int level, int x, int y)
	{
		generatedObjects.Add(new JObject
		{
			{ "data", dataId },
			{ "lvl", level },
			{ "x", x },
			{ "y", y }
		});
	}

	private bool IsBuilding(int globalId)
	{
		if (globalId / 1000000 != 1) return false;
		var bld = CSVManager.Tables.GetWithGlobalID(globalId) as Buildings;
		return bld != null;
	}

	private bool CheckGridAvailable(int x, int y)
	{
		if (x < 0 || x >= grid.GetLength(1) || y < 0 || y >= grid.GetLength(0))
			return false;
		return grid[y, x] > 0 && grid[y, x] < 100;
	}

	private bool CheckPositionAvailable(int x, int y, int w, int h)
	{
		try
		{
			for (int i = y; i < y + h; i++)
				for (int j = x; j < x + w; j++)
					if (!CheckGridAvailable(j, i))
						return false;
			return true;
		}
		catch (IndexOutOfRangeException)
		{
			return false;
		}
	}

	private void OccupyPosition(int x, int y, int w, int h)
	{
		try
		{
			for (int i = y; i < y + h; i++)
				for (int j = x; j < x + w; j++)
					grid[i, j] = -1;
		}
		catch (IndexOutOfRangeException) { }
	}

	private int[] GetRandomAvailablePosition(int w, int h)
	{
		int attempts = 0;
		while (attempts < TRY_LIMIT)
		{
			int x = rand.Next(0, grid.GetLength(1));
			int y = rand.Next(0, grid.GetLength(0));
			if (CheckPositionAvailable(x, y, w, h))
				return new int[] { x, y };
			attempts++;
		}
		return null;
	}

	private int AvailableGridCount()
	{
		return CountAvailableCells(grid);
	}

	private static int CountAvailableCells(int[,] data)
	{
		int count = 0;
		for (int y = 0; y < data.GetLength(0); y++)
			for (int x = 0; x < data.GetLength(1); x++)
				if (data[y, x] > 0 && data[y, x] < 100)
					count++;
		return count;
	}

	public static int GetSizeWidth(int globalId)
	{
		if (globalId / 1000000 == 1)
			return ((Buildings)CSVManager.Tables.GetWithGlobalID(globalId)).Width[0];
		if (globalId / 1000000 == 12)
			return ((Traps)CSVManager.Tables.GetWithGlobalID(globalId)).Width[0];
		return 1;
	}

	public static int GetSizeHeight(int globalId)
	{
		if (globalId / 1000000 == 1)
			return ((Buildings)CSVManager.Tables.GetWithGlobalID(globalId)).Height[0];
		if (globalId / 1000000 == 12)
			return ((Traps)CSVManager.Tables.GetWithGlobalID(globalId)).Height[0];
		return 1;
	}

	public static int MaxLevelForHQ(int globalId, int hqLevel)
	{
		var bld = CSVManager.Tables.GetWithGlobalID(globalId);
		if (bld == null) return 0;

		int levelCount = bld.LevelCount;
		if (levelCount <= 1) return 0;

		int maxIdx = Math.Max(0, levelCount - 1);

		if (globalId / 1000000 == 1)
		{
			int[] townHall = ((Buildings)bld).TownHallLevel;
			for (int i = 0; i < townHall.Length && i < levelCount; i++)
			{
				if (townHall[i] > hqLevel)
				{
					maxIdx = Math.Max(0, i - 1);
					break;
				}
			}
			bool allZero = true;
			for (int i = 0; i < townHall.Length && i < levelCount; i++)
			{
				if (townHall[i] != 0) { allZero = false; break; }
			}
			if (allZero)
				maxIdx = Math.Min(maxIdx, Math.Max(0, hqLevel - 1));
		}
		else if (globalId / 1000000 == 12)
		{
			int[] upgradeLevel = ((Traps)bld).UpgradeHouseLevel;
			for (int i = 0; i < upgradeLevel.Length && i < levelCount; i++)
			{
				if (upgradeLevel[i] > hqLevel)
				{
					maxIdx = Math.Max(0, i - 1);
					break;
				}
			}
		}

		return Math.Min(maxIdx, levelCount - 1);
	}

	private int GetXpGain(int globalId, int level)
	{
		if (globalId / 1000000 == 1)
		{
			var bld = CSVManager.Tables.GetWithGlobalID(globalId) as Buildings;
			if (bld?.XpGain != null && level >= 0 && level < bld.XpGain.Length)
				return bld.XpGain[level];
		}
		return 0;
	}

	private int FindLevelForTargetXp(int globalId, int remainingXp)
	{
		if (globalId / 1000000 != 1) return -1;
		var bld = CSVManager.Tables.GetWithGlobalID(globalId) as Buildings;
		if (bld?.XpGain == null) return -1;

		int maxLvl = MaxLevelForHQ(globalId, npcConfig.HQLevel);
		for (int lvl = maxLvl; lvl >= 0; lvl--)
		{
			if (lvl < bld.XpGain.Length && bld.XpGain[lvl] <= remainingXp)
				return lvl;
		}
		return -1;
	}

	private int GetExpTargetForLevel(int expLevel)
	{
		int total = 0;
		for (int i = 1; i <= expLevel; i++)
		{
			var lvl = CSVManager.Tables.GetWithGlobalID(11000000 + i - 1) as ExperienceLevels;
			if (lvl != null)
				total += lvl.ExpPoints;
		}
		return total > 0 ? total : expLevel * 100;
	}

	private int[] GetDefenseBuildingIds()
	{
		return new int[] { 1000020, 1000021, 1000022, 1000023, 1000024, 1000025, 1000027, 1000029, 1000050 };
	}

	private int[] GetStorageBuildingIds()
	{
		return new int[] { 1000006, 1000007, 1000008, 1000009, 1000010 };
	}

	public static int[,] ReadCSV(string filename)
	{
		string[] lines = File.ReadAllLines(filename);
		int rows = lines.Length;
		int cols = lines[0].Split(',').Length;
		int[,] data = new int[rows, cols];
		for (int i = 0; i < rows; i++)
		{
			string[] parts = lines[i].Split(',');
			for (int j = 0; j < cols; j++)
			{
				data[i, j] = Convert.ToInt32(parts[j]);
			}
		}
		return data;
	}
}
