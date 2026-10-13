using System.Buffers.Binary;
using UCS.Helpers.Binary;
using UCS.Helpers.List;
using UCS.Logic.Manager;
using UCS.Packets;
using UCS.Packets.Messages.Client;
using UCS.Packets.Messages.Server;

string trailerDirectory = args.Length == 2 && args[0] == "--export-trailers"
    ? Path.GetFullPath(args[1]) : null;
if (trailerDirectory != null) Directory.CreateDirectory(trailerDirectory);
// Keep audit records away from real player saves.
string testDirectory = Path.Combine(Path.GetTempPath(), "hammerman-live-tests-" + Guid.NewGuid());
Directory.CreateDirectory(testDirectory);
Directory.SetCurrentDirectory(testDirectory);
int checks = 0;
void Check(bool value, string description)
{
    if (!value) throw new Exception(description);
    checks++;
}
Device Battle(int stage)
{
    var d = new Device();
    d.Player.Avatar.HammermanStage = stage;
    new StartHammerManAttackMessage(d, new Reader(Array.Empty<byte>())).Process();
    return d;
}
byte[] Action(int tick)
{
    byte[] data = new byte[20];
    BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(16), tick);
    return data;
}
byte[] Report(int stage, int result, int tick)
{
    byte[] data = new byte[13];
    BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(1), HammermanLiveDefence.Marker | stage);
    BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(5), result);
    BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(9), tick);
    return data;
}
foreach (int stage in Enumerable.Range(1, 7))
{
    foreach (int result in new[] { 0, 1, 2 })
    {
        var d = Battle(stage);
        var avatar = d.Player.Avatar;
        var msg = (HammermanDefendHomeDataMessage)d.Sent.Single();
        if (trailerDirectory != null && result == 0)
            File.WriteAllBytes(Path.Combine(trailerDirectory, $"stage-{stage}.bin"), msg.Data.TakeLast(32).ToArray());
        Check(msg.Identifier == 24107, "Defend must send a live home load");
        using var wire = new Reader(msg.Data.ToArray());
        Check(wire.ReadInt32() == 0, "seconds since save");
        wire.ReadInt64(); wire.ReadString();
        Check(wire.ReadString().Contains("Home with spaces"), "Home JSON text must survive serialization");
        Check(BitConverter.ToInt32(wire.ReadBytes(4)) == 1000000, "Owner snapshot must be pre-charge");
        Check(BitConverter.ToInt32(wire.ReadBytes(4)) == 1000000, "Visitor snapshot must be pre-charge");
        Check(wire.ReadInt32() == 1 && wire.ReadInt32() == 0 && wire.ReadInt32() == -1 && wire.ReadInt32() == 0,
            "Live direct route, no island or avatar stream entry");
        Check(wire.ReadInt32() == (HammermanLiveDefence.Marker | stage),
            "24107 +0x50 must carry the marker through native routing to LogicLevel+0x110");
        Check(wire.ReadInt32() == ClientTimeManager.GetClientUnixTime(avatar.UserID),
            "24107 +0x54 is the client clock, not the defence marker");
        Check(wire.ReadInt32() == 0 && wire.ReadInt32() == 0 && wire.EndOfStream,
            "Native battle trailer consumes exactly eight ints");
        Check(avatar.Resource_Resource1 == 956000, "Server must charge five times attack cost once");
        int length = msg.Data.Count;
        msg.Encode();
        Check(length == msg.Data.Count, "Send's second Encode must not append a duplicate snapshot");
        new StartHammerManAttackMessage(d, new Reader(Array.Empty<byte>())).Process();
        Check(avatar.Resource_Resource1 == 956000, "A repeated Defend must not charge twice");
        HammermanLiveDefence.Capture(d, 605, Action(25));
        HammermanLiveDefence.Capture(d, 604, Action(140));
        var home = new GoHomeMessage(d, new Reader(Report(stage, result, 4200)));
        home.Decode(); home.Process();
        Check(avatar.HammermanStage == (result == 1 ? Math.Min(stage + 1, 7) : stage), "Only a confirmed win advances");
        Check(avatar.HammermanEventCompleted == (result == 1 && stage == 7), "Stage seven completion");
        Check(avatar.Resource_Resource1 == 956000 && avatar.Resource_Resource2 == 600, "Defence must not loot own resources");
        int parts = avatar.Resource_ProtoPart1 + avatar.Resource_ProtoPart2 + avatar.Resource_ProtoPart3 + avatar.Resource_ProtoPart4;
        Check(parts == (result == 1 ? 1 + stage * 6 / 10 : 0), "Only a win grants the native module count");
        Check(!d.PendingBattleIsHammermanDefence && avatar.HammermanPendingStage == 0, "Battle bookkeeping cleared");
        Check(!HammermanLiveDefence.Finish(d, HammermanLiveDefence.Marker | stage, 1, 4200), "Duplicate result cannot grant rewards");
    }
}
// Exercise the actual 14102 decoder/dispatcher with two adjacent native
// command payloads of different lengths. Capture must preserve the reader cursor.
var streamed = Battle(3);
streamed.Player.Avatar.UserID = UCS.Logic.ClientAvatar.HammermanTestPlayerId;
var turn = new List<byte>();
turn.AddInt(140); turn.AddInt(123); turn.AddInt(0); turn.Add(0); turn.AddInt(2);
foreach (int n in new[] { 605, 10, 20, 28000000, 0, 25, 604, 30, 40, 5000000, 140 }) turn.AddInt(n);
var execute = new ExecuteCommandsMessage(streamed, new Reader(turn.ToArray()));
execute.Decode(); execute.Process();
Check(streamed.PendingHammermanActions.Count == 2, "14102 must capture both adjacent actions");
Check(streamed.PendingHammermanActionCount == 2 && streamed.PendingHammermanLastTick == 140, "14102 records native ticks");
Check(streamed.PendingHammermanActions[0].Value<string>("payload").Length == 40 &&
    streamed.PendingHammermanActions[1].Value<string>("payload").Length == 32, "605 and 604 payload boundaries remain intact");
