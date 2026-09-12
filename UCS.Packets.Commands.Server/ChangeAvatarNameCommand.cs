using System;
using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

internal class ChangeAvatarNameCommand : Command
{
	internal string AvatarName;

	public ChangeAvatarNameCommand(Device Device)
		: base(Device)
	{
		Identifier = 3;
	}

	public ChangeAvatarNameCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 3;
	}

	internal override void Decode()
	{
		AvatarName = Reader.ReadString();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddString(AvatarName);
		base.Encode();
	}

	internal override void Process()
	{
		Console.WriteLine("ChangeAvatarNameCommand.AvatarName -> " + AvatarName);
	}
}
