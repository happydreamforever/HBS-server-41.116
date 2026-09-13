using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

internal class MegabaseEventInfoMessage : Message
{
	private const long HammermanTestPlayerId = 100026L;

	public MegabaseEventInfoMessage(Device client)
		: base(client)
	{
		Identifier = 24351;
	}

	internal override void Encode()
	{
		// kkk has region 10 explored, so its megabase map node is constructed as
		// soon as the map opens. Do not feed that node the unrelated active test
		// state while this account is running the Hammerman defence event.
		if (Device?.Player?.Avatar?.UserID == HammermanTestPlayerId)
		{
			EncodeHiddenState();
			Logger.WriteDebug("Hammerman Strikes Back: disabled the unrelated active Mega Crab state for player 100026.");
			return;
		}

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
