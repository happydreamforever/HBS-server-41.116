using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Newtonsoft.Json.Linq;

// Run from the server repository after building HBS.csproj in Release.
// Decodes real 14102 command sub-streams through CommandFactory and the four
// HQ layout stubs, exactly as ExecuteCommandsMessage.Process would, using the
// payload shapes the 30.125 client encodes (LogicSaveLayoutCommand et al.:
// [int32 id][fields][one base-tail int32]). The names deliberately include
// multi-byte UTF-8 (Chinese + a 4-byte emoji) because the previous 545/546
// DebugCommand misroute only desynced fatally for those.
// Run after building HBS.csproj in Release; the repo root is found from the
// output directory so the invocation cwd does not matter.
string root = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Parent!.Parent!.Parent!.Parent!.FullName;
string temp = Path.Combine(Path.GetTempPath(), "layout-commands-" + Guid.NewGuid());
Directory.CreateDirectory(Path.Combine(temp, "Config"));
Directory.CreateDirectory(Path.Combine(temp, "Logs"));
File.Copy(Path.Combine(root, "Config", "server.properties"), Path.Combine(temp, "Config", "server.properties"));
Directory.SetCurrentDirectory(temp);
var asm = Assembly.Load("HBS");
const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
Type Type(string name) => asm.GetType(name, true);
object Call(object obj, string name) => obj.GetType().GetMethod(name, flags)!.Invoke(obj, null);
object Get(object obj, string name) => obj.GetType().GetField(name, flags)!.GetValue(obj)!;
var device = RuntimeHelpers.GetUninitializedObject(Type("UCS.Packets.Device"));
Type("UCS.Helpers.ConfigurationManager").GetMethod("Initialize")!.Invoke(null, null);
// CommandFactory assigns its static table from the instance constructor.
Activator.CreateInstance(Type("UCS.Packets.CommandFactory"));
var factory = Type("UCS.Packets.CommandFactory").GetField("Commands", flags)!.GetValue(null) as Dictionary<int, Type>;
if (factory == null)
    throw new Exception("CommandFactory.Commands did not initialize (check Config/server.properties)");

int checks = 0;
void Check(bool ok, string what)
{
    if (!ok)
        throw new Exception("FAIL: " + what);
    Console.WriteLine("OK   " + what);
    checks++;
}

// --- the regression itself: the factory must route the layout commands ------
Check(factory.TryGetValue(545, out var t545) && t545.Name == "LoadLayoutCommand", "545 -> LoadLayoutCommand");
Check(factory.TryGetValue(546, out var t546) && t546.Name == "SaveLayoutCommand", "546 -> SaveLayoutCommand");
Check(factory.TryGetValue(548, out var t548) && t548.Name == "LoadPresetCommand", "548 -> LoadPresetCommand");
Check(factory.TryGetValue(549, out var t549) && t549.Name == "SavePresetCommand", "549 -> SavePresetCommand");

// --- wire helpers matching the client encoders ------------------------------
// Reader.ReadInt32 is big-endian (Supercell wire format); string bytes are raw.
byte[] I32(int v)
{
    byte[] b = BitConverter.GetBytes(v);
    Array.Reverse(b);
    return b;
}
byte[] Str(string s)
{
    byte[] b = Encoding.UTF8.GetBytes(s);
    return I32(b.Length).Concat(b).ToArray();
}
byte[] SaveLayout(int slot, string name) => I32(546).Concat(I32(slot)).Concat(Str(name)).Concat(I32(0)).ToArray();
byte[] LoadLayout(int slot) => I32(545).Concat(I32(slot)).Concat(I32(0)).ToArray();
byte[] LoadPreset(int slot, bool instant) => I32(548).Concat(I32(slot)).Concat(new[] { (byte)(instant ? 1 : 0) }).Concat(I32(0)).ToArray();
byte[] SavePreset(int slot, string name) => I32(549).Concat(I32(slot)).Concat(Str(name)).Concat(I32(0)).ToArray();
byte[] MoveWithId(int x, int y, int buildingId) => I32(501).Concat(I32(x)).Concat(I32(y)).Concat(I32(buildingId)).Concat(I32(0)).ToArray();
byte[] MoveBuilding(int x, int y, int index) => MoveWithId(x, y, 500000000 + index);

