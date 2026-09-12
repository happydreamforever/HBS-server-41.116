using System;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UCS.Core;

namespace UCS.Logic.Manager;

public static class HBCheatManager
{
	public static readonly string[] LAYOUT_NAMES = new string[15]
	{
		"playerbase", "playerbase_rushmore", "playerbase_dieselpunk", "playerbase_liberty", "enemybase", "small_a", "small_b", "mainland_a", "mainland_b", "med_a",
		"factory", "harbor", "octobase", "turtlebase", "warship"
	};

	internal static void CheatWithID(this Level player_level, long CheatID)
	{
		Logger.WriteDebug($"玩家正在Cheating with ID {CheatID}");
		long num = CheatID - 1000000;
		if ((ulong)num <= 20uL)
		{
			switch (num)
			{
			case 0L:
				Console.WriteLine("正如所说的那样，命令被执行了。");
				Console.WriteLine("但是，这条消息只能在控制台看到。");
				break;
			case 1L:
			{
				string json = File.ReadAllText("Gamefiles/level/empty.json");
				JObject jsonObject = JObject.Parse(json);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 2L:
			{
				string json = File.ReadAllText("Gamefiles/starting_home_official.json");
				JObject jsonObject = JObject.Parse(json);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 3L:
			{
				string json = File.ReadAllText("Gamefiles/starting_home.json");
				JObject jsonObject = JObject.Parse(json);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				break;
			}
			case 4L:
			{
				JObject jsonObject = player_level.Avatar.homeBaseManager.jsonObject;
				JArray jArray = (JArray)jsonObject["buildings"];
				JObject item = new JObject
				{
					{ "data", 1000041 },
					{ "lvl", 0 },
					{ "x", 25 },
					{ "y", 25 },
					{
						"artifact",
						new JObject
						{
							{ "a", 5 },
							{ "b", 500 },
							{ "s", -1 }
						}
					}
				};
				jArray.Add(item);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 5L:
			{
				JObject jsonObject = player_level.Avatar.homeBaseManager.jsonObject;
				JArray jArray = (JArray)jsonObject["buildings"];
				JObject item = new JObject
				{
					{ "data", 1000041 },
					{ "lvl", 0 },
					{ "x", 25 },
					{ "y", 25 },
					{
						"artifact",
						new JObject
						{
							{ "a", 5 },
							{ "b", 100 },
							{ "s", -1 }
						}
					}
				};
				jArray.Add(item);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 6L:
			{
				JObject jsonObject = player_level.Avatar.homeBaseManager.jsonObject;
				JArray jArray = (JArray)jsonObject["buildings"];
				JObject item = new JObject
				{
					{ "data", 1000041 },
					{ "lvl", 0 },
					{ "x", 25 },
					{ "y", 25 },
					{
						"artifact",
						new JObject
						{
							{ "a", 5 },
							{ "b", 20 },
							{ "s", -1 }
						}
					}
				};
				jArray.Add(item);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 7L:
			{
				JObject jsonObject = player_level.Avatar.homeBaseManager.jsonObject;
				JArray jArray = (JArray)jsonObject["buildings"];
				JObject item = new JObject
				{
					{ "data", 1000041 },
					{ "lvl", 0 },
					{ "x", 25 },
					{ "y", 25 },
					{
						"artifact",
						new JObject
						{
							{ "a", 7 },
							{ "b", 250 },
							{ "s", -1 }
						}
					}
				};
				jArray.Add(item);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 8L:
			{
				JObject jsonObject = player_level.Avatar.homeBaseManager.jsonObject;
				JArray jArray = (JArray)jsonObject["buildings"];
				JObject item = new JObject
				{
					{ "data", 1000041 },
					{ "lvl", 0 },
					{ "x", 25 },
					{ "y", 25 },
					{
						"artifact",
						new JObject
						{
							{ "a", 7 },
							{ "b", 50 },
							{ "s", -1 }
						}
					}
				};
				jArray.Add(item);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 9L:
			{
				JObject jsonObject = player_level.Avatar.homeBaseManager.jsonObject;
				JArray jArray = (JArray)jsonObject["buildings"];
				JObject item = new JObject
				{
					{ "data", 1000041 },
					{ "lvl", 0 },
					{ "x", 25 },
					{ "y", 25 },
					{
						"artifact",
						new JObject
						{
							{ "a", 7 },
							{ "b", 10 },
							{ "s", -1 }
						}
					}
				};
				jArray.Add(item);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 10L:
			{
				string json = File.ReadAllText("Gamefiles/starting_home_official_8boats.json");
				JObject jsonObject = JObject.Parse(json);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 11L:
				{
					string json = File.ReadAllText("Gamefiles/starting_home.json");
					File.WriteAllText("Gamefiles/level/save/base1.json", json);
					PlayerSaveMysqlMirror.SaveJsonFile("Gamefiles/level/save/base1.json", json);
					break;
				}
			case 12L:
			{
				string json = File.ReadAllText("Gamefiles/level/save/base1.json");
				JObject jsonObject = JObject.Parse(json);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 13L:
				{
					string json = File.ReadAllText("Gamefiles/starting_home.json");
					File.WriteAllText("Gamefiles/level/save/base2.json", json);
					PlayerSaveMysqlMirror.SaveJsonFile("Gamefiles/level/save/base2.json", json);
					break;
				}
			case 14L:
			{
				string json = File.ReadAllText("Gamefiles/level/save/base2.json");
				JObject jsonObject = JObject.Parse(json);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 15L:
				{
					string json = File.ReadAllText("Gamefiles/starting_home.json");
					File.WriteAllText("Gamefiles/level/save/base3.json", json);
					PlayerSaveMysqlMirror.SaveJsonFile("Gamefiles/level/save/base3.json", json);
					break;
				}
			case 16L:
			{
				string json = File.ReadAllText("Gamefiles/level/save/base3.json");
				JObject jsonObject = JObject.Parse(json);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 17L:
				{
					string json = File.ReadAllText("Gamefiles/starting_home.json");
					File.WriteAllText("Gamefiles/level/save/base4.json", json);
					PlayerSaveMysqlMirror.SaveJsonFile("Gamefiles/level/save/base4.json", json);
					break;
				}
			case 18L:
			{
				string json = File.ReadAllText("Gamefiles/level/save/base4.json");
				JObject jsonObject = JObject.Parse(json);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			case 19L:
				{
					string json = File.ReadAllText("Gamefiles/starting_home.json");
					File.WriteAllText("Gamefiles/level/save/base5.json", json);
					PlayerSaveMysqlMirror.SaveJsonFile("Gamefiles/level/save/base5.json", json);
					break;
				}
			case 20L:
			{
				string json = File.ReadAllText("Gamefiles/level/save/base5.json");
				JObject jsonObject = JObject.Parse(json);
				player_level.Avatar.homeBaseManager.jsonObject = jsonObject;
				player_level.Avatar.homeBaseManager.ProcessAndSave();
				break;
			}
			}
		}
	}

	internal static string[] CheatWithString(this Level player_level, string CommandString)
	{
		string pattern = "\\s+";
		string replacement = " ";
		Regex regex = new Regex(pattern);
		CommandString = regex.Replace(CommandString, replacement);
		string[] result = CommandString.Split(' ');
		Console.WriteLine("Now cheating with string '" + CommandString + "'");
		JObject jsonObject = player_level.Avatar.homeBaseManager.jsonObject;
		return result;
	}
}
