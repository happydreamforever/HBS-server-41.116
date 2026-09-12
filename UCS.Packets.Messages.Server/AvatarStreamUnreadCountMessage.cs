using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class AvatarStreamUnreadCountMessage : Message
{
	internal int UnreadCount;

	public AvatarStreamUnreadCountMessage(Device client)
		: base(client)
	{
		Identifier = 24414;
	}

	internal override void Encode()
	{
		Data.AddInt(UnreadCount);
	}
}
