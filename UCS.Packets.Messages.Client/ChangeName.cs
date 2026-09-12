using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Commands.Server;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class ChangeName : Message
{
	internal string Name;

	internal bool NameSetByUser;

	public ChangeName(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		Name = Reader.ReadString();
		NameSetByUser = Reader.ReadBoolean();
	}

	internal override void Process()
	{
		Device.Player.Avatar.AvatarName = Name;
		Device.Player.Avatar.NameSetByUser = NameSetByUser;
		Logger.WriteDebug("ChangeName.Name          -> " + Name);
		Logger.WriteDebug($"ChangeName.NameSetByUser -> {NameSetByUser}");
		new AvailableServerCommandMessage(Device)
		{
			server_command = new ChangeAvatarNameCommand(Device)
			{
				AvatarName = Name
			}
		}.Send();
	}
}