Check(streamed.Sent.Count == 1, "First 14102 in battle must not resend home data and interrupt defence");
// The native boolean following Seed is sendEndTurn's battle-end flag. Both
// empty running turns and a final flush containing actions must be handled.
void Turn(Device d, bool ended, int count)
{
    var bytes = new List<byte>();
    bytes.AddInt(143); bytes.AddInt(0); bytes.AddInt(0); bytes.Add(ended ? (byte)1 : (byte)0); bytes.AddInt(count);
    if (count == 1) foreach (int n in new[] { 605, 10, 20, 28000000, 0, 141 }) bytes.AddInt(n);
    var m = new ExecuteCommandsMessage(d, new Reader(bytes.ToArray()));
    m.Decode(); m.Process();
}
Turn(streamed, false, 0);
Check(streamed.Sent.Count == 1, "An empty running Hammerman turn must not send CanProceed");
Turn(streamed, true, 1);
Check(streamed.Sent.Count == 2 && streamed.Sent.Last().Identifier == 24117,
    $"A battle-end flush containing an action must enable Return (sent={streamed.Sent.Count}, id={streamed.Sent.Last().Identifier}, state={streamed.PlayerState})");
Turn(streamed, true, 0);
Check(streamed.Sent.Count == 3, "A repeated empty end flush must be acknowledged");
Check(HammermanLiveDefence.Finish(streamed, HammermanLiveDefence.Marker | 3, 1, 4200) &&
    streamed.Player.Avatar.HammermanStage == 4, "Streamed actions allow a confirmed win");
