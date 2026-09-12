using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class RemoveAvatarStreamEntryMessage : Message
{
	internal long EntryID;

	public RemoveAvatarStreamEntryMessage(Device client)
		: base(client)
	{
		Identifier = 24413;
	}

	internal override void Encode()
	{
		Data.AddLong(EntryID);
	}
}
