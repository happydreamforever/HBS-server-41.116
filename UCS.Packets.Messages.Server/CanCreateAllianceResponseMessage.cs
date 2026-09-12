using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

internal class CanCreateAllianceResponseMessage : Message
{
	public CanCreateAllianceResponseMessage(Device client)
		: base(client)
	{
		Identifier = 24356;
	}

	internal override void Encode()
	{
		JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
		Data.AddRange(TestValueManager.ReadJToken(jObject["CanCreateAllianceResponseMessage_test"]));
	}
}
