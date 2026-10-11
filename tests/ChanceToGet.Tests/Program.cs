using System.Reflection;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;

// Run from the server repository after building HBS.csproj in Release.
// All mutable state goes to a temporary directory; real Saves/Config are untouched.
string root = Directory.GetCurrentDirectory();
string temp = Path.Combine(Path.GetTempPath(), "chance-to-get-" + Guid.NewGuid());
Directory.CreateDirectory(Path.Combine(temp, "Config"));
Directory.CreateDirectory(Path.Combine(temp, "Logs"));
Directory.CreateDirectory(Path.Combine(temp, "Saves", "level"));
Directory.CreateDirectory(Path.Combine(temp, "Saves", "pp"));
Directory.CreateDirectory(Path.Combine(temp, "Gamefiles", "csv"));
foreach (string file in Directory.GetFiles(Path.Combine(root, "Gamefiles", "csv")))
    File.Copy(file, Path.Combine(temp, "Gamefiles", "csv", Path.GetFileName(file)));
File.Copy(Path.Combine(root, "Config", "server.properties"), Path.Combine(temp, "Config", "server.properties"));
var pp = JObject.Parse(File.ReadAllText(Path.Combine(root, "Gamefiles", "starting_pp.json")));
pp["PlayerID"] = 100026; pp["PlayerName"] = "Packet fixture"; pp["HQLevel"] = 25;
pp["Level"] = 55; pp["Exp"] = 0;
File.WriteAllText(Path.Combine(temp, "Saves", "pp", "100026.json"), pp.ToString());
string homeJson = File.ReadAllText(Path.Combine(root, "Gamefiles", "level", "starting_home.json"));
Directory.SetCurrentDirectory(temp);
var asm = Assembly.Load("HBS");
const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
Type Type(string name) => asm.GetType(name, true);
object Call(object obj, string name, params object[] values) => obj.GetType().GetMethod(name, flags).Invoke(obj, values);
void Set(object obj, string name, object value)
{
    if (obj.GetType().GetField(name, flags) is { } field) field.SetValue(obj, value);
    else obj.GetType().GetProperty(name, flags).SetValue(obj, value);
}
object Get(object obj, string name) => obj.GetType().GetField(name, flags) is { } field
    ? field.GetValue(obj) : obj.GetType().GetProperty(name, flags).GetValue(obj);
object Empty(string name) => RuntimeHelpers.GetUninitializedObject(Type(name));
Type("UCS.Helpers.ConfigurationManager").GetMethod("Initialize").Invoke(null, null);
Activator.CreateInstance(Type("UCS.Core.CSVManager"), true);
var home = Empty("UCS.Logic.Manager.HomeBaseManager");
Set(home, "jsonObject", JObject.Parse(homeJson));
var avatar = Activator.CreateInstance(Type("UCS.Logic.ClientAvatar"), true);
Set(avatar, "homeBaseManager", home);
Call(avatar, "LoadFromJSONHBSimple", 100026L, "fixture");
Set(home, "Avatar", avatar);
var visit = Activator.CreateInstance(Type("UCS.Logic.Manager.TraderVisit"), true);
Set(visit, "Start", 1L); Set(visit, "End", 2147483647L); Set(visit, "OfferSet", 3); Set(visit, "HqLevel", 25);
Set(avatar, "Trader", visit);
var level = Empty("UCS.Logic.Level"); Set(level, "Avatar", avatar);
var device = Empty("UCS.Packets.Device"); Set(device, "Player", level);
// Invoke real production Decode/Credit/settlement with network delivery omitted.
int checks = 0;
void Check(bool ok, string why) { if (!ok) throw new Exception(why); checks++; }
object ReadReport(int won = 1, int tile = 512, int intel = 0, int eligible = 0,
    int stones = 3, int parts = 1, int extraVp = 0, int tick = 1000, int marker = 0x43475401)
{
    int[] words = new int[24];
    words[0] = marker; words[1] = tile; words[2] = won; words[3] = tick;
    words[4] = intel; words[5] = eligible; words[6] = extraVp;
    words[7] = stones; words[7 + 5] = 1; words[7 + 16] = parts;
    byte[] wire = new byte[words.Length * 4];
    for (int i = 0; i < words.Length; i++)
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(wire.AsSpan(i * 4), words[i]);
    object reader = Activator.CreateInstance(Type("UCS.Helpers.Binary.Reader"), flags, null, new object[] { wire }, null);
    return Type("UCS.Logic.Manager.BattleBonusLoot").GetMethod("Read", flags).Invoke(null, new[] { reader });
}
void Arm(bool npc = true)
{
    Set(device, "PlayerState", Enum.Parse(Type("UCS.Logic.Enums.State"), "IN_BATTLE"));
    Set(device, "PendingBattleTargetId", npc ? 512L : 123456L);
    Set(device, "PendingBattleIsNpc", npc); Set(device, "PendingBattleBonusEligible", true);
    Set(device, "PendingBattleIsHammermanDefence", false);
}
var report = ReadReport(); Check(report != null, "valid native report rejected");
int Seed() => (int)Type("UCS.Core.NpcBaseGenerationManager").GetMethod("SeedFor", flags).Invoke(null, new object[] { 512L });
int initialSeed = Seed();
Arm(); int before = (int)Get(avatar, "Resource_CommonPiece");
Call(report, "Credit", device);
Check((int)Get(avatar, "Resource_CommonPiece") == before + 3, "stone roll was lost or rerolled");
Check((int)Get(avatar, "Resource_EpicPieceIce") > 0, "color/tier mapping wrong");
Check((int)Get(avatar, "Resource_ProtoPart4") > 0, "prototype global id mapping wrong");
// Actual private GoHome settlement: persist, clear pending, normal-resource caps.
object message = Activator.CreateInstance(Type("UCS.Packets.Messages.Client.GoHomeMessage"), flags, null,
    new object[] { device, null }, null);
