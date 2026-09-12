using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class ServerErrorMessage : Message
{
	internal int Reason;

	public ServerErrorMessage(Device client, int Reason)
		: base(client)
	{
		Identifier = 24115;
		this.Reason = Reason;
	}

	internal override void Encode()
	{
		Data.AddInt(Reason);
	}
}
