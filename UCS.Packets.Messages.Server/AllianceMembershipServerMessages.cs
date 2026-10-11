using System.Collections.Generic;
using UCS.Core.Network;
using UCS.Helpers.List;
using UCS.Logic.Clan;

namespace UCS.Packets.Messages.Server;

// 24303 AllianceJoinOk -> LogicJoinAllianceCommand (allianceId, name, int, byte, +base server-cmd ids)
internal class AllianceJoinOkMessage : Message
{
	internal Alliance Alliance;

	public AllianceJoinOkMessage(Device client)
		: base(client)
	{
		Identifier = 24303;
	}

	internal override void Encode()
	{
		AllianceCodec.AddInt32(Data, Alliance.AllianceId);
		Data.AddString(Alliance.AllianceName);
		Data.AddInt(Alliance.AllianceBadge);
		Data.AddBool(false);
		Data.AddInt(0); // LogicServerCommand id (must be != -1)
		Data.AddInt(0); // LogicCommand base field
	}
}

// 24305 AllianceLeaveOk -> LogicLeaveAllianceCommand (allianceId, +base server-cmd ids)
internal class AllianceLeaveOkMessage : Message
{
	internal long AllianceId;

	public AllianceLeaveOkMessage(Device client)
		: base(client)
	{
		Identifier = 24305;
	}

	internal override void Encode()
	{
		AllianceCodec.AddInt32(Data, AllianceId);
		Data.AddInt(0); // LogicServerCommand id (must be != -1)
		Data.AddInt(0); // LogicCommand base field
	}
}

// 24306 ChangeAllianceMemberRoleOk -> LogicLong memberId + Int newRole
// (client ChangeAllianceMemberRoleOkMessage::decode 0x318256: readLogicLong + readInt)
internal class ChangeAllianceMemberRoleOkMessage : Message
{
	internal long MemberId;

	internal int Role;

	public ChangeAllianceMemberRoleOkMessage(Device client)
		: base(client)
	{
		Identifier = 24306;
	}

	internal override void Encode()
	{
		AllianceCodec.AddLogicLong(Data, MemberId);
		Data.AddInt(Role);
	}
}

// 24307 KickAllianceMemberOk -> LogicLong memberId + Int
// (client KickAllianceMemberOkMessage::decode 0x319052: readLogicLong + readInt)
internal class KickAllianceMemberOkMessage : Message
{
	internal long MemberId;

	public KickAllianceMemberOkMessage(Device client)
		: base(client)
	{
		Identifier = 24307;
	}

	internal override void Encode()
	{
		AllianceCodec.AddLogicLong(Data, MemberId);
		Data.AddInt(0);
	}
}

// 24308 AllianceMember -> one AllianceMemberEntry (member added)
internal class AllianceMemberMessage : Message
{
	internal AllianceMember Member;

	public AllianceMemberMessage(Device client)
		: base(client)
	{
		Identifier = 24308;
	}

	internal override void Encode()
	{
		AllianceCodec.EncodeMember(Data, Member);
	}
}

// 24309 AllianceMemberRemoved -> LogicLong avatarId
// (client AllianceMemberRemovedMessage::decode 0x317754: readLogicLong)
internal class AllianceMemberRemovedMessage : Message
{
	internal long AvatarId;

	public AllianceMemberRemovedMessage(Device client)
		: base(client)
	{
		Identifier = 24309;
	}

	internal override void Encode()
	{
		AllianceCodec.AddLogicLong(Data, AvatarId);
	}
}

// 24313 ChangeAllianceSettingsOk (the live-repaint message, see
// ChangeAllianceMemberRoleMessage.Process) already exists in
// AllianceSettingsRankingServerMessages.cs with this same AllianceFullEntry body —
// its 14316 handler is the proven-working pattern this file's role/kick/leave
// broadcasts reuse.

// 24310 AllianceList -> String searchTerm + Int count + count*AllianceHeaderEntry
internal class AllianceListMessage : Message
{
	internal string SearchTerm = "";

	internal List<Alliance> Alliances;

	public AllianceListMessage(Device client)
		: base(client)
	{
		Identifier = 24310;
	}

	internal override void Encode()
	{
		Data.AddString(SearchTerm);
		Data.AddInt(Alliances.Count);
		foreach (Alliance a in Alliances)
		{
			AllianceCodec.EncodeHeader(Data, a);
		}
	}
}

// 24304 JoinableAllianceList -> Int count + count*AllianceHeaderEntry
internal class JoinableAllianceListMessage : Message
{
	internal List<Alliance> Alliances;

	public JoinableAllianceListMessage(Device client)
		: base(client)
	{
		Identifier = 24304;
	}

	internal override void Encode()
	{
		Data.AddInt(Alliances.Count);
		foreach (Alliance a in Alliances)
		{
			AllianceCodec.EncodeHeader(Data, a);
		}
	}
}
