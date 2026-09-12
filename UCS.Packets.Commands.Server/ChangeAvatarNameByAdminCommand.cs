using System;
using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

internal class ChangeAvatarNameByAdminCommand : Command
{
	internal string AvatarName;

	public ChangeAvatarNameByAdminCommand(Device Device)
		: base(Device)
	{
		Identifier = 10;
	}

	public ChangeAvatarNameByAdminCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 10;
	}

	internal override void Decode()
	{
		AvatarName = Reader.ReadString();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddString(AvatarName);
		Data.AddInt(123);
		base.Encode();
	}

	internal override void Process()
	{
		Device.Player.Avatar.AvatarName = AvatarName;
		Console.WriteLine("ChangeAvatarNameCommand.AvatarName -> " + AvatarName);
	}
}
