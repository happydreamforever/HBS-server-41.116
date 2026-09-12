using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class BuyResourceToUpgradeCommand : Command
{
	internal int value1;

	internal int value2;

	internal int value3;

	internal int value4;

	internal int value5;

	public BuyResourceToUpgradeCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		value1 = Reader.ReadInt32();
		value2 = Reader.ReadInt32();
		value3 = Reader.ReadInt32();
		value4 = Reader.ReadInt32();
		value5 = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"value1 -> {value1}");
		Console.WriteLine($"value2 -> {value2}");
		Console.WriteLine($"value3 -> {value3}");
		Console.WriteLine($"value4 -> {value4}");
		Console.WriteLine($"value5 -> {value5}");
	}
}
