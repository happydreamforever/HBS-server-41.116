using UCS.Core.Network;
using UCS.Helpers.List;
using UCS.Logic.Clan;

namespace UCS.Packets.Messages.Server;

// 24313 ChangeAllianceSettingsOk -> the updated AllianceFullEntry.
internal class ChangeAllianceSettingsOkMessage : Message
{
	internal Alliance Alliance;

	public ChangeAllianceSettingsOkMessage(Device client)
		: base(client)
	{
		Identifier = 24313;
	}

	internal override void Encode()
	{
		AllianceCodec.EncodeFullEntry(Data, Alliance ?? new Alliance());
	}
}

// 24401 AllianceRankingList -> Int count + count*AllianceRankingEntry + Int + Int.
// Minimal: empty ranking list (no rankings computed yet) + two trailing ints.
internal class AllianceRankingListMessage : Message
{
	public AllianceRankingListMessage(Device client)
		: base(client)
	{
		Identifier = 24401;
	}

	internal override void Encode()
	{
		Data.AddInt(0); // ranking-entry count (none)
		Data.AddInt(0); // own rank
		Data.AddInt(0); // unknown
	}
}
