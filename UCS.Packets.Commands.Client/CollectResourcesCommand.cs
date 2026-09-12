using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class CollectResourcesCommand : Command
{
	internal int BuildingIndex;

	internal int CommandEndValue;

	public CollectResourcesCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		BuildingIndex = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"BuildingIndex -> {BuildingIndex}");
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");
	}
}
