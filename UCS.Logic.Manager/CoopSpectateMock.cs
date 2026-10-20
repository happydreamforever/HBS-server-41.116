using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers;
using UCS.Helpers.List;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Packets;

namespace UCS.Logic.Manager;

// Solo-test mock attacker (spectateMock in Config/server.properties). With
// the flag on, the server itself plays a fake attacker on EVERY coop base of
// the tester's alliance: it opens a normal spectate session per base
// (under-attack marker + 24165/24166 broadcasts), then per-base script
// threads deploy four small rifleman boats once, then advance the clock
// for a 30-second battle through the REAL CoopSpectateManager pipeline. The tester's client
// taps Spectate on ANY base and watches — the spectator side cannot tell a
// mock from a live attacker.
//
// Why every base instead of just the first: the client's Spectate gate reads
// the tapped tile's base id (CoopMapScreen::openContextMenu ->
// CoopState::getCoopBase, a BaseId SEARCH, libg 0x284b51) and one marked base
// is indistinguishable from any other on the op map — three live tests in a
// row tapped the wrong tile. Marking every base removes the guesswork.
//
// Flag off (default) nothing runs; the flag is read at client-up and needs a
// server restart after editing server.properties (AppSettings is a
// startup-loaded dictionary). A real AttackCoopBase on a base supersedes that
// base's mock session through CreateSession's normal one-per-base law, so
// mock mode and real play never fight each other.
internal static class CoopSpectateMock
{
	// Mock battle clock: 60 subticks = 1s of battle time, matching the real
	// client's subtick grid. Commands and later clock-only updates arrive
	// every 2s, advancing 120 subticks per update.
	private const int SubticksPerSecond = 60;
	private const int CommandIntervalMs = 2000;
	private const int SubticksPerCommand = SubticksPerSecond * CommandIntervalMs / 1000;

	private const int MockShipGid = 28000000;
	private const int MockUnitGid = 4000000; // riflemen: zero deployment energy
	internal const int MockBoatCount = 4;
	internal const int BattleDurationSubticks = 30 * SubticksPerSecond;

	private static readonly object Lock = new object();
	private static readonly List<CoopSpectateManager.LiveSession> Sessions =
		new List<CoopSpectateManager.LiveSession>();

	// Called from ExecuteCommandsMessage's first-processed block (the client
	// is up and its home is loaded — the same hook RestateHammermanEvent
	// uses). Starts the mock when the flag is on and no sessions exist for
	// this alliance yet; stops them when the flag was switched off.
	internal static void OnClientUp(Device device)
	{
		bool enabled = Utils.ParseConfigString("spectateMock", "false").Equals("true", StringComparison.OrdinalIgnoreCase);
		if (!enabled)
		{
			Stop("flag off");
			return;
		}
		ClientAvatar avatar = device?.Player?.Avatar;
		if (avatar == null || avatar.AllianceId == 0L)
		{
			return;
		}
		lock (Lock)
		{
			Sessions.RemoveAll(session => !CoopSpectateManager.IsActive(session));
			Alliance alliance = AllianceManager.Get(avatar.AllianceId);
			CoopMissionState mission = alliance?.CoopMission;
			bool activeMission = mission?.Bases != null && mission.MissionId > 0;
			// Replacing/removing an operation retires its old workers and markers.
			foreach (CoopSpectateManager.LiveSession stale in Sessions.Where(session =>
				session.AllianceId == avatar.AllianceId &&
				(!activeMission || !mission.Bases.Contains(session.CoopBase))).ToList())
			{
				Sessions.Remove(stale);
				CoopSpectateManager.CloseSession(stale, "operation replaced");
			}
			if (!activeMission || mission.Bases.Count == 0)
			{
				Logger.Write("[CoopSpectateMock] flag on but the alliance has no coop bases - nothing to mock");
				return;
			}
			if (Sessions.Any(session => session.AllianceId == avatar.AllianceId)) return;
			int cap = Math.Min(mission.Bases.Count, CoopMissionCatalog.GetBaseCount(mission.MissionId));
			int started = 0;
			foreach (CoopBase coopBase in mission.Bases.Take(cap))
			{
				if (coopBase == null) continue;
				CoopSpectateManager.LiveSession session = CreateMockSession(alliance, coopBase, avatar, device);
				if (session == null) continue; // a real attacker already owns this base
				Sessions.Add(session);
				Thread worker = new Thread(RunScript) { IsBackground = true, Name = "CoopSpectateMock" };
				worker.Start(session);
				started++;
			}
			Logger.Write($"[CoopSpectateMock] mock attacker started on {started} base(s) " +
				"(tap a marked coop base on the op map and press Spectate)");
		}
	}

	private static CoopSpectateManager.LiveSession CreateMockSession(Alliance alliance, CoopBase coopBase,
		ClientAvatar avatar, Device device)
	{
		CoopReplayManager.Recording recording = CreateRecording(alliance, coopBase, avatar,
			device.Player.homeBaseManager?.jsonObject?["buildings"] as JArray);
		if (!TryGetDeployPoint(recording.BaseLevelFile, out _, out _))
		{
			Logger.WriteError("[CoopSpectateMock] no validated landing point for " + recording.BaseLevelFile);
			return null;
		}
		return CoopSpectateManager.CreateSession(
			alliance.AllianceId, coopBase.BaseId, coopBase, recording, null, "MockAttacker", replaceExisting: false);
	}

