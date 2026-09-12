using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class CancelUnitProductionCommand : Command
{
	internal int ObjectIndex;

	internal int CommandEndValue;

	public CancelUnitProductionCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		ObjectIndex = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"ObjectIndex -> {ObjectIndex}");
		Console.WriteLine($"CommandEndValue -> {CommandEndValue}");
	}
}
