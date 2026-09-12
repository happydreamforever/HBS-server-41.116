using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class AttackTileMessage : Message
{
	internal int LevelID;

	internal byte[] data_ba;

	public AttackTileMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		LevelID = Reader.ReadInt32();
		data_ba = new byte[0];
	}

	internal override void Process()
	{
		if (LevelID == 0)
		{
			new NpcDataMessage(Device)
			{
				LevelID = LevelID,
				LayoutOverride = Device.Player.Avatar.Layout
			}.Send();
		}
		else
		{
			new NpcDataMessage(Device)
			{
				LevelID = LevelID
			}.Send();
		}
	}
}
