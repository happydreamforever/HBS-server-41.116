using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files.CSV_Logic;

namespace UCS.Logic.Manager;

public class BaseGeneratorManager
{
	private static Random rand;

	private int rowCount;

	private int colCount;

	private int[,] csvData;

	private JObject config;

	public static string weightRandom(JObject dic)
	{
		int num = 0;
		JObject jObject = new JObject();
		JArray jArray = new JArray { 0 };
		foreach (JProperty item in dic.Properties())
		{
			string name = item.Name;
			num += dic.Value<int>(name);
			jObject[name] = num;
			jArray.Add(num);
		}
		int num2 = rand.Next(0, jArray.Value<int>(jArray.Count - 1));
		int num3 = -1;
		for (int i = 0; i < jArray.Count - 1; i++)
		{
			if (num2 >= jArray.Value<int>(i) && num2 < jArray.Value<int>(i + 1))
			{
				num3 = jArray.Value<int>(i + 1);
				break;
			}
		}
		foreach (JProperty item2 in jObject.Properties())
		{
			string name2 = item2.Name;
			if (jObject.Value<int>(name2) == num3)
			{
				return name2;
			}
		}
		throw new BaseGeneratingException("在加权随机时随机出了寂寞。");
	}

	public BaseGeneratorManager(JObject config)
	{
		this.config = config;
	}

	public void ReadCSV(string filename)
	{
		string[] array = File.ReadAllLines(filename);
		rowCount = array.Length;
		colCount = array[0].Split(',').Length;
		csvData = new int[rowCount, colCount];
		for (int i = 0; i < rowCount; i++)
		{
			string[] array2 = array[i].Split(',');
			for (int j = 0; j < colCount; j++)
			{
				csvData[i, j] = Convert.ToInt32(array2[j]);
			}
		}
	}

	public bool checkPositionAvailable(int x, int y, int width, int height)
	{
		try
		{
			for (int i = y; i < y + height; i++)
			{
				for (int j = x; j < x + width; j++)
				{
					if (csvData[i, j] <= 0)
					{
						return false;
					}
				}
			}
			return true;
		}
		catch (IndexOutOfRangeException)
		{
			return false;
		}
	}

	public void occupyPosition(int x, int y, int width, int height)
	{
		try
		{
			for (int i = y; i < y + height; i++)
			{
				for (int j = x; j < x + width; j++)
				{
					csvData[i, j] = -1;
				}
			}
		}
		catch (IndexOutOfRangeException)
		{
			Logger.WriteDebug_BaseGenerator("在BaseGeneratorManager.occupyPosition出现IndexOutOfRangeException异常！");
		}
	}

	public static string checkGameObjectWhere(int global_id)
	{
		return (global_id / 1000000) switch
		{
			1 => "buildings", 
			12 => "traps", 
			8 => "obstacles", 
			18 => "decos", 
			_ => throw new Exception($"Unknown GameObject Id {global_id}"), 
		};
	}

	public static int getDefenseValue(int global_id, int level = 1)
	{
		int[] array = new int[5];
		if (global_id / 1000000 == 1)
		{
			array = ((Buildings)CSVManager.Tables.GetWithGlobalID(global_id)).DefenseValue;
		}
		else if (global_id / 1000000 == 12)
		{
			array = ((Traps)CSVManager.Tables.GetWithGlobalID(global_id)).DefenseValue;
		}
		try
		{
			return array[level - 1];
		}
		catch (IndexOutOfRangeException)
		{
			return array.Last();
		}
	}

	public static int getSizeData_width(int global_id)
	{
		int num = 0;
		if (global_id / 1000000 == 1)
		{
			return ((Buildings)CSVManager.Tables.GetWithGlobalID(global_id)).Width[0];
		}
		if (global_id / 1000000 == 12)
		{
			return ((Traps)CSVManager.Tables.GetWithGlobalID(global_id)).Width[0];
		}
		if (global_id / 1000000 == 8)
		{
			return ((Obstacles)CSVManager.Tables.GetWithGlobalID(global_id)).Width;
		}
		if (global_id / 1000000 == 18)
		{
			return ((Decos)CSVManager.Tables.GetWithGlobalID(global_id)).Width;
		}
		return 0;
	}

	public static int getSizeData_height(int global_id)
	{
		int num = 0;
		if (global_id / 1000000 == 1)
		{
			return ((Buildings)CSVManager.Tables.GetWithGlobalID(global_id)).Height[0];
		}
		if (global_id / 1000000 == 12)
		{
			return ((Traps)CSVManager.Tables.GetWithGlobalID(global_id)).Height[0];
		}
		if (global_id / 1000000 == 8)
		{
			return ((Obstacles)CSVManager.Tables.GetWithGlobalID(global_id)).Height;
		}
		if (global_id / 1000000 == 18)
		{
			return ((Decos)CSVManager.Tables.GetWithGlobalID(global_id)).Height;
		}
		return 0;
	}

	public JObject getSectorByName(int sector_name)
	{
		for (int i = 0; i < config.Value<JArray>("Sectors").Count; i++)
		{
			if (config["Sectors"][i].Value<int>("Name") == sector_name)
			{
				return (JObject)config["Sectors"][i];
			}
		}
		throw new Exception($"找不到sector {sector_name}");
	}

	public int getSectorIndexByName(int sector_name)
	{
		for (int i = 0; i < config.Value<JArray>("Sectors").Count; i++)
		{
			if (config["Sectors"][i].Value<int>("Name") == sector_name)
			{
				return i;
			}
		}
		throw new Exception($"找不到sector {sector_name}");
	}

