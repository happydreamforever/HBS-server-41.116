using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

internal class MegabaseEventInfoMessage : Message
{
	public MegabaseEventInfoMessage(Device client)
		: base(client)
	{
		Identifier = 24351;
	}

	internal override void Encode()
	{
		JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
		List<byte> payload = TestValueManager.ReadJToken(jObject["MegabaseEventInfoMessage_test"]);
		if (payload.Count > 0)
		{
			Data.AddRange(payload);
		}
		else
		{
			EncodeHiddenState();
		}
	}

	private void EncodeHiddenState()
	{
		// Client 30.125 always decodes three VInts before checking the state.
		Data.AddInt(0);
		Data.AddInt(0);
		Data.AddInt(0);
	}
}
