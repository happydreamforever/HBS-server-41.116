using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class AvailableServerCommandMessage : Message
{
	internal Command server_command;

	internal bool ForceExecute;

	public AvailableServerCommandMessage(Device client)
		: base(client)
	{
		Identifier = 24111;
	}

	internal override void Encode()
	{
		server_command.Encode();
		Data.AddInt(server_command.Identifier);
		Data.AddRange(server_command.Data);
		Data.AddBool(ForceExecute);
	}
}
