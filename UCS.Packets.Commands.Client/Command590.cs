using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class Command590 : Command
{
	internal int value1;

	public Command590(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		value1 = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"Command590 value -> {value1}");
	}
}