	public static string Generate(string configJSON, int DefenseValueOverride = -1, string LayoutOverride = "", int random_seed = -1)
	{
		if (random_seed < 0)
		{
			random_seed = new Random().Next();
		}
		rand = new Random(random_seed);
		JObject jObject = JObject.Parse(configJSON);
		BaseGeneratorManager baseGeneratorManager = new BaseGeneratorManager(jObject);
		string text = jObject.Value<string>("LevelLayout");
		if (LayoutOverride != null && !LayoutOverride.Equals(""))
		{
			text = LayoutOverride;
		}
		baseGeneratorManager.ReadCSV("Config/maps/" + text + ".csv");
		int num = jObject.Value<int>("DefenseValue");
		if (DefenseValueOverride > 0)
		{
			num = DefenseValueOverride;
		}
		JObject jObject2 = new JObject
		{
			{
				"buildings",
				new JArray()
			},
			{
				"traps",
				new JArray()
			},
			{
				"obstacles",
				new JArray()
			},
			{
				"decos",
				new JArray()
			}
		};
		JObject jObject3 = new JObject();
		for (int i = 0; i < baseGeneratorManager.rowCount; i++)
		{
			for (int j = 0; j < baseGeneratorManager.colCount; j++)
			{
				if (baseGeneratorManager.csvData[i, j] <= 0)
				{
					continue;
				}
				JObject sectorByName = baseGeneratorManager.getSectorByName(baseGeneratorManager.csvData[i, j]);
				int sectorIndexByName = baseGeneratorManager.getSectorIndexByName(baseGeneratorManager.csvData[i, j]);
				JObject jObject4 = new JObject();
				for (int k = 0; k < ((JArray)sectorByName["GameObjects"]).Count; k++)
				{
					jObject4[k.ToString()] = sectorByName["GameObjects"][k].Value<int>("Weight");
				}
				int num2 = Convert.ToInt32(weightRandom(jObject4));
				JObject jObject5 = sectorByName["GameObjects"].Value<JObject>(num2);
				if (jObject5.Value<string>("Type") != null && jObject5.Value<string>("Type").Equals("empty"))
				{
					int width = jObject5.Value<int>("Width");
					int height = jObject5.Value<int>("Height");
					baseGeneratorManager.occupyPosition(j, i, width, height);
					Logger.WriteDebug_BaseGenerator($"添加 空白，坐标 x={j},y={i}");
					continue;
				}
				int num3 = jObject5.Value<int>("Id");
				string text2 = checkGameObjectWhere(num3);
				int num4 = jObject5.Value<int>("Level");
				if (num4 == 0)
				{
					num4 = 1;
				}
				int num5 = ((jObject5.Property("DefenseValueOverride") != null) ? jObject5.Value<int>("DefenseValueOverride") : getDefenseValue(num3));
				int num6 = jObject5.Value<int>("MaxCount");
				if (num6 == -1)
				{
					num6 = 999999;
				}
				if (num < num5)
				{
					continue;
				}
				if (jObject3.Value<int>($"sector={sectorIndexByName};GameObjectCount;index={num2}") >= num6)
				{
					Logger.WriteDebug_BaseGenerator($"{num3} 已达到最大数量，添加失败。");
					continue;
				}
				int sizeData_width = getSizeData_width(num3);
				int sizeData_height = getSizeData_height(num3);
				if (baseGeneratorManager.checkPositionAvailable(j, i, sizeData_width, sizeData_height))
				{
					baseGeneratorManager.occupyPosition(j, i, sizeData_width, sizeData_height);
					switch (num3)
					{
					case 1000013:
					{
						int num8 = 1;
						num8 = jObject5.Value<int>("StatueBonus");
						((JArray)jObject2[text2]).Add(new JObject
						{
							{ "//", "建筑血雕" },
							{ "data", 1000041 },
							{ "lvl", 0 },
							{ "x", j },
							{ "y", i },
							{
								"artifact",
								new JObject
								{
									{ "a", 5 },
									{ "b", num8 },
									{ "s", -1 }
								}
							}
						});
						break;
					}
					case 1000014:
					{
						int num7 = 1;
						num7 = jObject5.Value<int>("StatueBonus");
						((JArray)jObject2[text2]).Add(new JObject
						{
							{ "//", "建筑攻雕" },
							{ "data", 1000041 },
							{ "lvl", 0 },
							{ "x", j },
							{ "y", i },
							{
								"artifact",
								new JObject
								{
									{ "a", 7 },
									{ "b", num7 },
									{ "s", -1 }
								}
							}
						});
						break;
					}
					default:
						((JArray)jObject2[text2]).Add(new JObject
						{
							{ "data", num3 },
							{
								"lvl",
								num4 - 1
							},
							{ "x", j },
							{ "y", i }
						});
						break;
					}
					num -= num5;
					int num9 = jObject3.Value<int>($"sector={sectorIndexByName};GameObjectCount;index={num2}");
					jObject3[$"sector={sectorIndexByName};GameObjectCount;index={num2}"] = num9 + 1;
					Logger.WriteDebug_BaseGenerator($"添加 {num3} 到 {text2}, 坐标 x={j},y={i}, 剩余分数{num}.");
				}
			}
		}
		Logger.WriteDebug_BaseGenerator(jObject3.ToString());
		return jObject2.ToString();
	}
}