// Mirrors the ExecuteCommandsMessage.Process loop over one command batch.
List<object> Run(byte[] stream, int count, object? dev = null)
{
    var reader = Activator.CreateInstance(Type("UCS.Helpers.Binary.Reader"), stream)!;
    var decoded = new List<object>();
    for (int i = 0; i < count; i++)
    {
        int id = (int)Call0(reader, "ReadInt32")!;
        if (!factory.ContainsKey(id))
            throw new Exception($"Command {id} has not been handled");
        var command = Activator.CreateInstance(factory[id], reader, dev ?? device, id)!;
        Call(command, "Decode");
        Call(command, "Process"); // Logger.WriteDebug -> temp Logs/
        decoded.Add(command);
    }
    var underlying = reader.GetType().GetProperty("BaseStream")!.GetValue(reader)!;
    var position = (long)underlying.GetType().GetProperty("Position")!.GetValue(underlying)!;
    if (position != stream.Length)
        throw new Exception($"sub-stream desync: consumed {position} of {stream.Length} bytes");
    return decoded;
}
object Call0(object obj, string name) => obj.GetType().GetMethod(name, flags)!.Invoke(obj, null)!;

// --- a real save-then-load batch with a Chinese layout name ------------------
string chinese = "中文要塞";
string emoji = "底圖📈";
var batch = SaveLayout(2, chinese).Concat(LoadLayout(2)).ToArray();
var commands = Run(batch, 2);
Check((int)Get(commands[0], "LayoutIndex") == 2, "SaveLayout slot decoded");
Check((string)Get(commands[0], "LayoutName") == chinese, $"SaveLayout name round-trips UTF-8 ({chinese})");
Check((int)Get(commands[0], "CommandEndValue") == 0, "SaveLayout base-tail int decoded");
Check((int)Get(commands[1], "LayoutIndex") == 2, "LoadLayout decodes after the Chinese command (no desync)");

// --- a mixed batch: three commands, exact consumption ------------------------
var mixed = LoadLayout(0).Concat(SaveLayout(0, "ascii")).Concat(SaveLayout(5, chinese)).ToArray();
commands = Run(mixed, 3);
Check((string)Get(commands[1], "LayoutName") == "ascii", "ASCII name still decodes");
Check((string)Get(commands[2], "LayoutName") == chinese, "Chinese name decodes in the same batch as ASCII");

// --- persistence: the saved layout must survive a relogin ---------------------
// The home JSON is the wire format: OwnHomeDataMessage compresses
// homeBaseManager.jsonObject, and the client's LogicLevel::setHome reads the
// root "layout_names" array while each building's LogicLayoutComponent::load
// reads "l<idx>x"/"l<idx>y". Build the graph the way the live server does:
// a Level whose HomeBaseManager owns a real save file, plus the CSV tables
// MoveBuildingCommand needs for building sizes.
const long pid = 410026;
Directory.CreateDirectory("Saves/level");
Directory.CreateDirectory("Gamefiles/csv");
foreach (string csv in Directory.GetFiles(Path.Combine(root, "Gamefiles", "csv"), "*.csv"))
    File.Copy(csv, Path.Combine("Gamefiles", "csv", Path.GetFileName(csv)));
Activator.CreateInstance(Type("UCS.Core.CSVManager"));
File.WriteAllText($"Saves/level/{pid}.json",
    "{\"buildings\":[{\"data\":1000000,\"lvl\":25,\"x\":23,\"y\":17},{\"data\":1000003,\"lvl\":4,\"x\":10,\"y\":10}]," +
    "\"traps\":[{\"data\":48,\"lvl\":3,\"x\":30,\"y\":30}]," +
    "\"decos\":[{\"data\":275000000,\"x\":41,\"y\":41}]," +
    "\"obstacles\":[{\"data\":285000000,\"x\":50,\"y\":50}],\"resource_ships\":[]}");
