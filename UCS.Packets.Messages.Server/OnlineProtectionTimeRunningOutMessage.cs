using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class OnlineProtectionTimeRunningOutMessage : Message
{
	public OnlineProtectionTimeRunningOutMessage(Device client)
		: base(client)
	{
		Identifier = 24130;
	}

	internal override void Encode()
	{
		Data.AddInt(250);
		Data.AddInt(1000);
	}
}
