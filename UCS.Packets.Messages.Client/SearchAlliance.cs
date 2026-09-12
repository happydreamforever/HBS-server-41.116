using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Clan;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class SearchAlliance : Message
{
	internal string Name;

	public SearchAlliance(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		Name = Reader.ReadString();
	}

	internal override void Process()
	{
		new AllianceListMessage(Device)
		{
			SearchTerm = Name ?? "",
			Alliances = AllianceManager.Search(Name)
		}.Send();
	}
}