object level = Activator.CreateInstance(Type("UCS.Logic.Level"))!;
object hbm = Activator.CreateInstance(Type("UCS.Logic.Manager.HomeBaseManager"), pid, "")!;
level.GetType().GetField("homeBaseManager", flags)!.SetValue(level, hbm);
object pdevice = RuntimeHelpers.GetUninitializedObject(Type("UCS.Packets.Device"));
pdevice.GetType().GetField("Player", flags)!.SetValue(pdevice, level);

// The preset pair, including the byte-sized flag. Runs here because the real
// SavePresetCommand dereferences Device.Player (it persists the boats), so it
// needs a device that actually has one — the earlier decode-only batches run
// against the bare device on purpose.
var preset = SavePreset(1, emoji).Concat(LoadPreset(1, true)).ToArray();
commands = Run(preset, 2, pdevice);
Check((string)Get(commands[0], "PresetName") == emoji, $"SavePreset name round-trips UTF-8 ({emoji})");
Check((bool)Get(commands[1], "IsInstant"), "LoadPreset reads its byte flag, not an int");
JObject Home() => (JObject)hbm.GetType().GetField("jsonObject", flags)!.GetValue(hbm)!;
JObject Reloaded()
{
    using var sr = new StreamReader($"Saves/level/{pid}.json", System.Text.Encoding.UTF8);
    return (JObject)JObject.Parse(sr.ReadToEnd());
}

Run(SaveLayout(2, chinese), 1, pdevice);
JObject disk = Reloaded();
JArray names2 = (JArray)disk["layout_names"]!;
Check(names2.Count == 3 && (string)names2[0] == "" && (string)names2[1] == "" && (string)names2[2] == chinese,
    $"SaveLayout persists layout_names with empty grow holes ({chinese})");
Check((int)disk["buildings"][0]["l2x"]! == 23 && (int)disk["buildings"][0]["l2y"]! == 17 &&
      (int)disk["buildings"][1]["l2x"]! == 10 && (int)disk["buildings"][1]["l2y"]! == 10,
    "SaveLayout snapshots every building into l2x/l2y");
Check(disk["buildings"][0]["l0x"] == null, "unsaved slots stay absent (client treats them as never saved)");
Check((int)disk["traps"][0]["l2x"]! == 30 && (int)disk["traps"][0]["l2y"]! == 30, "SaveLayout snapshots traps into l2x/l2y");
Check((int)disk["decos"][0]["l2x"]! == 41 && (int)disk["decos"][0]["l2y"]! == 41, "SaveLayout snapshots decos into l2x/l2y");
Check(disk["obstacles"][0]["l2x"] == null, "obstacles stay slot-free (capture contract)");

// A move with no active layout only touches x/y, exactly the old behaviour.
// (Moves stay in memory here; the live server persists them at logout.)
Run(MoveBuilding(12, 11, 1), 1, pdevice);
Run(MoveWithId(31, 32, 504000000), 1, pdevice);   // trap 0
Run(MoveWithId(42, 43, 506000000), 1, pdevice);   // deco 0
JObject live = Home();
Check((int)live["buildings"][1]["x"]! == 12 && (int)live["buildings"][1]["l2x"]! == 10,
    "MoveBuilding without an active layout leaves saved slot positions alone");
Check((int)live["traps"][0]["x"]! == 31 && (int)live["traps"][0]["l2x"]! == 30,
    "a moved trap without an active layout leaves its saved slot alone");

// Loading the layout applies the snapshot and remembers the active slot.
Run(LoadLayout(2), 1, pdevice);
disk = Reloaded();
Check((int)disk["buildings"][1]["x"]! == 10 && (int)disk["buildings"][1]["y"]! == 10,
    "LoadLayout restores the slot's positions into x/y");
Check((int)disk["traps"][0]["x"]! == 30 && (int)disk["traps"][0]["y"]! == 30,
    "LoadLayout restores the trap's saved position");
Check((int)disk["decos"][0]["x"]! == 41 && (int)disk["decos"][0]["y"]! == 41,
    "LoadLayout restores the deco's saved position");
Check((int)disk["obstacles"][0]["x"]! == 50, "obstacles are untouched by layout loading");
Check((int)disk["hbActiveLayout"]! == 2, "LoadLayout records hbActiveLayout");

