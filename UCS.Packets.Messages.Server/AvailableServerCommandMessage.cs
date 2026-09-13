using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

/// <summary>
/// Replacement for the inspected HBS class. Message 24111 has one forceExecute byte,
/// not the three FF bytes emitted by the old implementation.
/// </summary>
internal class AvailableServerCommandMessage : Message
{
	internal Command server_command;
	internal bool ForceExecute = true;

	public AvailableServerCommandMessage(Device client)
		: base(client)
	{
		Identifier = 24111;
	}

	internal void EncodePayload()
	{
		server_command.Encode();
		Data.AddInt(server_command.Identifier);
		Data.AddRange(server_command.Data);
		Data.AddBool(ForceExecute);
	}

	internal override void Encode()
	{
		EncodePayload();
	}
}
