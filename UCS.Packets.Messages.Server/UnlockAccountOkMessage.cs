using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class UnlockAccountOkMessage : Message
{
	internal long UserID;

	internal string UserToken;

	public UnlockAccountOkMessage(Device client)
		: base(client)
	{
		Identifier = 20132;
	}

	internal override void Encode()
	{
		Data.AddLong(UserID);
		Data.AddString(UserToken);
	}
}
