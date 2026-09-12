using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class LoadPresetCommand : Command
{
	internal int CommandEndValue;

	internal int PresetIndex;

	internal bool IsInstant;

	public LoadPresetCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		PresetIndex = Reader.ReadInt32();
		IsInstant = Reader.ReadBoolean();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"PresetIndex -> {PresetIndex}");
		Logger.WriteDebug($"IsInstant -> {IsInstant}");
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");
	}
}
