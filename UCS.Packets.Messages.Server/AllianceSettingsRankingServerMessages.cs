using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.List;
using UCS.Logic.Clan;

namespace UCS.Packets.Messages.Server;

// 24313 ChangeAllianceSettingsOk -> one AllianceFullEntry, byte-identical body to 24301
// (client ChangeAllianceSettingsOkMessage::decode 0x318440 = base decode + one
// AllianceFullEntry::decode, nothing else). This is the client's ONLY live repaint of an
// open task-force screen: its AllianceManager case (0x1ada5a) calls
// AllianceMenu::setAllianceChangedData (0x1b066b), which hands the entry straight to
// screens[1]->AllianceScreen::setAllianceChangedData (0x1b53ec) — that path has NO
// listener gate, unlike 24301's setAllianceData forward, which requires the screen's
// cached entry (+0xec) to still be null. Broadcast after role/kick/leave changes
// (AllianceMembershipClientMessages.cs) and after settings edits (14316).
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
		Alliance a = Alliance ?? new Alliance { AllianceId = Device.Player.Avatar.AllianceId, AllianceName = Device.Player.Avatar.AllianceName };
		a.RefreshMemberStats();
		AllianceCodec.EncodeFullEntry(Data, a);
		Logger.Write($"[Alliance] 24313 settings-ok for alliance {a.AllianceId} '{a.AllianceName}' ({a.AllianceType}, {a.NumberOfMembers} member(s)); slots = {string.Join(", ", AllianceCodec.FullEntrySlots(a))}");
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
