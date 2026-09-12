using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class ChangeNameMessage : Message
{
	internal string Name;

	public ChangeNameMessage(Device client)
		: base(client)
	{
		Identifier = 24111;
	}

	internal override void Encode()
	{
		Data.AddInt(3);
		Data.AddString(Name);
		Data.AddHexa("FFFFFF");
	}
}
