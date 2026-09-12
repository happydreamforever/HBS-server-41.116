using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

internal class SabotageCostMessage : Message
{
	public SabotageCostMessage(Device client)
		: base(client)
	{
		Identifier = 24377;
	}

	internal override void Encode()
	{
		JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
		Data.AddRange(TestValueManager.ReadJToken(jObject["SabotageCostMessage_test"]));
	}
}
