using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class TrainAllCommand : Command
{
	internal byte value1;

	internal int value2;

	public TrainAllCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		value1 = Reader.ReadByte();
		value2 = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"value1(byte) -> {value1}");
		Console.WriteLine($"value2(int) -> {value2}");
	}
}
