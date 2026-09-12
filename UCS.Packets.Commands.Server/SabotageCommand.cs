using System;
using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

internal class SabotageCommand : Command
{
	internal int DataId;

	internal int UnknownInt;

	public SabotageCommand(Device Device)
		: base(Device)
	{
		Identifier = 9;
	}

	public SabotageCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 9;
	}

	internal override void Decode()
	{
		DataId = Reader.ReadInt32();
		UnknownInt = Reader.ReadInt32();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddInt(DataId);
		Data.AddInt(UnknownInt);
		base.Encode();
	}

	internal override void Process()
	{
		Console.WriteLine($"DataId          -> {DataId}");
		Console.WriteLine($"UnknownInt      -> {UnknownInt}");
	}
}
