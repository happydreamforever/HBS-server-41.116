using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Logic.Clan.StreamEntry.Entries;
using UCS.Packets.Commands.Server;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// Shared "join now" used by open-join, accepted requests, and invitation joins.
internal static class AllianceJoinHelper
{
	public static void Join(Device dev, Alliance a)
	{
		ClientAvatar av = dev.Player.Avatar;
		AllianceMember m = new AllianceMember
		{
			AvatarId = av.UserID,
			Name = av.AvatarName ?? "",
			Level = av.AvatarLevel < 1 ? 1 : av.AvatarLevel,
			Score = av.m_vScore,
			Role = 1
		};
		AllianceManager.Join(a, m);
		av.AllianceId = a.AllianceId;
		av.AllianceName = a.AllianceName;
		av.AllianceBadge = a.AllianceBadge;
		av.AllianceRole = 1;
		av.EnableAlliance = true;
		new AllianceJoinOkMessage(dev) { Alliance = a }.Send();
		// Set the joiner's client avatar alliance immediately (so it doesn't depend on the
		// next OwnHomeData / a relog, and Leave/Edit work right away).
		new AvailableServerCommandMessage(dev)
		{
			server_command = new JoinAllianceCommand(dev) { AllianceId = a.AllianceId, AllianceName = a.AllianceName, Badge = a.AllianceBadge, IsLeader = (m.Role == 2) }
		}.Send();
		foreach (Level lvl in ResourcesManager.GetOnlineAllianceMembers(a.AllianceId))
		{
			if (lvl.Client != dev)
			{
				new AllianceMemberMessage(lvl.Client) { Member = m }.Send();
			}
		}
	}
}

// 14321 RespondToAllianceJoinRequest: Int requesterId, Bool accept.
internal class RespondToAllianceJoinRequestMessage : Message
{
	internal long RequesterId;

	internal bool Accept;

	public RespondToAllianceJoinRequestMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		RequesterId = Reader.ReadInt32();
		Accept = Reader.ReadBoolean();
	}

	internal override void Process()
	{
		ClientAvatar av = Device.Player.Avatar;
		Alliance a = AllianceManager.Get(av.AllianceId);
		Logger.Write($"[Alliance] RespondJoinRequest by={av.UserID} requester={RequesterId} accept={Accept}");
		if (a == null || !AllianceManager.TakeRequest(a, RequesterId))
		{
			return;
		}
		if (!Accept)
		{
			return;
		}
		if (ResourcesManager.m_vInMemoryLevels.TryGetValue(RequesterId, out Level req))
		{
			AllianceJoinHelper.Join(req.Client, a);
		}
		else
		{
			AllianceManager.Join(a, new AllianceMember { AvatarId = RequesterId, Name = "", Level = 1, Score = 0, Role = 1 });
		}
	}
}

// 14320 AskForAllianceMemberStats: no payload in this client build; server should respond
// with current alliance member-stat list for the currently-open task-force screen.
internal class AskForAllianceMemberStatsMessage : Message
{
	public AskForAllianceMemberStatsMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
	}

	internal override void Process()
	{
		Alliance alliance = AllianceManager.Get(Device.Player.Avatar.AllianceId);
		new AllianceMemberStatsMessage(Device)
		{
			Alliance = alliance
		}.Send();
	}
}

// 14322 SendAllianceInvitation: Int target, Bool. Acknowledged (delivery TODO).
internal class SendAllianceInvitationMessage : Message
{
	internal long TargetId;

	public SendAllianceInvitationMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		TargetId = Reader.ReadInt32();
		Reader.ReadBoolean();
	}

	internal override void Process()
	{
		Logger.Write($"[Alliance] SendInvitation by={Device.Player.Avatar.UserID} target={TargetId}");
		new AllianceInvitationSentOkMessage(Device).Send();
	}
}

// 14323 JoinAllianceUsingInvitation: Int allianceId, Bool. Join it (invite trusted).
internal class JoinAllianceUsingInvitationMessage : Message
{
	internal long AllianceId;

	public JoinAllianceUsingInvitationMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		AllianceId = Reader.ReadInt32();
		Reader.ReadBoolean();
	}

	internal override void Process()
	{
		Alliance a = AllianceManager.Get(AllianceId);
		Logger.Write($"[Alliance] JoinUsingInvitation player={Device.Player.Avatar.UserID} allianceId={AllianceId} found={a != null}");
		if (a != null)
		{
			AllianceJoinHelper.Join(Device, a);
		}
	}
}
