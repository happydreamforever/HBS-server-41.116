namespace UCS.Packets.Messages.Server;

internal class ForceDisconnectMessage : Message
{
	public ForceDisconnectMessage(Device client)
		: base(client)
	{
		Identifier = 24131;
	}

	internal override void Encode()
	{
	}
}
