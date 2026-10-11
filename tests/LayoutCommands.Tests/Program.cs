using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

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

// Mirrors the ExecuteCommandsMessage.Process loop over one command batch.
List<object> Run(byte[] stream, int count)
{
    var reader = Activator.CreateInstance(Type("UCS.Helpers.Binary.Reader"), stream)!;
    var decoded = new List<object>();
    for (int i = 0; i < count; i++)
    {
        int id = (int)Call0(reader, "ReadInt32")!;
        if (!factory.ContainsKey(id))
            throw new Exception($"Command {id} has not been handled");
        var command = Activator.CreateInstance(factory[id], reader, device, id)!;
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

// --- the preset pair, including the byte-sized flag ---------------------------
var preset = SavePreset(1, emoji).Concat(LoadPreset(1, true)).ToArray();
commands = Run(preset, 2);
Check((string)Get(commands[0], "PresetName") == emoji, $"SavePreset name round-trips UTF-8 ({emoji})");
Check((bool)Get(commands[1], "IsInstant"), "LoadPreset reads its byte flag, not an int");

// --- a mixed batch: three commands, exact consumption ------------------------
var mixed = LoadLayout(0).Concat(SaveLayout(0, "ascii")).Concat(SaveLayout(5, chinese)).ToArray();
commands = Run(mixed, 3);
Check((string)Get(commands[1], "LayoutName") == "ascii", "ASCII name still decodes");
Check((string)Get(commands[2], "LayoutName") == chinese, "Chinese name decodes in the same batch as ASCII");

Console.WriteLine($"LayoutCommands.Tests: {checks} checks passed");
