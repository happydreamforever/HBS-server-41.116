using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UCS.Files;

internal class GameFile
{
	public string file { get; set; }

	public string sha { get; set; }

	public void Load(JObject jsonObject)
	{
		sha = jsonObject["sha"].ToObject<string>();
		file = jsonObject["file"].ToObject<string>();
	}

	public string SaveToJson(JObject fingerPrint)
	{
		fingerPrint.Add("sha", sha);
		fingerPrint.Add("file", file);
		return JsonConvert.SerializeObject(fingerPrint);
	}
}