foreach (var input in new[] { Array.Empty<byte>(), Report(3, 1, 4200), Report(2, 1, 0), Report(2, 1, 99999), Report(2, 1, 10) })
{
    var d = Battle(2);
    HammermanLiveDefence.Capture(d, 605, Action(25));
    byte[] payload = input.Length == 0 ? new byte[1] : input;
    var home = new GoHomeMessage(d, new Reader(payload));
    home.Decode(); home.Process();
    Check(d.Player.Avatar.HammermanStage == 2, "Missing, stale or invalid result cannot advance");
}
var noActions = Battle(2);
Check(HammermanLiveDefence.Finish(noActions, HammermanLiveDefence.Marker | 2, 1, 4200), "Abort is consumed");
Check(noActions.Player.Avatar.HammermanStage == 2, "A report without live actions cannot win");
var poor = new Device();
poor.Player.Avatar.Resource_Resource1 = 43999;
new StartHammerManAttackMessage(poor, new Reader(Array.Empty<byte>())).Process();
Check(poor.Sent.Single().Identifier == 24116 && poor.Player.Avatar.Resource_Resource1 == 43999, "Insufficient gold fails without charging");
var complete = new Device();
complete.Player.Avatar.HammermanEventCompleted = true;
new StartHammerManAttackMessage(complete, new Reader(Array.Empty<byte>())).Process();
Check(complete.Sent.Single().Identifier == 24116 && complete.Player.Avatar.Resource_Resource1 == 1000000, "Completed events cannot charge or award stage seven again");
// --- coop attack: the recording must survive NpcDataMessage's re-arm --------
// NpcDataMessage.Encode runs inside Send and re-arms the pending battle for
// the plain NPC flow (ClearPendingBattle + TargetId=LevelID + IsNpc), so the
// coop flags and the recording must be armed AFTER that send. Arming before
// it let the encode wipe them: 14102 never captured, GoHome never finished -
// the live "recording silently lost" bug (zero [CoopReplay] log lines).
{
    var coop = new Device();
    coop.Player.Avatar.AllianceId = 7;
    var coopMission = new UCS.Logic.Clan.CoopMissionState { MissionId = 22, AreaIndex = 21 };
    var coopTarget = new UCS.Logic.Clan.CoopBase { BaseId = 5, TileIndex = 2, NpcGlobalId = 700001, State = 1 };
    coopMission.Bases.Add(coopTarget);
    UCS.Logic.Clan.AllianceManager.Store[7] = new UCS.Logic.Clan.Alliance { AllianceId = 7, CoopMission = coopMission };
    var attackAsk = new List<byte>(); attackAsk.AddInt(0);
    var attack = new AttackCoopBaseMessage(coop, new Reader(attackAsk.ToArray()));
    attack.Decode(); attack.Process();
    Check(CoopReplayManager.Log.SequenceEqual(new[] { "npcdata-encode", "begin" }),
        "Begin arms the recording after the NpcData encode (the clear+re-arm inside Encode cannot wipe it)");
    Check(coop.PendingBattleIsCoop && coop.PendingBattleIsNpc && coop.PendingBattleTargetId == 2,
        "the coop battle leaves IsCoop armed on top of NpcData's IsNpc/LevelID pending state");
    Check(coop.Sent.Any(m => m is NpcDataMessage) && coop.Sent.Any(m => m is CoopBaseRealTimeStatusMessage),
        "the battle loads through 24133 and the tile status message follows");
    // The replay-less attack-start broadcast is gone: a type-30 entry without
    // a replay id is exactly the disabled "View battle not available" state
    // (BattleLogPopover::isReplayEnabled gates on getAttackReplayId() != 0),
    // so the battle-log entry now rides Finish with the stored replay.
    Check(ResourcesManager.Broadcasts.All(b => !(b.Entry is UCS.Logic.Clan.StreamEntry.Entries.CoopAttackStreamEntry)),
        "no replay-less type-30 broadcast at attack start (the View battle entry rides Finish)");
    var coopTurn = new List<byte>();
    coopTurn.AddInt(900); coopTurn.AddInt(0); coopTurn.AddInt(0); coopTurn.Add((byte)0); coopTurn.AddInt(1);
    foreach (int n in new[] { 604, 30, 40, 5000000, 140 }) coopTurn.AddInt(n);
    var coopExecute = new ExecuteCommandsMessage(coop, new Reader(coopTurn.ToArray()));
    coopExecute.Decode(); coopExecute.Process();
    Check(CoopReplayManager.Log.Count == 3 && CoopReplayManager.Log[2] == "capture:604",
        "14102 relays the spell to the coop recorder while the battle is live");
    var coopHome = new GoHomeMessage(coop, new Reader(new byte[] { 0 }));
    coopHome.Decode(); coopHome.Process();
    Check(CoopReplayManager.Log.Count == 4 && CoopReplayManager.Log[3] == "finish:False",
        "GoHome finishes the recording (retreat, no win) before the NPC settle clears the pending battle");
    Check(!coop.PendingBattleIsCoop && coop.PlayerState == UCS.Logic.Enums.State.LOGGED,
        "the coop settle clears the battle state");
    // The coop watch request itself: a coop battle-log entry's enabled View
    // battle button sends 14366 (NOT 14114 - the popover branches on the
    // sidebar's coop flag), carrying exactly one LogicLong replay id.
    var watchAsk = new List<byte>(); watchAsk.AddLong(1234567890123456789L);
    var watch = new CoopBattleReplayMessage(coop, new Reader(watchAsk.ToArray()));
    watch.Decode();
    Check(watch.ReplayId == 1234567890123456789L, "14366 decodes the single LogicLong replay id");
    watch.Process();
    Check(coop.Sent.Last() is HomeBattleReplayFailedMessage,
        "a coop watch miss answers 24116 instead of silence (the unhandled-message dead tap)");
    UCS.Logic.Manager.CoopReplayManager.ReplayJsonOnHit = "{\"base_level\":\"level/generate/harbor_3.json\"}";
    watch = new CoopBattleReplayMessage(coop, new Reader(watchAsk.ToArray()));
    watch.Decode(); watch.Process();
    var watchData = coop.Sent.Last() as HomeBattleReplayDataMessage;
    Check(watchData != null && watchData.ActivityReplayId == 1234567890123456789L
        && watchData.ActivityReplayJson.Contains("harbor_3"),
        "a stored coop replay serves back through 24114 (the same generic-viewer reply 14114 uses)");
}
Console.WriteLine($"PASS: {checks} live defence packet and settlement checks (storage, CSV and avatar fixtures mocked)");
Directory.SetCurrentDirectory(Path.GetTempPath());
Directory.Delete(testDirectory, recursive: true);
