using System;
using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

internal class ChangeAllianceRoleCommand : Command
{
	internal long AllianceId;

	internal int AllianceRole;

	public ChangeAllianceRoleCommand(Device Device)
		: base(Device)
	{
		Identifier = 6;
	}

	public ChangeAllianceRoleCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 6;
	}

	internal override void Decode()
	{
		AllianceId = Reader.ReadInt64();
		AllianceRole = Reader.ReadInt32();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddLong(AllianceId);
		Data.AddInt(AllianceRole);
		Data.AddInt(123);
		base.Encode();
	}

	internal override void Process()
	{
		Console.WriteLine($"ChangeAllianceRoleCommand.AllianceId  -> {AllianceId}");
		Console.WriteLine($"ChangeAllianceRoleCommand.AllianceRole-> {AllianceRole}");
	}
}
