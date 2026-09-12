using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;

namespace UCS.Logic.Manager;

public class StartingHomeManager
{
	private static StartingHomeManager instance;

	private JObject jsonObject;

	public static StartingHomeManager Instance
	{
		get
		{
			if (instance == null)
			{
				instance = new StartingHomeManager();
			}
			return instance;
		}
	}

	private StartingHomeManager()
	{
		string json = File.ReadAllText("Gamefiles/starting_home.json");
		jsonObject = JObject.Parse(json);
	}

	public JObject GetJsonObject()
	{
		return jsonObject.DeepClone() as JObject;
	}

	public void UpdateJsonObject(JObject updatedObject)
	{
		jsonObject = updatedObject;
	}

	public void SaveJsonObjectToFile()
	{
		JArray jArray = (JArray)jsonObject["buildings"];
		JArray jArray2 = (JArray)jsonObject["obstacles"];
		JArray jArray3 = new JArray();
		JArray jArray4 = new JArray();
		for (int i = 0; i < jArray2.Count; i++)
		{
			if (!jArray2[i].Value<bool>("hb_del"))
			{
				jArray4.Add(jArray2[i]);
			}
		}
		for (int j = 0; j < jArray.Count; j++)
		{
			int num = jArray[j].Value<int>("data");
			if (num == 1000102)
			{
				jArray[j]["lvl"] = 0;
			}
			if (num > 1000170 && num < 1000180)
			{
				int num2 = num switch
				{
					1000171 => 8000000, 
					1000172 => 8000001, 
					1000173 => 8000002, 
					1000174 => 8000003, 
					1000175 => 8000006, 
					1000176 => 8000007, 
					1000177 => 8000008, 
					1000178 => 8000004, 
					1000179 => 8000005, 
					_ => 8000000, 
				};
				jArray4.Add(new JObject
				{
					{ "data", num2 },
					{
						"x",
						jArray[j].Value<int>("x")
					},
					{
						"y",
						jArray[j].Value<int>("y")
					}
				});
			}
			if (num != 1000150 && !jArray[j].Value<bool>("hb_del") && (num <= 1000170 || num >= 1000180))
			{
				jArray3.Add(jArray[j]);
			}
		}
		jsonObject["buildings"] = jArray3;
		jsonObject["obstacles"] = jArray4;
			jsonObject["hbLastSave"] = TimeManager.getLocalTimeStamp();
			string contents = jsonObject.ToString();
			File.WriteAllText("Gamefiles/starting_home.json", contents);
			PlayerSaveMysqlMirror.SaveJsonFile("Gamefiles/starting_home.json", contents);
		}
	}
