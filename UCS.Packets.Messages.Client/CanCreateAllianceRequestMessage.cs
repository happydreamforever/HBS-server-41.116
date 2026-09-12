using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class CanCreateAllianceRequestMessage : Message
{
	public CanCreateAllianceRequestMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
	}

	internal override void Process()
	{
		// Reply with CanCreateAllianceResponse (24356); its single int comes from
		// Config/test_values.json -> CanCreateAllianceResponseMessage_test
		// (0 = allowed, -1 = denied, >0 = cooldown).
		new CanCreateAllianceResponseMessage(Device).Send();
	}
}
