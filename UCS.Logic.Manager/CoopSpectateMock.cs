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
// threads stream synthetic battle commands (605 deploys, 604 spell, 606 hero
// ability) through the REAL CoopSpectateManager pipeline. The tester's client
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
	// client's subtick grid. The script fires one command every 2s and
	// advances 120 subticks per command.
	private const int SubticksPerSecond = 60;
	private const int CommandIntervalMs = 2000;
	private const int SubticksPerCommand = SubticksPerSecond * CommandIntervalMs / 1000;

	// CastSpell spell gid: the same default the replay recorder stamps into
	// extraSpell (26000003). If the client has no such spell unlocked the
	// command degrades to a no-op visual — harmless in a mock.
	private const int MockSpellGid = 26000003;

	// 605's third wire field is the LANDING SHIP's data gid, resolved through
	// the client's landing-ship table (ByteStreamHelper 0x191bf8, table 27)
	// into LogicLandingShipData* (LogicDeployLandingShipCommand::decode
	// 0x2b1437) — NOT the deployed unit's id. The unit comes from the boat's
	// own cargo at execute time (execute 0x2b123f walks avatar boat[i]).
	// 28000000 is the ship gid the live-proven activity-replay fixtures
	// carry; feeding a unit gid (20000xx) resolved to a bogus object and
	// SIGSEGV'd the client's sim thread 22s into the backlog (tombstone:
	// GLThread null deref, fault addr 0x18, 10/19 build 5 test).
	private const int MockShipGid = 28000000;

	// Deploy point in the client's 1/512-tile coordinate space (>>9 = tile):
	// the exact tile the proven fixtures deploy on (tile 24,58).
	private const int DeployX = 12739;
	private const int DeployY = 30061;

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

	// One session + recording for a single base, exactly the way the real
	// attack path arms CoopReplayManager. The mock attacker is a clone of the
	// tester's own army: the header JSON's attacker avatar comes from their
	// live avatar, so deploys reference units their client knows.
	// Keep the solo mock on the activity fixtures' terrain and deploy point.
	// Real attacks use the catalog's native coop terrain: harbor/factory assets
	// are present in the shipped OBB. The earlier missing-asset hypothesis was
	// superseded by the native decoder proof of the packed-boolean header bug.
	private const string MockBaseLevel = "layout/playerbase.level";

	private static CoopSpectateManager.LiveSession CreateMockSession(Alliance alliance, CoopBase coopBase,
		ClientAvatar avatar, Device device)
	{
		CoopReplayManager.Recording recording = new CoopReplayManager.Recording
		{
			AllianceId = alliance.AllianceId,
			MissionId = alliance.CoopMission?.MissionId ?? -1,
			BaseId = coopBase.BaseId,
			TileIndex = coopBase.TileIndex,
			BaseName = coopBase.Name ?? "",
			LevelJson = string.IsNullOrEmpty(coopBase.LevelJson) ? CoopMissionCatalog.GetLevelJson(coopBase) : coopBase.LevelJson,
			BaseLevelFile = MockBaseLevel,
			AttackerJson = CoopReplayManager.BuildAttackerJson(avatar, device.Player.homeBaseManager?.jsonObject?["buildings"] as JArray),
			AttackerScore = avatar.m_vScore,
			AttackerTownHall = avatar.HQLevel
		};
		return CoopSpectateManager.CreateSession(
			alliance.AllianceId, coopBase.BaseId, coopBase, recording, null, "MockAttacker", replaceExisting: false);
	}

	// The script: cycles deploy/spell/hero commands forever until the flag
	// goes off or the session is superseded by a real attack. Late spectators
	// joining mid-loop get the full backlog in the 24118 header, exactly as
	// with a real attacker. One thread per base.
	private static void RunScript(object state)
	{
		CoopSpectateManager.LiveSession session = (CoopSpectateManager.LiveSession)state;
		int boat = 0;
		int step = 0;
		int tick = SubticksPerCommand;
		while (true)
		{
			Thread.Sleep(CommandIntervalMs);
			bool alive;
			lock (Lock)
			{
				alive = Sessions.Contains(session) && CoopSpectateManager.IsActive(session);
				if (!alive) Sessions.Remove(session);
			}
			if (!alive)
			{
				return;
			}
			try
			{
				switch (step % 6)
				{
					case 0:
					case 1:
					case 2:
					case 3:
						CoopSpectateManager.StreamCommand(session, tick, 605,
							Deploy(DeployX, DeployY, MockShipGid, boat % 4, tick));
						boat++;
						break;
					case 4:
						CoopSpectateManager.StreamCommand(session, tick, 604,
							CastSpell(DeployX, DeployY, MockSpellGid, tick));
						break;
					case 5:
						CoopSpectateManager.StreamCommand(session, tick, 606, HeroAbility(tick));
						break;
				}
			}
			catch (Exception ex)
			{
				Logger.WriteError($"[CoopSpectateMock] script error: {ex.Message}");
			}
			step++;
			tick += SubticksPerCommand;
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

	// Raw command payloads, big-endian via the shared Writer helpers — byte
	// shapes read off the client's own decodes (605: 0x2b1437, 604: 0x2ae831,
	// 606: tail-calls the base LogicCommand::decode for the subtick alone):
	//   605 DeployLandingShip [x][y][shipGid][boatIndex][subTick]  (20 bytes)
	//   604 CastSpell         [x][y][spellGid][subTick]           (16 bytes)
	//   606 UseHeroAbility    [subTick]                           (4 bytes)
	// The subtick is the LAST int of every payload (the base-class decode
	// tail-reads it into LogicCommand+0x4). The command TYPE is written by
	// the 24118/24119 encoder, not here.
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

	private static byte[] CastSpell(int x, int y, int spellGid, int subTick)
	{
		List<byte> writer = new List<byte>();
		writer.AddInt(x);
		writer.AddInt(y);
		writer.AddInt(spellGid);
		writer.AddInt(subTick);
		return writer.ToArray();
	}

	private static byte[] HeroAbility(int subTick)
	{
		List<byte> writer = new List<byte>();
		writer.AddInt(subTick);
		return writer.ToArray();
	}
}
