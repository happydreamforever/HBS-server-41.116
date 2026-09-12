using UCS.Packets.Messages.Client;

namespace UCS.Packets.Messages.Server;

internal class KeepAliveOkMessage : Message
{
	public KeepAliveOkMessage(Device client, KeepAliveMessage cka)
		: base(client)
	{
		Identifier = 20108;
	}
}
