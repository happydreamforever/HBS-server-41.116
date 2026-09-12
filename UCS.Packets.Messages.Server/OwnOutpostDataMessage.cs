using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;
using UCS.Logic.Enums;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

// Sent in response to GoToOutpostMessage / VisitOutpostMessage.
// Uses the same wire format as OwnHomeDataMessage (24101) but with the
// outpost's building JSON instead of the player's home base JSON.
// This lets the client manage the outpost (build, upgrade) in "home" mode.
internal class OwnOutpostDataMessage : Message
{
	internal string OutpostJson;

	public OwnOutpostDataMessage(Device client) : base(client)
	{
		Identifier = 24101;
	}

	internal override void Encode()
	{
		Device.Player.Avatar.CalculateAvatarExp();
		Device.Player.Avatar.refreshBoatUnitDisplay();
		Device.Player.Avatar.refreshResourceCapacity();
		Device.Player.Avatar.refreshTrapLevel();

		List<byte> list = new List<byte>();
		list.AddLong(DateTime.UtcNow.Ticks);
		list.AddString("layout/playerbase.level");
		list.AddCompressed(OutpostJson);

		Data.AddInt(0);
		Data.AddRange(list);
		Data.AddRange(Device.Player.Avatar.Encode);

		JObject cfg = JObject.Parse(File.ReadAllText("Config/test_values.json"));
		Data.AddInt(-1);
		Data.AddInt(348173896);
		Data.AddInt((int)TimeManager.getLocalTimeStamp());
		Data.AddRange(TestValueManager.ReadJToken(cfg["OwnHomeDataMessage_end"]));

		Device.PlayerState = State.LOGGED;
	}
}