// Now the same move also updates the active slot's saved position.
Run(MoveBuilding(12, 11, 1), 1, pdevice);
Run(MoveWithId(33, 34, 504000000), 1, pdevice);   // trap 0, active layout
live = Home();
Check((int)live["buildings"][1]["l2x"]! == 12 && (int)live["buildings"][1]["l2y"]! == 11,
    "MoveBuilding while the slot is active keeps l2x/l2y in sync");
Check((int)live["traps"][0]["l2x"]! == 33 && (int)live["traps"][0]["l2y"]! == 34,
    "a trap move while the slot is active keeps its l2x/l2y in sync");

// A relogin is a fresh HomeBaseManager over the same file — but only after the
// logout save (ResourcesManager.LogPlayerOut -> ProcessAndSave) flushes the
// in-memory move, exactly like the live server.
Call(hbm, "ProcessAndSave");
object relogin = Activator.CreateInstance(Type("UCS.Logic.Manager.HomeBaseManager"), pid, "")!;
var rejson = (JObject)relogin.GetType().GetField("jsonObject", flags)!.GetValue(relogin)!;
Check((string)((JArray)rejson["layout_names"]!)[2] == chinese, $"reloaded home still names slot 2 {chinese}");
Check((int)rejson["buildings"][1]["l2x"]! == 12, "reloaded home still has the synced slot position");

// --- the wire bug that made exactly this home crash the client ----------------
// Writer.AddCompressed declared the uncompressed size as string.Length (UTF-16
// chars) while compressing UTF-8 bytes. The client sizes its inflate buffer
// from that prefix, so any non-ASCII home JSON (a Chinese layout name) overflowed
// it and crashed the client during loading, while ASCII homes loaded fine.
// Round-trip the exact wire shape the client reads: bool, outer length,
// declared uncompressed length, zlib blob.
{
    string homeJson = rejson.ToString();
    var addCompressed = Type("UCS.Helpers.List.Writer").GetMethod("AddCompressed",
        new[] { typeof(List<byte>), typeof(string), typeof(bool) })!;
    var wire = new List<byte>();
    addCompressed.Invoke(null, new object[] { wire, homeJson, true });
    using var ms = new MemoryStream(wire.ToArray());
    using var br = new BinaryReader(ms);
    br.ReadByte();                                     // presence bool
    byte[] be = br.ReadBytes(4); Array.Reverse(be);    // AddInt writes big-endian
    int outer = BitConverter.ToInt32(be, 0);           // compressed length + 4
    int declared = BitConverter.ToInt32(br.ReadBytes(4), 0); // raw prefix under test
    byte[] blob = br.ReadBytes(outer - 4);
    byte[] inflated = (byte[])Type("UCS.Utilities.ZLib.ZlibStream").GetMethod("UncompressBuffer")!
        .Invoke(null, new object[] { blob })!;
    Check(declared == inflated.Length,
        $"AddCompressed declares the inflated byte count ({declared} == {inflated.Length} bytes)");
    Check(declared == Encoding.UTF8.GetByteCount(homeJson),
        "declared length is the UTF-8 byte count, not the shorter UTF-16 char count");
    Check(Encoding.UTF8.GetString(inflated) == homeJson, "inflated home JSON round-trips");
}