	// Keep the operation's layout AND terrain together. Only the test army is
	// synthetic; changing it never changes the tester's live avatar or save.
	internal static CoopReplayManager.Recording CreateRecording(Alliance alliance, CoopBase coopBase,
		ClientAvatar avatar, JArray homeBuildings)
	{
		JObject attacker = CoopReplayManager.BuildAttackerJson(avatar, homeBuildings);
		JArray units = new JArray();
		JArray boats = new JArray();
		for (int boat = 0; boat < 8; boat++)
		{
			units.Add(new JObject { ["id"] = MockUnitGid, ["cnt"] = boat < MockBoatCount ? 2 : 0 });
			boats.Add(new JObject { ["id"] = MockShipGid, ["cnt"] = 0 });
		}
		attacker["units"] = units;
		attacker["landing_boat_levels"] = boats;
		attacker["unit_upgrades"] = new JArray(new JObject { ["id"] = MockUnitGid, ["cnt"] = 0 });
		attacker["hero"] = 0;
		attacker["spell_upgrades"] = new JArray();
		attacker["hero_ability_upgrades"] = new JArray();
		attacker["hero_selected_ability"] = new JArray();
		attacker["artifact_bonuses"] = new JArray();
		return new CoopReplayManager.Recording
		{
			AllianceId = alliance.AllianceId,
			MissionId = alliance.CoopMission?.MissionId ?? -1,
			BaseId = coopBase.BaseId,
			TileIndex = coopBase.TileIndex,
			BaseName = coopBase.Name ?? "",
			LevelJson = string.IsNullOrEmpty(coopBase.LevelJson) ? CoopMissionCatalog.GetLevelJson(coopBase) : coopBase.LevelJson,
			BaseLevelFile = CoopReplayManager.ResolveReplayBaseLevel(CoopMissionCatalog.GetBaseLevelFile(coopBase)),
			AttackerJson = attacker,
			AttackerScore = avatar.m_vScore,
			AttackerTownHall = avatar.HQLevel
		};
	}

	// Landing-strip centers from the client's actual .level logic layers,
	// after LogicEditorMap's min-active-tile-minus-four origin adjustment.
	// scripts/terrain_probe.py and native_command_probe.py verify these with
	// native isValidAttackPos and DeployLandingShipCommand::execute.
	internal static bool TryGetDeployPoint(string terrain, out int x, out int y)
	{
		int tileX, tileY;
		switch (terrain)
		{
			case "layout/harbor.level": tileX = 56; tileY = 89; break;
			case "layout/factory.level": tileX = 83; tileY = 56; break;
			case "layout/playerbase.level": tileX = 27; tileY = 63; break;
			default: x = y = 0; return false;
		}
		x = (tileX << 9) + 256;
		y = (tileY << 9) + 256;
		return true;
	}

	// Replay mode treats execute()==0 as replayFailed. Duplicate boat deploys,
	// an absent hero, or unaffordable spells are failures, not harmless no-ops.
	// Deploy each populated boat once; empty updates keep playback moving.
	internal static void StreamScriptStep(CoopSpectateManager.LiveSession session, int step)
	{
		if (step < 0) throw new ArgumentOutOfRangeException(nameof(step));
		if (!CoopSpectateManager.IsActive(session)) return;
		int tick = checked((step + 1) * SubticksPerCommand);
		if (tick >= BattleDurationSubticks)
		{
			CoopSpectateManager.FinishSession(session, BattleDurationSubticks, "30-second mock battle ended");
		}
		else if (step < MockBoatCount)
		{
			if (!TryGetDeployPoint(session.Recording.BaseLevelFile, out int x, out int y)) return;
			CoopSpectateManager.StreamCommand(session, tick, 605, Deploy(x, y, MockShipGid, step, tick));
		}
		else
		{
			CoopSpectateManager.AdvanceSession(session, tick);
		}
	}

	private static void RunScript(object state)
	{
		CoopSpectateManager.LiveSession session = (CoopSpectateManager.LiveSession)state;
		// Start on the first spectator, so opening the operation map slowly
		// cannot consume the entire test battle before anyone can watch it.
		while (!CoopSpectateManager.HasSpectators(session))
		{
			if (!CoopSpectateManager.IsActive(session)) return;
			Thread.Sleep(100);
		}
		int step = 0;
		while (true)
		{
			Thread.Sleep(CommandIntervalMs);
			lock (Lock)
			{
				if (!Sessions.Contains(session) || !CoopSpectateManager.IsActive(session))
				{
					Sessions.Remove(session);
					return;
				}
			}
			try
			{
				StreamScriptStep(session, step++);
			}
			catch (Exception ex)
			{
				Logger.WriteError($"[CoopSpectateMock] script error: {ex.Message}");
			}
		}
	}

	// Stops every mock session and clears the under-attack markers. Safe to
	// call any time (flag-off path calls it every client-up).
	internal static void Stop(string why)
	{
		List<CoopSpectateManager.LiveSession> stale;
		lock (Lock)
		{
			if (Sessions.Count == 0)
			{
				return;
			}
			stale = Sessions.ToList();
			Sessions.Clear();
		}
		foreach (CoopSpectateManager.LiveSession session in stale)
		{
			CoopSpectateManager.CloseSession(session, "mock stopped (" + why + ")");
		}
	}

	// Big-endian 605 payload; the command type is added by the packet encoder.
	private static byte[] Deploy(int x, int y, int shipGid, int boatIndex, int subTick)
	{
		List<byte> writer = new List<byte>();
		writer.AddInt(x);
		writer.AddInt(y);
		writer.AddInt(shipGid);
		writer.AddInt(boatIndex);
		writer.AddInt(subTick);
		return writer.ToArray();
	}
}
