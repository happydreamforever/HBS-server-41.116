using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Clan;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14302 (0x37de) AskForAllianceData. Payload is a LogicLong allianceId identifying
// WHICH alliance's full profile to return (the client sends this when you tap any
// entry in the search/joinable list, not just your own). We must serve the requested
// alliance — serving the player's own here is why other forces showed a blank screen.
// Reply: AllianceDataMessage (24301), or AllianceDataFailedMessage (24328) if missing.
internal class AskForAllianceDataMessage : Message
{
	internal long AllianceId;

	public AskForAllianceDataMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		// Payload is a LogicLong (8 bytes: high + low). Reading only 4 bytes
		// left the low half in the stream AND gave us the high int as the id,
		// which is 0 for any normal alliance id, so the lookup always failed
		// unless the requested id happened to fit in 31 bits.
		AllianceId = AllianceCodec.ReadLogicLong(Reader);
	}

	internal override void Process()
	{
		var av = Device.Player.Avatar;
		// Honor the requested id; fall back to the player's own only when none was sent.
		long wanted = (AllianceId != 0L) ? AllianceId : av.AllianceId;
		Alliance alliance = AllianceManager.Get(wanted);
		if (alliance == null && wanted != av.AllianceId)
		{
			// Some client builds send member avatar IDs in this request when opening member profiles.
			Alliance byMember = AllianceManager.FindByMember(wanted);
			if (byMember != null)
			{
				alliance = byMember;
				wanted = byMember.AllianceId;
			}
		}
		Logger.Write($"[Alliance] AskForAllianceData player={av.UserID} requested={AllianceId} served={wanted} found={alliance != null}");
		if (alliance == null)
		{
			new AllianceDataFailedMessage(Device) { Reason = 1 }.Send();
			return;
		}
		new AllianceDataMessage(Device)
		{
			Alliance = alliance
		}.Send();
	}
}