// --- WallPlacer: walls on the homebase (gid 1000019, lvl 0, no level rows) ---
// The Wall row of buildings.csv carries no level rows, so a wall entry is the
// one-level convention the statues already use: {"data":1000019,"lvl":0}.
{
    var placer = Type("UCS.Logic.Manager.WallPlacer");
    var placeWalls = placer.GetMethod("PlaceWalls", flags)!;
    var clearWalls = placer.GetMethod("ClearWalls", flags)!;
    var collectTiles = placer.GetMethod("CollectOccupiedTiles", flags)!;
    Func<JObject, int[]> hq3x3 = _ => new[] { 3, 3 };

    JObject MakeHome() => new JObject
    {
        ["buildings"] = new JArray { new JObject { ["data"] = 1000000, ["lvl"] = 0, ["x"] = 23, ["y"] = 17 } },
        ["obstacles"] = new JArray(),
        ["decos"] = new JArray(),
        ["traps"] = new JArray()
    };

    // Footprint expansion: a 3x3 HQ at (23,17) covers x 23-25, y 17-19.
    var homeF = MakeHome();
    var occF = (HashSet<string>)collectTiles.Invoke(null, new object[] { homeF, hq3x3 })!;
    Check(occF.Contains("25,19") && occF.Contains("23,17") && !occF.Contains("26,19") && !occF.Contains("25,20"),
        "CollectOccupiedTiles expands a 3x3 building footprint, nothing beyond it");
    var occT = (HashSet<string>)collectTiles.Invoke(null, new object[] { homeF, (Func<JObject, int[]>?)(null) })!;
    Check(occT.Contains("23,17") && !occT.Contains("24,17"),
        "without a size lookup buildings still occupy their own tile only");

    // 4x3 perimeter = 10 distinct tiles, all placed as walls.
    var home1 = MakeHome();
    var occ1 = (HashSet<string>)collectTiles.Invoke(null, new object[] { home1, hq3x3 })!;
    int placed1 = (int)placeWalls.Invoke(null, new object[] { home1, 10, 10, 13, 12, occ1, 300 })!;
    var walls1 = ((JArray)home1["buildings"]!).Where(t => (int)t["data"]! == 1000019).ToList();
    Check(placed1 == 10 && walls1.Count == 10, $"4x3 perimeter places 10 walls (got {placed1})");
    Check(walls1.All(w => (int)w["lvl"]! == 0), "every wall entry uses lvl 0 (Wall has no level rows)");
    Check(walls1.All(w => ((JObject)w).Count == 4 && w["x"] != null && w["y"] != null),
        "wall entries carry exactly data/lvl/x/y");
    Check(walls1.Select(w => (int)w["x"]! + "," + (int)w["y"]!).Distinct().Count() == 10,
        "perimeter tiles are distinct (corners not doubled)");
    Check(((JArray)home1["buildings"]!).Count == 11, "the HQ entry is still there after placement");

    // Occupied tiles are skipped: a wall tile claimed by the occupied set is
    // not placed, everything else still is.
    var home2 = MakeHome();
    var occ2 = new HashSet<string> { "10,10" };
    int placed2 = (int)placeWalls.Invoke(null, new object[] { home2, 10, 10, 13, 12, occ2, 300 })!;
    Check(placed2 == 9 && !((JArray)home2["buildings"]!).Any(t => (int)t["x"]! == 10 && (int)t["y"]! == 10),
        "an occupied tile is skipped without skipping its neighbours");

    // Degenerate rectangles: a line and a single tile.
    var home3 = MakeHome();
    int placed3 = (int)placeWalls.Invoke(null, new object[] { home3, 10, 10, 12, 10, null, 300 })!;
    Check(placed3 == 3, $"flat rectangle draws a 3-tile line (got {placed3})");
    var home4 = MakeHome();
    int placed4 = (int)placeWalls.Invoke(null, new object[] { home4, 5, 5, 5, 5, null, 300 })!;
    Check(placed4 == 1, $"point rectangle draws one wall (got {placed4})");

    // Corner order does not matter and the per-call cap holds.
    var home5 = MakeHome();
    int placed5 = (int)placeWalls.Invoke(null, new object[] { home5, 13, 12, 10, 10, null, 300 })!;
    Check(placed5 == 10, "reversed corners normalize to the same 10-tile perimeter");
    var home6 = MakeHome();
    int placed6 = (int)placeWalls.Invoke(null, new object[] { home6, 10, 10, 13, 12, null, 4 })!;
    Check(placed6 == 4, $"maxWalls caps a placement (got {placed6} of 10)");

    // Clear removes exactly the walls, keeps everything else, and the base can
    // be re-walled afterwards.
    int removed1 = (int)clearWalls.Invoke(null, new object[] { home1 })!;
    Check(removed1 == 10 && ((JArray)home1["buildings"]!).Count == 1,
        "ClearWalls removes the 10 walls and keeps the HQ");
    int removed2 = (int)clearWalls.Invoke(null, new object[] { home1 })!;
    Check(removed2 == 0, "ClearWalls on a wall-free home is a no-op");
    int placedAgain = (int)placeWalls.Invoke(null, new object[] { home1, 10, 10, 13, 12, null, 300 })!;
    Check(placedAgain == 10, "walls can be re-placed after clearing");
}

