using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class ShutdownStartedMessage : Message
{
	internal int SecondsUntilShutdown;

	public ShutdownStartedMessage(Device client)
		: base(client)
	{
		Identifier = 20161;
	}

	internal override void Encode()
	{
		Data.AddInt(SecondsUntilShutdown);
	}
}
