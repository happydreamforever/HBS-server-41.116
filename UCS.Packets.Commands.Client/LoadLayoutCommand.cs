using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class LoadLayoutCommand : Command
{
	internal int CommandEndValue;

	internal int LayoutIndex;

	public LoadLayoutCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		LayoutIndex = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"LayoutIndex -> {LayoutIndex}");
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");
	}
}
