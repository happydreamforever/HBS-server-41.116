using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class MaintenanceInboundMessage : Message
{
	internal int SecondsUntilMaintenance;

	public MaintenanceInboundMessage(Device client)
		: base(client)
	{
		Identifier = 20171;
	}

	internal override void Encode()
	{
		Data.AddInt(SecondsUntilMaintenance);
	}
}