// Coop operation catalog: the client renders cluster a<area+1> of its 23-cluster
// operation map and creates one map item per wire base named a<area+1>_<n>, so
// the catalog must cover exactly the 23 clusters and never over-count a
// cluster's tiles (over-count = missing-clip null deref = the coop crash).
{
    var catalog = Type("UCS.Logic.Clan.CoopMissionCatalog");
    var getCount = catalog.GetMethod("GetBaseCount", flags)!;
    int missionCount = (int)catalog.GetProperty("MissionCount", flags)!.GetValue(null)!;
    Check(missionCount == 23, $"catalog covers the client's 23 map clusters (got {missionCount})");
    Check((int)getCount.Invoke(null, new object[] { 5 })! == 3,
        "operation 5 (Pencilneck, cluster a5) serves 3 tiles - the crash-verified anchor");
    Check((int)getCount.Invoke(null, new object[] { 22 })! == 7,
        "operation 22 (Massive Attack, cluster a22) serves 7 tiles - counted on the rendered operation");
    Check((int)getCount.Invoke(null, new object[] { 0 })! == 0 && (int)getCount.Invoke(null, new object[] { 24 })! == 0,
        "out-of-range operations report 0 bases instead of indexing past the table");
    int total = 0;
    bool bounded = true;
    for (int m = 1; m <= missionCount; m++)
    {
        int n = (int)getCount.Invoke(null, new object[] { m })!;
        total += n;
        bounded &= n >= 2 && n <= 7;
    }
    Check(total == 99, $"tile counts total 99 across 23 operations (got {total})");
    Check(bounded, "every operation serves 2..7 tiles (over-count = missing-tile crash)");

    var stateType = Type("UCS.Logic.Clan.CoopMissionState");
    var state = Activator.CreateInstance(stateType);
    stateType.GetField("MissionId", flags).SetValue(state, 22);
    Check((int)stateType.GetProperty("AreaIndex", flags)!.GetValue(state)! == 21,
        "24166 difficulty field = missionId-1 (cluster a22 for Massive Attack, not the old tier 4)");
    stateType.GetField("MissionId", flags).SetValue(state, -1);
    Check((int)stateType.GetProperty("AreaIndex", flags)!.GetValue(state)! == 0,
        "area index stays 0 for the no-mission sentinel");

    var baseType = Type("UCS.Logic.Clan.CoopBase");
    var wire = (byte[])baseType.GetProperty("Encode", flags)!.GetValue(Activator.CreateInstance(baseType))!;
    Check(wire.Length >= 28 && wire[24] == 0xff && wire[25] == 0xff && wire[26] == 0xff && wire[27] == 0xff,
        "wire attacker name is a null string (length -1), not an empty one - the 'Base under attack!' tap lock");
}

