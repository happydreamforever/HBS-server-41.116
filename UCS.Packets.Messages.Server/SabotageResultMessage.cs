using UCS.Helpers.List;
using UCS.Logic.Clan;

namespace UCS.Packets.Messages.Server;

// 24314 SabotageResultMessage: a single int32, CoopSabotageResult. 0..5 makes
// the client toast the matching failure reason; >= 6 clears the
// sabotage-pending flag (HUD+0x20c). The sabotage effect command (24111
// wrapping command 9) is now sent by SabotageMessage.Process on success, not
// as an Encode() side effect here.
internal class SabotageResultMessage : Message
{
	internal int Result = CoopSabotageResult.Success;

	public SabotageResultMessage(Device client)
		: base(client)
	{
		Identifier = 24314;
	}

	internal override void Encode()
	{
		Data.AddInt(Result);
	}
}
