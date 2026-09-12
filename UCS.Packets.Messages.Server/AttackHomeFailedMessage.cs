using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class AttackHomeFailedMessage : Message
{
	internal int Reason = 1;

	public AttackHomeFailedMessage(Device client)
		: base(client)
	{
		Identifier = 24103;
	}

	internal override void Encode()
	{
		Data.AddInt(Reason);
		Data.AddInt(100);
	}
}
