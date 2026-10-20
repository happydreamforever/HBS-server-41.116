using UCS.Helpers.Binary;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Client;

// 15005 — spectate exit, sent by the client's UI back-out (0x24ac22) and by
// the live-replay mode teardown (0x2f44c8). Empty payload (encode 0x31e2c9
// is a bare base call).
internal class CoopStopLiveReplayMessage : Message
{
	public CoopStopLiveReplayMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
	}

	internal override void Process()
	{
		CoopSpectateManager.Leave(Device);
	}
}
