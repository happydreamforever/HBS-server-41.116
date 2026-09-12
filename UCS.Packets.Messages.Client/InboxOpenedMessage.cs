using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class InboxOpenedMessage : Message
{
	public InboxOpenedMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
	}

	internal override void Process()
	{
		new InboxListMessage(Device).Send();
	}
}