Set(avatar, "Resource_Resource1", 0); Set(avatar, "Cap_Resource1", 50);
Call(message, "SettleNpcAttackBattle", true);
Check(Seed() != initialSeed && File.Exists("Config/npc_base_generation.json"), "victory did not advance/save encounter seed");
Check((int)Get(avatar, "Resource_Resource1") == 50, "victory resource cap ignored");
Check(!(bool)Call(report, "Matches", device), "repeat Return can claim twice");
before = (int)Get(avatar, "Resource_CommonPiece"); Call(report, "Credit", device);
Check((int)Get(avatar, "Resource_CommonPiece") == before, "duplicate granted loot");
var saved = JObject.Parse(File.ReadAllText("Saves/pp/100026.json"));
Check(saved["Resources"].Value<int>("CommonPiece") == before, "drop missing from save");
Arm(); Call(ReadReport(won: 0), "Credit", device);
int seedAfterWin = Seed();
Set(avatar, "Resource_Resource1", 0); Call(message, "SettleNpcAttackBattle", false);
Check(Seed() == seedAfterWin, "loss changed encounter seed");
Check((int)Get(avatar, "Resource_CommonPiece") == before && (int)Get(avatar, "Resource_Resource1") == 0,
    "loss granted victory loot");
foreach (object bad in new[] { ReadReport(stones: -1), ReadReport(parts: 2), ReadReport(won: 2),
    ReadReport(tick: 0), ReadReport(marker: 0), ReadReport(intel: 1) })
    Check(bad == null, "invalid report accepted");
Arm(); Check(!(bool)Call(ReadReport(tile: 513), "Matches", device), "wrong NPC tile accepted");
Set(device, "PendingBattleBonusEligible", false);
Check(!(bool)Call(report, "Matches", device), "scout/operation/outpost eligible");
Arm(); Set(device, "PendingBattleIsHammermanDefence", true);
Check(!(bool)Call(report, "Matches", device), "Hammerman entered ordinary bonus settlement");
Arm(false); Check((bool)Call(report, "Matches", device), "armed PvP result rejected");
Set(device, "PendingBattleTargetId", 100026L);
Check(!(bool)Call(report, "Matches", device), "self-attack eligible");
// Real alliance persistence and real counted avatar commodity encoding.
var founder = new UCS.Logic.Clan.AllianceMember { AvatarId = 100026, Name = "Fixture", Role = 2 };
var alliance = UCS.Logic.Clan.AllianceManager.Create("Fixture", "", 0, 0, 0, false, founder);
Set(avatar, "AllianceId", alliance.AllianceId);
Arm(); Call(ReadReport(eligible: 1, parts: 0, stones: 0), "Credit", device);
Check((int)Get(avatar, "IntelMisses") == 1, "miss counter did not advance");
Call(ReadReport(intel: 1, eligible: 1, parts: 0, stones: 0), "Credit", device);
Check((int)Get(avatar, "IntelMisses") == 0 && alliance.Intel == 1 && founder.CollectedIntel == 1,
    "Intel/pity reset not persisted to task force");
