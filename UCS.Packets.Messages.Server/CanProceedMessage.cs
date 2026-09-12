namespace UCS.Packets.Messages.Server;

internal class CanProceedMessage : Message
{
	public CanProceedMessage(Device client)
		: base(client)
	{
		Identifier = 24117;
	}

	internal override void Encode()
	{
	}
}
