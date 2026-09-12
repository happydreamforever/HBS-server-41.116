using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SaveLayoutCommand : Command
{
	internal int CommandEndValue;

	internal int LayoutIndex;

	internal string LayoutName;

	public SaveLayoutCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		LayoutIndex = Reader.ReadInt32();
		LayoutName = Reader.ReadString();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"LayoutIndex -> {LayoutIndex}");
		Logger.WriteDebug("LayoutName -> " + LayoutName);
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");
	}
}
