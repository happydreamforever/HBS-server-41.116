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
// The harness writes alliance/save state through the real persistence stack;
// HBS_TEST_MONGO_DB redirects every Mongo call to an isolated database so a
// test run can never read or write production data. Without it the run keeps
// the repository configuration untouched (historical behaviour).
string testDb = Environment.GetEnvironmentVariable("HBS_TEST_MONGO_DB");
if (!string.IsNullOrEmpty(testDb))
{
    string cfgPath = Path.Combine(temp, "Config", "server.properties");
    File.WriteAllLines(cfgPath, File.ReadAllLines(cfgPath)
        .Select((string line) => line.StartsWith("MongoDatabaseName=") ? "MongoDatabaseName=" + testDb : line));
}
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
// Whole-tree copy, not just csv: the persistence stack resolves missing Mongo
// state back onto disk assets (starting_home, coop level layouts), and those
// reads are cwd-relative inside the sandbox.
foreach (string src in Directory.GetFiles(Path.Combine(root, "Gamefiles"), "*", SearchOption.AllDirectories))
{
    string rel = src.Substring(Path.Combine(root, "Gamefiles").Length + 1);
    string dst = Path.Combine("Gamefiles", rel);
    Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
    File.Copy(src, dst, overwrite: true);
}
Activator.CreateInstance(Type("UCS.Core.CSVManager"));
string seedHomeJson =
    // traps/obstacles gids must resolve under the stock tables - the
    // HomeBaseManager ctor sanitation drops anything else (SaveSanitizer).
    "{\"buildings\":[{\"data\":1000000,\"lvl\":25,\"x\":23,\"y\":17},{\"data\":1000003,\"lvl\":4,\"x\":10,\"y\":10}]," +
    "\"traps\":[{\"data\":12000000,\"lvl\":3,\"x\":30,\"y\":30}]," +
    "\"decos\":[{\"data\":275000000,\"x\":41,\"y\":41}]," +
    "\"obstacles\":[{\"data\":8000000,\"x\":50,\"y\":50}],\"resource_ships\":[]}";
