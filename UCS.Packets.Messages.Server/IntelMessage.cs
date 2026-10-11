using UCS.Helpers.List;
using UCS.Logic.Clan;

namespace UCS.Packets.Messages.Server;

internal class IntelMessage : Message
{
	public IntelMessage(Device client)
		: base(client)
	{
		Identifier = 24352;
	}

	internal override void Encode()
	{
		Alliance alliance = AllianceManager.Get(Device.Player.Avatar.AllianceId);
		Data.AddInt(alliance?.Intel ?? 0);
		Data.AddInt(alliance?.IntelCapacity ?? 0);
	}
}
