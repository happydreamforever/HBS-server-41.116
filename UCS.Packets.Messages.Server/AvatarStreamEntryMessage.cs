using UCS.Logic.StreamEntry;

namespace UCS.Packets.Messages.Server;

internal class AvatarStreamEntryMessage : Message
{
	internal AvatarStreamEntry Entry;

	public AvatarStreamEntryMessage(Device client)
		: base(client)
	{
		Identifier = 24412;
	}

	internal override void Encode()
	{
		Data.AddRange(Entry.Encode);
	}
}
