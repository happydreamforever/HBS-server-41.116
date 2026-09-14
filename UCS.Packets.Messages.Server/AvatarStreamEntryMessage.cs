using UCS.Logic.StreamEntry;
using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class AvatarStreamEntryMessage : Message
{
	internal AvatarStreamEntry Entry;

	internal int StreamType = 1;

	public AvatarStreamEntryMessage(Device client)
		: base(client)
	{
		Identifier = 24412;
	}

	internal override void Encode()
	{
		Data.AddInt(Entry.StreamEntryType);
		Data.AddInt(StreamType);
		Data.AddRange(Entry.Encode);
	}
}
