using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class ChallengeBaseDataMessage : Message
{
	public ChallengeBaseDataMessage(Device client)
		: base(client)
	{
		Identifier = 24501;
	}

	internal override void Encode()
	{
		Data.AddInt(0);
		Data.AddInt(0);
		Data.AddCompressed(Device.Player.Avatar.homeBaseManager.jsonObject.ToString());
	}
}
