using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SpeedUpTrainingCommand : Command
{
	internal int BuildingIndex;

	internal int CommandEndValue;

	public SpeedUpTrainingCommand(Reader Reader, Device Device, int ID)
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
		Console.WriteLine($"ID -> {BuildingIndex}");
		Console.WriteLine($"CommandEndValue -> {CommandEndValue}");
	}
}
