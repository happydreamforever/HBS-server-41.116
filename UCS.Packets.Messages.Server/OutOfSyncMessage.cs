using UCS.Core;
using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class OutOfSyncMessage : Message
{
	public OutOfSyncMessage(Device client)
		: base(client)
	{
		Identifier = 24104;
	}

	internal override void Encode()
	{
		Device.Player.homeBaseManager.ProcessHomeBase();
		PlayerSaveMysqlMirror.Save(Device.Player);
		Data.AddInt(0);
		Data.AddInt(0);
		Data.AddInt(0);
	}
}
