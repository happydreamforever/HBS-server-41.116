using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Clan;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class AskForJoinableAlliancesListMessage : Message
{
	public AskForJoinableAlliancesListMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Process()
	{
		new JoinableAllianceListMessage(Device)
		{
			Alliances = AllianceManager.All()
		}.Send();
	}
}
