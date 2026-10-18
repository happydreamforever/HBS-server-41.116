using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Packets.Commands.Server;

namespace UCS.Packets.Messages.Server;

// Server-side sabotage push for testing. Holds the full success sequence a
// sabotage needs on the wire, shared by two entry points:
//   * SabotageMessage.Process - the real flow (the client pressed the
//     button and sent 14311);
//   * CheatSabotage - the cheat hooks (WebAPI GET /api/sabotage and the
//     /sabotage chat command), which can heal a drained base first so the
//     same base can be sabotaged over and over.
// The effect command rides ForceExecute=true on purpose: the client sits in
// a coop-base VISIT state while sabotaging - exactly the state where an
// unforced 24111 parks in the MessageManager buffer that only drains at the
// end of a loading transition (the explore-freeze law). Parked, the
// sabotage effect would never apply and the defense would never blow up.
internal static class CoopSabotagePush
{
	private static readonly Random SeedRandom = new Random();

	// Order matters (see SabotageMessage): refreshed base card, updated
	// intel, the next (escalated) sabotage cost, the effect command, and
	// only then 24314 with a code >= 6 - the only thing that clears the
	// sabotage-pending flag the confirm popup sets. The caller sends 24314.
	internal static void SendSuccessSequence(Device device, Alliance alliance, CoopBase coopBase)
	{
		new CoopBaseStatusMessage(device)
		{
			CoopBase = coopBase
		}.Send();
		new IntelMessage(device).Send();
		new SabotageCostMessage(device)
		{
			SabotageCost = CoopMissionCatalog.GetSabotageCost(alliance.CoopMission)
		}.Send();
		// Command 9 LogicSabotageCommand decodes two ints: int1 must equal
		// the viewed level's coop tile index (makeSabotage requires
		// [cmd+0xc] == [level+0xd0], set by the NpcDataMessage of the
		// scout), int2 seeds the client-side Random that picks which
		// defense gets destroyed. The tile only matches while the client is
		// VIEWING that base - fired while the player sits on the home map
		// the command silently drops client-side.
		new AvailableServerCommandMessage(device)
		{
			ForceExecute = true,
			server_command = new SabotageCommand(device)
			{
				DataId = coopBase.TileIndex,
				UnknownInt = SeedRandom.Next()
			}
		}.Send();
	}

	// One cheat sabotage: optionally heal the target base first (State 2
	// from earlier tests is what answers NothingLeft), then run the fully
	// validated real registration - role and intel gates, bookkeeping,
	// alliance save - and push the sequence. baseIndex <= 0 picks the
	// alliance's first alive base. Returns a human-readable outcome.
	internal static string CheatSabotage(Device device, int baseIndex, bool heal)
	{
		ClientAvatar avatar = device.Player.Avatar;
		long allianceId = avatar.AllianceId;
		if (baseIndex <= 0)
		{
			baseIndex = FirstAliveBase(allianceId);
		}
		if (heal && AllianceManager.HealCoopBase(allianceId, baseIndex, out Alliance _, out CoopBase healed))
		{
			Logger.Write($"[SabotageCheat] player {avatar.UserID}: healed base {baseIndex} " +
				$"({healed.RemainingDefenses} defenses, {healed.RemainingHpPercent}% hp) for another round.");
		}
		int result = AllianceManager.TryRegisterCoopSabotage(allianceId, avatar.UserID, baseIndex, out Alliance alliance, out CoopBase coopBase);
		if (result != CoopSabotageResult.Success)
		{
			new SabotageResultMessage(device) { Result = result }.Send();
			Logger.Write($"[SabotageCheat] player {avatar.UserID}: base {baseIndex} refused: {ResultName(result)}.");
			return $"refused: {ResultName(result)} (base {baseIndex})";
		}
		SendSuccessSequence(device, alliance, coopBase);
		new SabotageResultMessage(device) { Result = result }.Send();
		Logger.Write($"[SabotageCheat] player {avatar.UserID}: sabotage pushed for base {coopBase.TileIndex} " +
			$"({coopBase.RemainingDefenses} defenses left, intel {alliance.Intel}).");
		return $"sabotage pushed for base {coopBase.TileIndex} - view the base on the client to see the effect";
	}

	// The default cheat target: the first base of the operation that can
	// still be sabotaged, else the first base at all (the caller usually
	// passes heal=true, which re-arms it anyway).
	private static int FirstAliveBase(long allianceId)
	{
		Alliance alliance = AllianceManager.Get(allianceId);
		CoopMissionState mission = alliance?.CoopMission;
		if (mission?.Bases != null)
		{
			foreach (CoopBase b in mission.Bases)
			{
				if (b.State != 2 && b.RemainingDefenses > 0)
				{
					return b.BaseId;
				}
			}
			if (mission.Bases.Count > 0)
			{
				return mission.Bases[0].BaseId;
			}
		}
		return 2;
	}

	internal static string ResultName(int result)
	{
		return result switch
		{
			CoopSabotageResult.NotEnoughIntel => "not enough intel",
			CoopSabotageResult.BaseUnderAttack => "base under attack",
			CoopSabotageResult.BaseTimeOver => "no operation",
			CoopSabotageResult.NoPermission => "no permission (need role 2/3/4)",
			CoopSabotageResult.NoLongerInAlliance => "not in an alliance",
			CoopSabotageResult.NothingLeft => "nothing left to sabotage (pass heal=1)",
			_ => "code " + result
		};
	}
}
