using System.Collections.Generic;
using System.Linq;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.List;
using UCS.Logic.Clan;
using UCS.Logic;

namespace UCS.Packets.Messages.Server;

// 24350 AllianceMemberStats -> Int count + count*AllianceMemberStatEntry.
internal class AllianceMemberStatsMessage : Message
{
	internal Alliance Alliance;

	public AllianceMemberStatsMessage(Device client)
		: base(client)
	{
		Identifier = 24350;
	}

	internal override void Encode()
	{
		if (Alliance == null)
		{
			Alliance = AllianceManager.Get(Device.Player.Avatar.AllianceId);
		}

		if (Alliance == null)
		{
			Data.AddInt(0);
			return;
		}

		Alliance.RefreshMemberStats();
		Data.AddInt(Alliance.Members.Count);
		List<string> sources = new List<string>();
		foreach (AllianceMember member in Alliance.Members)
		{
			// avatarId and homeId are LogicLongs on the wire (8 bytes, HIGH then LOW) —
			// AllianceMemberStatEntry::decode (libg 30.125, 0x3177fe) reads them with
			// readLogicLong exactly like AllianceMemberEntry::decode does. This used to
			// write 4 bytes each, which desynchronises the stream: the client reads the
			// name's length field as the low half of avatarId, then reads the first four
			// characters of the name as the name's length, and asks the allocator for
			// 0x6b6b6b bytes -> std::bad_alloc -> the APK dies as soon as the member
			// stats screen is opened. See AllianceCodec.EncodeMember for the same rule.
			Data.AddInt((int)(member.AvatarId >> 32)); // avatarId HIGH
			Data.AddInt((int)member.AvatarId);         // avatarId LOW
			Data.AddString(member.Name ?? string.Empty);
			long homeId = 0;
			if (ResourcesManager.m_vInMemoryLevels.TryGetValue(member.AvatarId, out Level level))
			{
				homeId = level.Avatar.CurrentHomeId;
			}
			Data.AddInt((int)(homeId >> 32));          // homeId HIGH
			Data.AddInt((int)homeId);                  // homeId LOW
			// The 4x4 stat grid, written row-major: setStat(entity, value, row, col) lives
			// at entity + row*0x10 + col*4 + 0xc and decode fills it row by row with four
			// readInt per row (0x31783c..0x317858). Row = the screen's selected time
			// dimension ([AllianceScreenMemberStats+0x4bc] — TID_MEMBER_STAT_TIME_DIMENSION_
			// 0..3 = This Week / Last Week / Weekly Average / Grand Total), col = 0 Intel
			// collected, 1 Attacks done, 2 Attacks missed, 3 Participation (%). The numbers
			// come from Config/member_stats.json (AllianceMemberStatsStore), which is test
			// data structured exactly this way.
			int[] stats = AllianceMemberStatsStore.GetGrid(member.AvatarId, member.Name, member.Score, out bool fromFile);
			for (int i = 0; i < 16; i++)
			{
				Data.AddInt(stats[i]);
			}
			sources.Add($"{member.Name}#{member.AvatarId} {(fromFile ? "file" : "generated")}");
		}
		Logger.Write($"[Alliance] 24350 member stats for alliance {Alliance.AllianceId} " +
			$"'{Alliance.AllianceName}': " + string.Join(", ", Alliance.Members.Select(
				m => $"{m.Name}#{m.AvatarId} lvl{m.Level} score{m.Score} role{m.Role}")) +
			$" | stats: {string.Join(", ", sources)}");
	}
}

// 24319 AllianceJoinRequestOk -> empty body.
internal class AllianceJoinRequestOkMessage : Message
{
	public AllianceJoinRequestOkMessage(Device client)
		: base(client)
	{
		Identifier = 24319;
	}

	internal override void Encode()
	{
	}
}

// 24322 AllianceInvitationSentOk -> empty body.
internal class AllianceInvitationSentOkMessage : Message
{
	public AllianceInvitationSentOkMessage(Device client)
		: base(client)
	{
		Identifier = 24322;
	}

	internal override void Encode()
	{
	}
}
