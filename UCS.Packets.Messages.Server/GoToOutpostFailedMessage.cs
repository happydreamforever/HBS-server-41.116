using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class GoToOutpostFailedMessage : Message
{
	public GoToOutpostFailedMessage(Device client)
		: base(client)
	{
		Identifier = 24110;
	}

	internal override void Encode()
	{
		Data.AddInt(0);
	}
}
