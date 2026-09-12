using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SpawnBottleCommand : Command
{
	internal int ChainID;

	internal int BottleClickCount;

	public SpawnBottleCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		ChainID = Reader.ReadInt32();
		BottleClickCount = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"ChainID: {ChainID}");
		Console.WriteLine($"BottleClickCount: {BottleClickCount}");
	}
}