File.WriteAllText($"Saves/level/{pid}.json", seedHomeJson);
// The persistence stack stores players in MongoDB, not on disk (the server
// creates the row during account creation, which this harness has no
// equivalent of) - seed the sandbox database so component saves have a row.
Type("UCS.Database.GameStateStore").GetMethod("EnsurePlayer", flags, null,
    new[] { typeof(long), typeof(string), typeof(string) }, null)!
    .Invoke(null, new object[] { pid, "{\"PlayerID\":" + pid + "}", seedHomeJson });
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
    // The persistence stack keeps home saves in MongoDB only (a local
    // Saves/ copy is never written) - read it back exactly like the live
    // server would on the next login.
    string json = (string)Type("UCS.Database.GameStateStore")
        .GetMethod("ReadAllText", flags, null, new[] { typeof(string) }, null)!
        .Invoke(null, new object[] { $"Saves/level/{pid}.json" })!;
    return (JObject)JObject.Parse(json);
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

    // The terrain a coop replay must serve as base_level: the npc row's
    // BaseLevelFile when it resolves, else the generate-json family name.
    var getTerrain = catalog.GetMethod("GetBaseLevelFile", flags)!;
    var coopBaseType = Type("UCS.Logic.Clan.CoopBase");
    object MakeBase(string levelFile, int npcId)
    {
        object b = Activator.CreateInstance(coopBaseType)!;
        coopBaseType.GetProperty("LevelFile", flags)!.SetValue(b, levelFile);
        coopBaseType.GetProperty("NpcGlobalId", flags)!.SetValue(b, npcId);
        return b;
    }
    Check((string)getTerrain.Invoke(null, new object[] { MakeBase("level/generate/factory_7.json", 0) })! == "layout/factory.level"
        && (string)getTerrain.Invoke(null, new object[] { MakeBase("level/generate/harbor_3.json", 0) })! == "layout/harbor.level",
        "terrain fallback follows the generate-json family (factory_* vs harbor_*)");
    var createBases = catalog.GetMethod("CreateBases", flags, null, new[] { typeof(int) }, null)!;
    var realBases = (System.Collections.IList)createBases.Invoke(null, new object[] { 22 })!;
    string terrain22 = (string)getTerrain.Invoke(null, new object[] { realBases[0] })!;
    Check(terrain22 == "layout/harbor.level" || terrain22 == "layout/factory.level",
        $"a catalog-built base resolves a real npc terrain asset (got {terrain22})");

    var stateType = Type("UCS.Logic.Clan.CoopMissionState");
    var state = Activator.CreateInstance(stateType);
    stateType.GetField("MissionId", flags).SetValue(state, 22);
    Check((int)stateType.GetProperty("AreaIndex", flags)!.GetValue(state)! == 21,
        "24166 difficulty field = missionId-1 (cluster a22 for Massive Attack, not the old tier 4)");
    stateType.GetField("MissionId", flags).SetValue(state, -1);
    Check((int)stateType.GetProperty("AreaIndex", flags)!.GetValue(state)! == 0,
        "area index stays 0 for the no-mission sentinel");

    // The op-timer heal: an expired EndTime makes every coop attack entry in
    // the client's battle log resolve to tile -1 (the sidebar then indexes
    // its list with it and SIGSEGVs), so the wire serves a healed window
    // (CoopMissionState.EffectiveEndTime).
    int nowSecs = (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    var healedState = Activator.CreateInstance(stateType);
    stateType.GetField("EndTime", flags).SetValue(healedState, nowSecs - 86400);
    int healedEnd = (int)stateType.GetProperty("EffectiveEndTime", flags)!.GetValue(healedState)!;
    int healedLeft = (int)stateType.GetProperty("RemainingSecs", flags)!.GetValue(healedState)!;
    Check(healedEnd > nowSecs + 6 * 86400 && healedLeft > 6 * 86400,
        "an expired op end time heals to a fresh window on the wire (coop battle-log tile -1 crash)");
    stateType.GetField("EndTime", flags).SetValue(healedState, nowSecs + 3600);
    Check((int)stateType.GetProperty("EffectiveEndTime", flags)!.GetValue(healedState)! == nowSecs + 3600,
        "a live op end time passes through the heal unchanged");

    // The 24166 wire itself. libg's handler (MessageManager::receiveMessage
    // +0xa07) copies the trailing int to MessageManager+0x94 - the id
    // isCurrentMission compares every coop stream entry against (the timer
    // half is the end-time int, +0x80). A remaining-time value there made
    // every coop attack entry read as "not the current mission", its tile
    // resolve to -1, and the battle-log list crash on open ("out of bounds
    // -1/150"); the client derives the countdown from the end time and never
    // needs a remaining-seconds field.
    var am = Type("UCS.Logic.Clan.AllianceManager");
    var founderType = Type("UCS.Logic.Clan.AllianceMember");
    object MakeFounder(long id)
    {
        object f = Activator.CreateInstance(founderType)!;
        founderType.GetField("AvatarId", flags).SetValue(f, id);
        return f;
    }
    var create = am.GetMethod("Create", flags, null,
        new[] { typeof(string), typeof(string), typeof(int), typeof(int), typeof(int), typeof(bool), founderType }, null)!;
    object alliance = create.Invoke(null, new object[] { "wiretest", "", 0, 0, 0, false, MakeFounder(410037L) })!;
    long allianceId = (long)Type("UCS.Logic.Clan.Alliance").GetField("AllianceId", flags).GetValue(alliance)!;
    var startMission = am.GetMethod("TryStartCoopMission", flags)!;
    Check((bool)startMission.Invoke(null, new object[] { allianceId, 22, null, null })!,
        "TryStartCoopMission starts operation 22 for the wire test");

    var coopDevice = RuntimeHelpers.GetUninitializedObject(Type("UCS.Packets.Device"));
    var wireAvatar = RuntimeHelpers.GetUninitializedObject(Type("UCS.Logic.ClientAvatar"));
    var avatarType = wireAvatar.GetType();
    avatarType.GetField("AllianceId", flags)!.SetValue(wireAvatar, allianceId);
    var wireLevel = RuntimeHelpers.GetUninitializedObject(Type("UCS.Logic.Level"));
    wireLevel.GetType().GetField("Avatar", flags)!.SetValue(wireLevel, wireAvatar);
    coopDevice.GetType().GetField("Player", flags)!.SetValue(coopDevice, wireLevel);

    byte[] WireOf(string typeName)
    {
        object m = Activator.CreateInstance(Type(typeName), new object[] { coopDevice })!;
        Call(m, "Encode");
        return ((List<byte>)m.GetType().GetField("Data", flags)!.GetValue(m)!).ToArray();
    }
    int BeInt(byte[] b, int i) => BitConverter.ToInt32(new[] { b[i + 3], b[i + 2], b[i + 1], b[i] }, 0);

    byte[] opWire = WireOf("UCS.Packets.Messages.Server.CoopMissionDataMessage");
    Check(BeInt(opWire, 0) == 22 && BeInt(opWire, 24) == 7,
        $"24166 live-op head is [missionId 22][5 ints][baseCount 7] (got {BeInt(opWire, 0)}/{BeInt(opWire, 24)})");
    Check(BeInt(opWire, 12) > (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        "24166 end time (int4) serves the healed future window on the wire");
    int trailing = BeInt(opWire, opWire.Length - 4);
    Check(trailing == 22,
        $"24166 trailing int is the mission id (isCurrentMission gate at MessageManager+0x94), not remaining secs (got {trailing})");

    object bareAlliance = create.Invoke(null, new object[] { "wiretest2", "", 0, 0, 0, false, MakeFounder(410038L) })!;
    avatarType.GetField("AllianceId", flags)!.SetValue(wireAvatar,
        (long)Type("UCS.Logic.Clan.Alliance").GetField("AllianceId", flags).GetValue(bareAlliance)!);
    byte[] bareWire = WireOf("UCS.Packets.Messages.Server.CoopMissionDataMessage");
    Check(bareWire.Length == 32 && BeInt(bareWire, 0) == -1 && BeInt(bareWire, 28) == -1,
        "24166 no-op encodes [missionId -1][6 zeros][baseCount 0][current-mission -1] (32 bytes)");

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

// --- coop replays: transcode -> record -> store -> serve --------------------
// CoopReplayManager records what a member plays against a coop base and hands
// the alliance a battle-log Watch entry. The checks mirror the live chain:
// raw 30.125 command payloads -> fixture-shaped cmd JSON -> full replay JSON ->
// type-30 entry that survives the offline queue's JObject round-trip -> the
// file-backed store that the 14366 coop Watch tap reads. Runs in the temp cwd,
// so Saves/coop_replays.json is a throwaway.
// Exercise native coop terrain independently of the deployment override.
((Dictionary<string, string>)Type("UCS.Helpers.ConfigurationManager").GetField("AppSettings", flags)!.GetValue(null)!)["coopReplayBaseLevel"] = "";
var crm = Type("UCS.Logic.Manager.CoopReplayManager");
object Invoke(string name, params object[] args) => crm.GetMethod(name, flags)!.Invoke(null, args)!;

byte[] Wire(params int[] ints) => ints.SelectMany(I32).ToArray();
var deploy = (JObject)Invoke("BuildCommandJson", 605, Wire(340, 233, 1500002, 2, 777))!;
Check((int)deploy["ct"]! == 605 && (int)deploy["c"]!["base"]!["t"]! == 777 && (int)deploy["c"]!["d"]! == 1500002
    && (int)deploy["c"]!["i"]! == 2 && (int)deploy["c"]!["x"]! == 340 && (int)deploy["c"]!["y"]! == 233,
    "605 deploy transcodes [x][y][gid][boat][subTick] -> {ct,c:{base:{t},d,i,x,y}}");
var spell = (JObject)Invoke("BuildCommandJson", 604, Wire(19, 88, 26000016, 900))!;
Check((int)spell["ct"]! == 604 && (int)spell["c"]!["d"]! == 26000016 && (int)spell["c"]!["x"]! == 19
    && (int)spell["c"]!["y"]! == 88 && (int)spell["c"]!["base"]!["t"]! == 900 && spell["c"]!["i"] == null,
    "604 spell transcodes [x][y][gid][subTick] with no boat field");
var ability = (JObject)Invoke("BuildCommandJson", 606, Wire(1234))!;
Check((int)ability["ct"]! == 606 && (int)ability["c"]!["base"]!["t"]! == 1234 && ability["c"]!["d"] == null,
    "606 hero ability transcodes [subTick] alone");
Check(Invoke("BuildCommandJson", 605, Wire(1, 2, 3, 4)) == null && Invoke("BuildCommandJson", 604, Wire(1, 2, 3, 4, 5)) == null
    && Invoke("BuildCommandJson", 606, Wire(1, 2)) == null,
    "wrong-length command payloads are rejected, never half-decoded");
Check(Invoke("BuildCommandJson", 603, Wire(1)) == null, "603 EndCombat stays unrecorded (end_tick carries the battle end)");

// The live-loss regression: the in-flight recording must ride the Device
// (like PendingBattleIsCoop), not a static table - a real coop battle lost
// its ConditionalWeakTable entry between AttackCoopBase and GoHome while the
// Device itself survived those very messages, so Begin -> Capture -> Finish
// must be one chain through device.PendingCoopRecording.
{
    var recDevice = RuntimeHelpers.GetUninitializedObject(Type("UCS.Packets.Device"));
    var coopAvatar = RuntimeHelpers.GetUninitializedObject(Type("UCS.Logic.ClientAvatar"));
    var coopLevel = RuntimeHelpers.GetUninitializedObject(Type("UCS.Logic.Level"));
    coopLevel.GetType().GetField("Avatar", flags)!.SetValue(coopLevel, coopAvatar);
    recDevice.GetType().GetField("Player", flags)!.SetValue(recDevice, coopLevel);
    var coopAlliance = RuntimeHelpers.GetUninitializedObject(Type("UCS.Logic.Clan.Alliance"));
    var liveBase = RuntimeHelpers.GetUninitializedObject(Type("UCS.Logic.Clan.CoopBase"));
    foreach (var f in liveBase.GetType().GetFields(flags))
        if (f.Name.EndsWith("LevelJson"))
            f.SetValue(liveBase, "{\"seed\":7,\"buildings\":[],\"obstacles\":[],\"traps\":[],\"decos\":[]}");
    Check(Get(recDevice, "PendingCoopRecording") == null, "a fresh device carries no coop recording");
    Invoke("Begin", recDevice, coopAlliance, liveBase);
    var armed = Get(recDevice, "PendingCoopRecording");
    Check(armed != null, "Begin arms the recording on the device itself");
    Invoke("Capture", recDevice, 900, 604, Wire(19, 88, 26000016, 900));
    Invoke("Capture", recDevice, 950, 603, Wire(950)); // EndCombat: ignored, never stored
    var liveCmds = (System.Collections.IList)Get(armed, "Commands")!;
    Check(liveCmds.Count == 1 && (int)((JObject)liveCmds[0]!)["ct"]! == 604,
        "Capture appends the spell command to the device's own recording");
    Check((int)Get(armed, "LastSubTick")! == 950, "Capture tracks the battle's max sub-tick (EndCombat advances the clock without being stored)");
    var finished = Invoke("Finish", recDevice, false);
    Check(Get(recDevice, "PendingCoopRecording") == null,
        "Finish consumes the recording and clears the device field");
    Check(finished != null && finished.GetType().Name == "CoopAttackStreamEntry",
        "a spells-only softening run stores (any recorded action counts - the live log's 3x CastSpell, 0 deploys battle)");
    Invoke("Begin", recDevice, coopAlliance, liveBase);
    Check(Invoke("Finish", recDevice, false) == null && Get(recDevice, "PendingCoopRecording") == null,
        "a zero-command visit (scout-out / abort) stores nothing, broadcasts nothing and still clears the field");
}

// The attacker JSON builder must survive an uninitialized avatar (null slot
// lists): Finish can run on a recording whose Begin saw a stripped player.
var bare = (JObject)Invoke("BuildAttackerJson", RuntimeHelpers.GetUninitializedObject(Type("UCS.Logic.ClientAvatar")), null)!;
Check(((JArray)bare["units"]!).Count == 0 && ((JArray)bare["unit_upgrades"]!).Count == 0
    && ((JArray)bare["resources"]!).Count == 4 && bare["hid"]!.Type == JTokenType.Integer,
    "attacker JSON null-guards an uninitialized avatar (empty slot lists, resources still 4 slots)");

// A recording as Begin + Capture leave it after two commands, max sub-tick 900.
var recordingType = Type("UCS.Logic.Manager.CoopReplayManager+Recording");
object recording = RuntimeHelpers.GetUninitializedObject(recordingType);
foreach (var (name, value) in new (string, object)[]
{
    ("AllianceId", 1L), ("MissionId", 22), ("BaseId", 3), ("TileIndex", 4), ("BaseName", "Power Cell"),
    ("AttackerScore", 4321), ("AttackerTownHall", 61), ("LastSubTick", 900), ("BaseLevelFile", "layout/factory.level"),
})
    recordingType.GetField(name, flags)!.SetValue(recording, value);
recordingType.GetField("LevelJson", flags)!.SetValue(recording,
    "{\"seed\":42,\"buildings\":[{\"data\":1000003,\"lvl\":8,\"x\":5,\"y\":5}],\"obstacles\":[],\"traps\":[],\"decos\":[]}");
recordingType.GetField("AttackerJson", flags)!.SetValue(recording, new JObject { ["name"] = "Kestrel", ["hid"] = 410026L });
var recorded = (System.Collections.IList)Activator.CreateInstance(recordingType.GetField("Commands", flags)!.FieldType)!;
recorded.Add(deploy);
recorded.Add(spell);
recordingType.GetField("Commands", flags)!.SetValue(recording, recorded);

var replay = (JObject)Invoke("BuildReplayJson", recording)!;
// base_level must be the coop base's own island terrain, never the generator
// json (crash in the replay loader's LogicClientHome) and never a player
// island (the recorded coordinates address the coop map's tiles, and a null
// LogicTileMap::getTile aborts command playback).
Check((string)replay["base_level"]! == "layout/factory.level",
    "replay base_level is the recorded coop terrain (generate json crashes, player island aborts playback)");
recordingType.GetField("BaseLevelFile", flags)!.SetValue(recording, "");
replay = (JObject)Invoke("BuildReplayJson", recording)!;
Check((string)replay["base_level"]! == "layout/harbor.level",
    "an unrecorded terrain falls back to the harbor default");
Check((int)replay["level"]!["match_type"]! == 1 && (int)replay["level"]!["extraSpell"]! == 26000003 && (int)replay["level"]!["seed"]! == 42,
    "level block carries the fixture constants (match_type 1, extraSpell = stock Stun, level seed)");
Check(((JArray)replay["level"]!["buildings"]!).Count == 1, "level buildings carried over from the coop base json");
Check((int)replay["end_tick"]! == 1300 && (int)replay["prep_skip"]! == 37, "end_tick = last sub-tick + slack, prep_skip matches the fixtures");
Check(((JArray)replay["cmd"]!).Count == 2 && (int)replay["cmd"]![0]!["ct"]! == 605, "cmd array keeps the transcoded commands in order");
Check((int)replay["vp"]! == 4321 && (bool)replay["er"]! == false && (bool)replay["merc"]! == false, "vp/flags come from the recording");
Check((long)replay["hid"]! == 410026L, "replay hid mirrors the attacker");
Check((string)replay["defender"]!["name"]! == "Power Cell" && (int)replay["defender"]!["townhall_level"]! == 9,
    "defender synthesized from the level (max building lvl+1) with the base name");

// The battle-log entry must survive the offline queue's exact round-trip:
// SaveToJObject -> AvatarStreamEntryFactory.UniversalLoadAndCreate - including
// the HasReplay/ReplayId pair the View battle gate reads (libg
// BattleLogPopover::isReplayEnabled disables the button whenever the replay id
// is 0 - the live "View battle not available" bug).
object entry = Invoke("BuildLogEntry", recording, null, 123456789L, true)!;
Check(entry.GetType().Name == "CoopAttackStreamEntry", "the battle-log entry is the type-30 coop attack itself");
var entryJson = (JObject)entry.GetType().GetProperty("SaveToJObject", flags)!.GetValue(entry)!;
Check((int)entryJson["StreamEntryType"]! == 30, "log entry serializes as type 30 (the entry the battle log groups by coop tile)");
object recreated = Type("UCS.Logic.StreamEntry.AvatarStreamEntryFactory").GetMethod("UniversalLoadAndCreate", flags)!.Invoke(null, new object[] { entryJson })!;
Check(recreated.GetType().Name == "CoopAttackStreamEntry", "stored entry JSON re-creates as a CoopAttack entry");
var report = Get(recreated, "BattleReport");
Check((bool)Get(report, "HasReplay") && (long)Get(report, "ReplayId") == 123456789L, "BattleReport round-trips HasReplay + the id the 14366 tap sends");
Check((int)Get(recreated, "BaseId")! == 3 && (int)Get(recreated, "MissionId")! == 22 && (long)Get(recreated, "AttackerAvatarID")! == 410026L
    && (string)Get(recreated, "AttackerName")! == "Kestrel" && (int)Get(report, "ReportKey")! == 4,
    "coop fields round-trip and the report key IS the tile (what the sidebar groups by for type 30)");

// Store round-trip + eviction, against the temp-cwd Saves/coop_replays.json.
object store = Invoke("LoadStore")!;
Invoke("StoreReplay", store, recording, 123456789L, replay);
Invoke("SaveStore", store);
var tryLoad = crm.GetMethod("TryLoadReplay", flags)!;
var loadArgs = new object[] { 123456789L, null };
Check((bool)tryLoad.Invoke(null, loadArgs)! && (string)JObject.Parse((string)loadArgs[1]!)["base_level"]! == "layout/harbor.level",
    "stored replay serves back through TryLoadReplay (the Watch path)");
loadArgs = new object[] { 999L, null };
Check(!(bool)tryLoad.Invoke(null, loadArgs)! && loadArgs[1] == null, "unknown replay id reports a miss, not a crash");
for (int i = 0; i < 32; i++)
    Invoke("StoreReplay", store, recording, 2000000L + i, replay);
Invoke("SaveStore", store);
loadArgs = new object[] { 123456789L, null };
Check(!(bool)tryLoad.Invoke(null, loadArgs)!, "alliance replay cap 30 evicts oldest-first (the first stored id is gone)");
loadArgs = new object[] { 2000031L, null };
Check((bool)tryLoad.Invoke(null, loadArgs)!, "newest replay still served after eviction");

// --- stock-csv sanitation: extended-table content must not reach the client -
// The 30.125 swap shrank every table; saves written under the extended set
// hold gids past the stock named-row counts (the extended-only Critter
// Launcher, heroes, abilities) AND levels past the stock level-row counts
// (HQ 25 / boats 24 vs 22 stock levels). SaveSanitizer drops/clamps exactly
// those at load time, before anything encodes them back to the client.
var sanitizer = Type("UCS.Logic.SaveSanitizer");
bool Resolves(int gid, int key) => (bool)sanitizer.GetMethod("Resolves", flags)!.Invoke(null, new object[] { gid, key })!;
Check(Resolves(1000001, 1) && !Resolves(1000127, 1), "buildings: stock rows resolve, the extended-only Critter Launcher does not");
Check(Resolves(4000000, 4) && !Resolves(4000022, 4), "characters: Rifleman resolves, the extended hero slot 22 does not");
Check(Resolves(26000003, 26) && !Resolves(26000016, 26), "spells: stock Stun resolves, the extended SpeedSerum does not");
Check(Resolves(54000006, 54) && !Resolves(54000011, 54), "hero abilities: stock slot 6 resolves, extended slot 11 does not");
Check(!Resolves(275000000, 18) && !Resolves(21000001, 21) && !Resolves(28000000, 28), "client-side id spaces (decos/missions/boats) never claim validity");

var home = JObject.Parse("{\"buildings\":[{\"data\":1000001,\"x\":1,\"y\":1},{\"data\":1000127,\"x\":2,\"y\":2},{\"data\":1000000,\"lvl\":25,\"x\":3,\"y\":3}]," +
    "\"traps\":[{\"data\":12000000,\"x\":3,\"y\":3}],\"obstacles\":[{\"data\":8000000,\"x\":4,\"y\":4}]}");
sanitizer.GetMethod("SanitizeHomeBase", flags)!.Invoke(null, new object[] { home, 410026L });
Check(((JArray)home["buildings"]!).Count == 2 && (int)home["buildings"]![0]!["data"]! == 1000001,
    "home sanitation drops the Critter Launcher and keeps the valid buildings");
Check((int)home["buildings"]![1]!["lvl"]! == 21, "home sanitation clamps HQ lvl 25 to the stock max (22 levels, 0-based 21)");
Check(((JArray)home["traps"]!).Count == 1 && ((JArray)home["obstacles"]!).Count == 1,
    "home sanitation keeps valid traps and obstacles");

var slotType = Type("UCS.Logic.DataSlot");
var slotListType = typeof(System.Collections.Generic.List<>).MakeGenericType(slotType);
System.Collections.IList SlotList(params (int, int)[] pairs)
{
    var l = (System.Collections.IList)Activator.CreateInstance(slotListType)!;
    foreach (var (d, v) in pairs)
        l.Add(Activator.CreateInstance(slotType, d, v)!);
    return l;
}
int DataAt(System.Collections.IList l, int i) => (int)l[i]!.GetType().GetField("Data")!.GetValue(l[i])!;
int ValueAt(System.Collections.IList l, int i) => (int)l[i]!.GetType().GetField("Value")!.GetValue(l[i])!;

// BoatsInfo is positional (boat cargo): invalid cargo empties in place, the
// list pads to 8 - never drops, or refreshBoatUnitDisplay would index past
// the end (the live kkk crash: heroes rode boats 5-7).
var boats = SlotList((4000008, 20), (4000022, 5), (4000000, 19));
var fixedBoats = (System.Collections.IList)sanitizer.GetMethod("FilterBoatCargo", flags)!.Invoke(null,
    new object[] { boats, 410026L })!;
Check(fixedBoats.Count == 8, "boat cargo pads to the 8 boats the map supports");
Check(DataAt(fixedBoats, 0) == 4000008 && ValueAt(fixedBoats, 0) == 20, "valid boat cargo survives untouched (position 0)");
Check(DataAt(fixedBoats, 1) == 4000000 && ValueAt(fixedBoats, 1) == 0, "extended-only cargo empties in place, positions after it stay aligned");

// BoatLevel values clamp into the stock landing_ships level count (22).
var boatLvls = SlotList((28000000, 24), (28000000, 21));
var fixedLvls = (System.Collections.IList)sanitizer.GetMethod("ClampBoatLevels", flags)!.Invoke(null,
    new object[] { boatLvls, 410026L })!;
Check(ValueAt(fixedLvls, 0) == 21 && ValueAt(fixedLvls, 1) == 21, "boat levels clamp to the stock max (lvl 24 -> 21)");

// Unit/spell upgrade levels: drop unresolvable gids, clamp the level value
// (kkk's Zooka 22 vs 21 stock levels).
var unitLvls = SlotList((4000002, 22), (4000022, 5));
var fixedUnits = (System.Collections.IList)sanitizer.GetMethod("FilterUnitLevels", flags)!.Invoke(null,
    new object[] { unitLvls, 4, "CharacterLevel", 410026L })!;
Check(fixedUnits.Count == 1 && DataAt(fixedUnits, 0) == 4000002 && ValueAt(fixedUnits, 0) == 20,
    "unit levels: extended gid dropped, Zooka lvl 22 clamped to the stock max 20");

// Mission refs are key-only on the wire (readDataReference client-side) -
// OOR gids SEGV the client, so they drop.
var missions = SlotList((21000001, 1), (21000200, 1));
var fixedMissions = (System.Collections.IList)sanitizer.GetMethod("FilterClientRefs", flags)!.Invoke(null,
    new object[] { missions, "missions", 21000000, "MissionCompleted", 410026L })!;
Check(fixedMissions.Count == 1 && DataAt(fixedMissions, 0) == 21000001,
    "mission refs: stock mission kept, extended-only mission dropped");

var heroAbil = SlotList((4000014, 54000006), (4000015, 54000011), (4000022, 54000001));
var keptAbil = (System.Collections.IList)sanitizer.GetMethod("FilterHeroSelectedAbilities", flags)!.Invoke(null,
    new object[] { heroAbil, 410026L })!;
Check(keptAbil.Count == 1 && DataAt(keptAbil, 0) == 4000014,
    "HeroSelectedAbilities sanitation requires BOTH the character and the ability to resolve");
Check(!Resolves(4000025, 4), "kkk's saved Commodity_SelectedHero (HeroBerserker) is what the avatar load resets to 0");

Console.WriteLine($"LayoutCommands.Tests: {checks} checks passed");
