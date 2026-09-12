using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SavePresetCommand : Command
{
	internal int CommandEndValue;

	internal int PresetIndex;

	internal string PresetName;

	public SavePresetCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		PresetIndex = Reader.ReadInt32();
		PresetName = Reader.ReadString();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"PresetIndex -> {PresetIndex}");
		Logger.WriteDebug("PresetName -> " + PresetName);
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");
	}
}
