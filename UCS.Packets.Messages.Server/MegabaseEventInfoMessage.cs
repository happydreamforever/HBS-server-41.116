using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

internal class MegabaseEventInfoMessage : Message
{
	// Energy model the popup renders: each attack costs EnergyPerAttack points
	// and the pool regains EnergyRegenPerHour points per hour, so the attacks
	// row shows Energy/EnergyPerAttack out of EnergyMax/EnergyPerAttack
	// (MegabaseManager::getAttacks/getMaxAttacks divide by EnergyPerAttack and
	// treat 0 as "no attacks").
	internal const int EnergyMax = 200;
	internal const int EnergyRegenPerHour = 5;
	internal const int EnergyPerAttack = 5;

	// The client computes every countdown locally from the receive timestamp
	// (getSecondsUntilStateChange / getSecondsUntilAttacks); there is no later
	// refresh — a new 24351 arrives only at the next login.
	internal const int SecondsUntilStateChange = 86400;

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
			return;
		}

		// Wire layout from libg MegabaseEventInfoMessage::decode (0x31fb4e):
		// three big-endian ints always, six more only when state == 2 (the
		// value isStateActive at 0x281024 checks for). The popup's
		// "Stage <N> Rewards" header is the Level int, driven by the avatar's
		// persisted megabase progress; the "x / y" attacks row is the energy
		// pair divided by EnergyPerAttack, not the stage.
		int completedStages = Device.Player.Avatar.MegabaseCompletedStageCount;
		// A map without an explored megabase_event node cannot host the spawn:
		// state != 2 makes the client stop decoding after the first three ints
		// (0x31fb74: cmp #2; popne) and never report active, so the megabase
		// npc is never spawned into the missing node (live 10/15: fresh
		// account qqww/100031 died in spawnEventNpc at login; kkk/100026 with
		// region 22 explored was unaffected). It arms for real at the login
		// after the node's region gets explored.
		if (!Device.Player.Avatar.EnsurePlayerMapState().HasMegabaseEventNode())
		{
			Data.AddInt(0);                          // state: 0 = hidden
			Data.AddInt(0);                          // seconds until state change
			Data.AddInt(0);                          // eventIndex
			return;
		}
		Data.AddInt(2);                          // state: 2 = active (0 hidden, 1 teaser, 3 end result)
		Data.AddInt(SecondsUntilStateChange);    // seconds until state change, counted down client-side
		Data.AddInt(1);                          // eventIndex
		Data.AddInt(EnergyMax);                  // energy: full pool at login
		Data.AddInt(EnergyMax);                  // energyMax
		Data.AddInt(EnergyRegenPerHour);         // energy regen per hour
		Data.AddInt(completedStages + 1);        // level: the stage the player is on
		Data.AddInt(EnergyPerAttack);            // energy cost per attack
		Data.AddInt(completedStages);            // rewardLevel: stages already rewarded
	}
}
