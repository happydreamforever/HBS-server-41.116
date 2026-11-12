using System.Collections.Generic;
using UCS.Core.Network;
using UCS.Helpers.List;
using UCS.Logic.Clan;

namespace UCS.Packets.Messages.Server;

// FriendListMessage (20105) — the server → client friends payload. The
// client decodes it at 0x31bbfd: entry count, then per entry
// FriendEntry::decode (0x31b93f) which reads, in order: avatarId (int),
// homeId (int), expLevel (clamped int), score (int), protectionDuration
// (int), allianceBadge (int), allianceRole (int), numberOnePosCounter
// (int), allianceName (string), online (bool). The entry is then rendered
// in the friends panel (TID_POPUP_FRIEND_LIST_TITLE — "Friends").
//
// v1 mapping (verified against the decoded read order): the nine ints map
// to [avatarId, homeId, expLevel, score, protectionSeconds, allianceBadge,
// allianceRole, numberOnePos, spare] and the trailing bool is the online
// flag. String columns of the stock entry (facebookId/gamecenterId) are
// not present in this build's decode path — the friends panel renders
// without them.
internal class FriendListMessage : Message
{
	public List<FriendListEntry> Entries = new List<FriendListEntry>();

	public FriendListMessage(Device client)
		: base(client)
	{
		Identifier = 20105;
	}

	internal override void Encode()
	{
		Data.AddInt(Entries.Count);
		foreach (FriendListEntry entry in Entries)
		{
			Data.AddInt(entry.AvatarId);
			Data.AddInt(entry.HomeId);
			Data.AddInt(System.Math.Min(entry.ExpLevel, 900000));
			Data.AddInt(entry.Score);
			Data.AddInt(entry.ProtectionSeconds);
			Data.AddInt(entry.AllianceBadge);
			Data.AddInt(entry.AllianceRole);
			Data.AddInt(entry.NumberOnePos);
			Data.AddInt(0);                        // spare slot (native +0x30 int)
			Data.AddBool(entry.Online);
		}
	}
}

// One friends-panel record. Built from an HBS account: id, name, level,
// score/trophies, alliance membership, protection remaining.
internal class FriendListEntry
{
	internal int AvatarId;
	internal int HomeId;
	internal int ExpLevel;
	internal int Score;
	internal int ProtectionSeconds;
	internal int AllianceBadge;
	internal int AllianceRole;
	internal int NumberOnePos;
	internal bool Online;
	internal string AllianceName;
}
