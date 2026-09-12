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
		foreach (AllianceMember member in Alliance.Members)
		{
			Data.AddInt((int)member.AvatarId);
			Data.AddString(member.Name ?? string.Empty);
			int homeId = 0;
			if (ResourcesManager.m_vInMemoryLevels.TryGetValue(member.AvatarId, out Level level))
			{
				homeId = (int)level.Avatar.CurrentHomeId;
			}
			Data.AddInt(homeId);
			for (int i = 0; i < 16; i++)
			{
				Data.AddInt(i == 0 ? member.Score : 0);
			}
		}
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
