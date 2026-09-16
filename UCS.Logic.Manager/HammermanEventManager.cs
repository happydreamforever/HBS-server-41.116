using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;

namespace UCS.Logic.Manager;

// Hammerman Strikes Back -- the "Defend" event base.
//
// The defence is a canned replay: the server ships Lt. Hammerman's attack in
// Config/hammerman_replay.json and the 30.125 client plays it back against the
// player's own base, then builds the victory/defeat screen from its own battle
// log. Nothing about the outcome travels back over the wire (the client sends
// no AttackResultMessage for a defence -- only GoHomeMessage, and that arrives
// as it enters the battle), so the wave cannot be decided from the protocol.
//
// What the config carries instead is the stage ladder: one entry per wave with
// its own command list, its own end tick, and a "player_wins" flag saying
// whether that wave is one the player is expected to hold. The replay is
// deterministic, so the outcome really is fixed per wave -- which is how the
// live event behaves too (Hammerman's deployment is identical on every retry).
//
// A wave must also declare exactly the army its command list lands. The
// attacker avatar's "units" array is one slot per landing boat, and a boat that
// is never deployed has to carry cnt 0 -- that is how the captured replay marks
// its own two undeployed boats. A boat that is declared but never lands leaves
// the client with a unit that can never die, so the battle can never satisfy
// "all attacker units destroyed" and the replay aborts with "replay failed"
// instead of reaching the result screen. The same goes for "hero": the wave
// only carries it when its command list deploys it.
internal static class HammermanEventManager
{
	internal const string ReplayConfigPath = "Config/hammerman_replay.json";

	internal static bool ReplayConfigExists()
	{
		return File.Exists(ReplayConfigPath);
	}

	// Overlays the wave's command list, end tick and attacker army onto the
	// shared replay body and returns whether the wave is one the player is
	// expected to hold.
	//
	// The ladder entry is removed from the object either way: everything left in
	// it is sent straight to the client, and the client has no business seeing
	// the server's own bookkeeping.
	internal static bool ApplyStage(JObject replay, int stage)
	{
		JObject entry = FindStage(replay, stage);
		if (entry == null)
		{
			// No ladder (an older config) or a wave past the end of it: play the
			// shared body as-is and never clear the wave.
			replay.Remove("stages");
			Logger.WriteDebug($"Hammerman Strikes Back: no ladder entry for wave {stage}, playing the shared replay body.");
			return false;
		}

		if (entry["cmd"] is JArray commands)
		{
			replay["cmd"] = commands.DeepClone();
		}
		if (entry["end_tick"] != null)
		{
			replay["end_tick"] = entry.Value<int>("end_tick");
		}

		// Trim the attacker's declared army down to what this wave actually
		// lands. Without this the client would hold the undeployed boats' units
		// on the map forever and abort the replay instead of ending the battle.
		if (replay["attacker"] is JObject attacker)
		{
			if (entry["units"] is JArray units)
			{
				attacker["units"] = units.DeepClone();
			}

			JToken hero = entry["hero"];
			if (hero != null && hero.Type != JTokenType.Null)
			{
				attacker["hero"] = hero.DeepClone();
			}
			else
			{
				// The wave does not deploy a hero, so it must not declare one.
				attacker.Remove("hero");
			}
		}

		bool playerWins = entry.Value<bool?>("player_wins") ?? false;
		replay.Remove("stages");

		JArray landedUnits = replay["attacker"]?["units"] as JArray;
		int troops = 0;
		if (landedUnits != null)
		{
			foreach (JToken slot in landedUnits)
			{
				troops += slot.Value<int?>("cnt") ?? 0;
			}
		}

		Logger.WriteDebug($"Hammerman Strikes Back: wave {stage} -> \"{entry.Value<string>("note")}\" " +
			$"(commands={(replay["cmd"] as JArray)?.Count ?? 0}, end_tick={replay.Value<int?>("end_tick")}, " +
			$"boats={entry["deployed_boats"]?.ToString(Newtonsoft.Json.Formatting.None) ?? "?"}, " +
			$"troops={troops}, hero={(replay["attacker"]?["hero"] != null ? "yes" : "no")}, " +
			$"declared={(playerWins ? "held" : "lost")}).");
		return playerWins;
	}

	private static JObject FindStage(JObject replay, int stage)
	{
		if (!(replay["stages"] is JArray stages))
		{
			return null;
		}

		foreach (JToken candidate in stages)
		{
			if (candidate is JObject entry && entry.Value<int?>("stage") == stage)
			{
				return entry;
			}
		}
		return null;
	}
}
