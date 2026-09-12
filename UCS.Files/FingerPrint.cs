using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UCS.Files;

internal class FingerPrint
{
	public List<GameFile> files { get; set; }

	public string sha { get; set; }

	public string version { get; set; }

	public FingerPrint()
	{
		files = new List<GameFile>();
		if (File.Exists("Gamefiles/fingerprint.json"))
		{
			LoadFromJson(File.ReadAllText("Gamefiles/fingerprint.json"));
		}
	}

	public void LoadFromJson(string jsonString)
	{
		JObject jObject = JObject.Parse(jsonString);
		JArray jArray = (JArray)jObject["files"];
		foreach (JObject item in jArray)
		{
			GameFile gameFile = new GameFile();
			gameFile.Load(item);
			files.Add(gameFile);
		}
		sha = jObject["sha"].ToObject<string>();
		version = jObject["version"].ToObject<string>();
	}

	public string SaveToJson()
	{
		JObject jObject = new JObject();
		JArray jArray = new JArray();
		foreach (GameFile file in files)
		{
			JObject jObject2 = new JObject();
			file.SaveToJson(jObject2);
			jArray.Add(jObject2);
		}
		jObject.Add("files", jArray);
		jObject.Add("sha", sha);
		jObject.Add("version", version);
		return JsonConvert.SerializeObject(jObject).Replace("/", "\\/");
	}
}