var allianceSave = JArray.Parse(File.ReadAllText("Config/alliances.json"));
Check(allianceSave[0].Value<int>("Intel") == 1, "Intel disappeared on save");
Set(avatar, "ExtraVpCollected", 0); int score = (int)Get(avatar, "m_vScore");
Call(ReadReport(extraVp: 1, parts: 0, stones: 0), "Credit", device);
Check((int)Get(avatar, "ExtraVpCollected") == 1 && (int)Get(avatar, "m_vScore") == score + 1,
    "bonus VP/quota not preserved");
Type("UCS.Logic.Manager.VictoryPointManager").GetMethod("PersistAvatar", flags).Invoke(null, new[] { avatar });
saved = JObject.Parse(File.ReadAllText("Saves/pp/100026.json"));
Check(saved.Value<int>("IntelMisses") == 0 && saved.Value<int>("ExtraVpCollected") == 1,
    "battle counters missing from persistent avatar");
List<byte> Bytes(params int[] ints)
{
    var b = new List<byte>();
    foreach (int x in ints) b.AddRange(new[] { (byte)(x >> 24), (byte)(x >> 16), (byte)(x >> 8), (byte)x });
    return b;
}
int ReadAt(List<byte> b, int p) => System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(b.ToArray().AsSpan(p));
object Decode(params int[] words)
{
    byte[] wire = new byte[] { 0 }.Concat(Bytes(words)).ToArray();
    object reader = Activator.CreateInstance(Type("UCS.Helpers.Binary.Reader"), flags, null, new object[] { wire }, null);
    object goHome = Activator.CreateInstance(Type("UCS.Packets.Messages.Client.GoHomeMessage"), flags, null,
        new object[] { device, reader }, null);
    Call(goHome, "Decode"); return goHome;
}
int[] validWords = new int[24]; validWords[0] = 0x43475401;
validWords[1] = 512; validWords[2] = 1; validWords[3] = 1000;
Check(Get(Decode(validWords), "BonusLoot") != null, "real 14101 decode lost report");
Check(Get(Decode(), "BonusLoot") == null, "bool-only Return became a reward");
Check((int)Get(Decode(0x484d4402, 0, 1000), "HammermanResultMarker") == 0x484d4402,
    "existing Hammerman report decode changed");
var counters = (List<byte>)Call(avatar, "EncodeBattleCounter", Bytes(0, 0, 2), 17000006, 4);
Check(ReadAt(counters, 8) == 3 && ReadAt(counters, 12) == 17000006 && ReadAt(counters, 16) == 4,
    "clean avatar counter insertion corrupts boundary");
counters = (List<byte>)Call(avatar, "EncodeBattleCounter", counters, 17000006, 7);
Check(counters.Count == 20 && ReadAt(counters, 16) == 7, "runtime counter not updated in place");
var populated = (List<byte>)Call(avatar, "EncodeBattleCounter", Bytes(1, 10000000, 2, 0, 3, 17000003, 19), 17000006, 4);
Check(ReadAt(populated, 16) == 4 && ReadAt(populated, 28) == 17000006,
    "nonempty hero list changed custom-commodity offset");
// Regeneration changes the map's native seed; scouting itself never advances it.
int seed = (int)Type("UCS.Core.NpcBaseGenerationManager").GetMethod("SeedFor", flags).Invoke(null, new object[] { 512L });
int sameSeed = (int)Type("UCS.Core.NpcBaseGenerationManager").GetMethod("SeedFor", flags).Invoke(null, new object[] { 512L });
Check(seed == sameSeed && seed != 0, "scout/attack seed unstable or constant zero");
Console.WriteLine($"PASS: {checks} production reward/persistence checks; all files confined to {temp}");
Directory.SetCurrentDirectory(root);
Directory.Delete(temp, true);
