using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class ClaimTreasureCommand : Command
{
	internal int TileIndex;

	internal new int ExecuteSubTick;

	public ClaimTreasureCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
		Identifier = 592;
	}

	internal override void Decode()
	{
		TileIndex = Reader.ReadInt32();
		ExecuteSubTick = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"TileIndex -> {TileIndex}");
		Console.WriteLine($"ExecuteSubTick -> {ExecuteSubTick}");
	}
}
