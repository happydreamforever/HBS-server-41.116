using UCS.Logic.Clan.StreamEntry;

namespace UCS.Packets.Messages.Server;

internal class AllianceStreamEntryMessage : Message
{
	internal AllianceStreamEntry Entry;

	public AllianceStreamEntryMessage(Device client)
		: base(client)
	{
		Identifier = 24312;
	}

	internal override void Encode()
	{
		Data.AddRange(Entry.Encode);
	}
}
