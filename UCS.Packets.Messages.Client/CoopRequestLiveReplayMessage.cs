using UCS.Helpers.Binary;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Client;

// 15004 — the op-map Spectate button (libg send sites 0x253b86 / 0x28a468 /
// 0x2f44ba; id via getMessageType 0x31e26f = 0x3A9C). Wire: one int, the coop
// base index the same way AttackCoopBaseMessage carries it.
internal class CoopRequestLiveReplayMessage : Message
{
	internal int BaseIndex = -1;

	public CoopRequestLiveReplayMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		if (Reader.BaseStream.Length - Reader.BaseStream.Position >= 4)
		{
			BaseIndex = Reader.ReadInt32();
		}
	}

	internal override void Process()
	{
		CoopSpectateManager.Join(Device, BaseIndex);
	}
}
