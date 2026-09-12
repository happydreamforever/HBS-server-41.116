using System;
using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

internal class DiamondsAddedCommand : Command
{
	internal bool Free;

	internal int Amount;

	internal int GlobalPackageId;

	public DiamondsAddedCommand(Device Device)
		: base(Device)
	{
		Identifier = 5;
	}

	public DiamondsAddedCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 5;
	}

	internal override void Decode()
	{
		Free = Reader.ReadBoolean();
		Amount = Reader.ReadInt32();
		GlobalPackageId = Reader.ReadInt32();
		Reader.ReadInt32();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddBool(Free);
		Data.AddInt(Amount);
		Data.AddInt(GlobalPackageId);
		Data.AddInt(123);
		base.Encode();
	}

	internal override void Process()
	{
		Console.WriteLine($"DiamondsAddedCommand.Free            -> {Free}");
		Console.WriteLine($"DiamondsAddedCommand.Amount          -> {Amount}");
		Console.WriteLine($"DiamondsAddedCommand.GlobalPackageId -> {GlobalPackageId}");
	}
}
