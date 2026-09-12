using System.IO;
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
		File.WriteAllText($"Saves/pp/{Device.Player.Avatar.UserID}.json", Device.Player.Avatar.SaveTOJSONHBVer);
		Device.Player.homeBaseManager.ProcessAndSave();
		PlayerSaveMysqlMirror.Save(Device.Player);
		Data.AddInt(0);
		Data.AddInt(0);
		Data.AddInt(0);
	}
}
