using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class ClearMegabaseBattleResultCommand : Command
{
	internal int UnknownInt;

	internal new int ExecuteSubTick;

	public ClearMegabaseBattleResultCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
		Identifier = 585;
	}

	internal override void Decode()
	{
		UnknownInt = Reader.ReadInt32();
		ExecuteSubTick = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"UnknownInt -> {UnknownInt}");
		Console.WriteLine($"ExecuteSubTick -> {ExecuteSubTick}");
	}
}
