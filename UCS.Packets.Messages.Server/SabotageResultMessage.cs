using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core.Network;
using UCS.Logic.Manager;
using UCS.Packets.Commands.Server;

namespace UCS.Packets.Messages.Server;

internal class SabotageResultMessage : Message
{
	public SabotageResultMessage(Device client)
		: base(client)
	{
		Identifier = 24314;
	}

	internal override void Encode()
	{
		JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
		Data.AddRange(TestValueManager.ReadJToken(jObject["SabotageResultMessage_test"]));
		new AvailableServerCommandMessage(Device)
		{
			server_command = new SabotageCommand(Device)
			{
				DataId = 1000022,
				UnknownInt = 0
			}
		}.Send();
	}
}
