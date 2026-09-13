using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class CollectResourceShipCommand : Command
{
	internal int ObjectIndex;

	internal int AlwaysZero;

	internal int CommandEndValue;

	public CollectResourceShipCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		ObjectIndex = Reader.ReadInt32();
		AlwaysZero = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"ObjectIndex -> {ObjectIndex}");
		Logger.WriteDebug($"AlwaysZero -> {AlwaysZero}");
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");
	}
}