// Coop sabotage - the dead battlefield button. The client gates the button on
// MessageManager+0x84 (intel) >= +0x90 (cost), and +0x90 is fed ONLY by 24377
// (the ctor leaves it garbage), so 24377 must encode the real escalating cost
// and be pushed proactively. 24314 carries one int where <= 5 toasts a failure
// and >= 6 clears the sabotage-pending flag - the empty-blob body the old
// encoder produced read as a garbage failure AND permanently jammed the button
// after one click. The effect command (24111 wrapping command 9) must carry
// the coop tile index as its first int or the client's makeSabotage drops it.
{
    var resultType = Type("UCS.Logic.Clan.CoopSabotageResult");
    Check((int)resultType.GetField("Success", flags)!.GetValue(null)! == 6,
        "24314 success code is 6 (client takes the success branch on any value >= 6)");
    Check((int)resultType.GetField("NotEnoughIntel", flags)!.GetValue(null)! == 0
        && (int)resultType.GetField("NoPermission", flags)!.GetValue(null)! == 3
        && (int)resultType.GetField("NothingLeft", flags)!.GetValue(null)! == 5,
        "24314 failure codes stay inside the client's 0..5 toast range");

    var catalog2 = Type("UCS.Logic.Clan.CoopMissionCatalog");
    var getCost = catalog2.GetMethod("GetSabotageCost", flags)!;
    Check((int)getCost.Invoke(null, new object[] { null })! == 2,
        "sabotage costs 2 intel with no operation running (a real value, never the ctor garbage the gate compared against)");
    var state2 = Activator.CreateInstance(Type("UCS.Logic.Clan.CoopMissionState"));
    var stateFieldBases = Type("UCS.Logic.Clan.CoopMissionState").GetField("Bases", flags)!;
    var baseType2 = Type("UCS.Logic.Clan.CoopBase");
    var bA = Activator.CreateInstance(baseType2);
    var bB = Activator.CreateInstance(baseType2);
    foreach (object b in new object[] { bA, bB })
    {
        ((System.Collections.IList)stateFieldBases.GetValue(state2)!).Add(b);
    }
    Check((int)getCost.Invoke(null, new object[] { state2 })! == 2,
        "first sabotage of a fresh operation costs 2 intel");
    baseType2.GetProperty("SabotageCount", flags)!.SetValue(bA, 1);
    Check((int)getCost.Invoke(null, new object[] { state2 })! == 3,
        "second sabotage costs 3 - escalation counts every sabotage in the operation (TID_POPUP_COOP_SABOTAGE)");
    baseType2.GetProperty("SabotageCount", flags)!.SetValue(bB, 2);
    Check((int)getCost.Invoke(null, new object[] { state2 })! == 5,
        "cost = 2 + op-wide sabotage count across bases (2 + 1 + 2 = 5), not per-base");

    const BindingFlags ctorFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    var costMsgType = Type("UCS.Packets.Messages.Server.SabotageCostMessage");
    object costMsg = costMsgType.GetConstructors(ctorFlags)[0].Invoke(new object[] { device });
    costMsgType.GetField("SabotageCost", flags).SetValue(costMsg, 7);
    Call(costMsg, "Encode");
    var costData = (List<byte>)costMsgType.GetField("Data", flags).GetValue(costMsg)!;
    Check(costData.Count == 4 && costData[0] == 0 && costData[1] == 0 && costData[2] == 0 && costData[3] == 7,
        "24377 encodes exactly one int32 - the real cost, not the empty test_values blob");

    var resultMsgType = Type("UCS.Packets.Messages.Server.SabotageResultMessage");
    object resultMsg = resultMsgType.GetConstructors(ctorFlags)[0].Invoke(new object[] { device });
    Call(resultMsg, "Encode");
    var resultData = (List<byte>)resultMsgType.GetField("Data", flags).GetValue(resultMsg)!;
    Check(resultData.Count == 4 && resultData[0] == 0 && resultData[1] == 0 && resultData[2] == 0 && resultData[3] == 6,
        "24314 default-encodes a single success int (6) and no longer side-effect-sends the effect command from Encode");

    var sabotageCommandType = Type("UCS.Packets.Commands.Server.SabotageCommand");
    object cmd = sabotageCommandType.GetConstructors(ctorFlags).First((ConstructorInfo c) => c.GetParameters().Length == 1).Invoke(new object[] { device });
    Check((int)sabotageCommandType.GetField("Identifier", flags).GetValue(cmd)! == 9,
        "sabotage effect command keeps identifier 9 (LogicCommandManager::createCommand case 9 = LogicSabotageCommand)");
    sabotageCommandType.GetField("DataId", flags).SetValue(cmd, 3);
    sabotageCommandType.GetField("UnknownInt", flags).SetValue(cmd, 5);
    Call(cmd, "Encode");
    var cmdData = (List<byte>)sabotageCommandType.GetField("Data", flags).GetValue(cmd)!;
    Check(cmdData.Count == 12 && cmdData[3] == 3 && cmdData[7] == 5 && cmdData[11] == 0,
        "command 9 wire = [tile index][seed][sub-tick] - the tile index the client matches against the viewed level");
}

Console.WriteLine($"LayoutCommands.Tests: {checks} checks passed");
