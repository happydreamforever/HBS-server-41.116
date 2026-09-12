using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Logic.Clan.StreamEntry.Entries;
using UCS.Packets.Commands.Server;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14305 JoinAlliance: sent when the player taps the "Join" button on a force's
// profile from the Joinable list (after 14302 AskForAllianceData). Payload is
// an Int allianceId followed by a few trailing fields that vary by client
// version. We read the id and drain the rest, then defer to AllianceJoinHelper
// which performs the actual join (open or invite-only routing is handled there
// the same way as the explicit RequestJoinAllianceMessage path).
internal class JoinAllianceMessage : Message
{
	internal long AllianceId;

	public JoinAllianceMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		AllianceId = Reader.ReadInt32();
		// Drain remaining payload bytes so the Reader ends at the message tail.
		while (Reader.BaseStream.Position < Reader.BaseStream.Length)
		{
			Reader.ReadByte();
		}
	}

	internal override void Process()
	{
		ClientAvatar av = Device.Player.Avatar;
		Alliance a = AllianceManager.Get(AllianceId);
		Logger.Write($"[Alliance] JoinAlliance player={av.UserID} allianceId={AllianceId} found={a != null} type={(a != null ? a.AllianceType : -1)}");
		if (a == null)
		{
			return;
		}
		AllianceJoinHelper.Join(Device, a);
	}
}

// 14317 RequestJoinAlliance: LogicLong allianceId, String (message), Int.
// Open (type 0) joins immediately; invite-only/closed queues a join request.
internal class RequestJoinAllianceMessage : Message
{
	internal long AllianceId;

	public RequestJoinAllianceMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		AllianceId = Reader.ReadInt32();
		Reader.ReadString();
		Reader.ReadInt32();
	}

	internal override void Process()
	{
		ClientAvatar av = Device.Player.Avatar;
		Alliance a = AllianceManager.Get(AllianceId);
		Logger.Write($"[Alliance] RequestJoin player={av.UserID} allianceId={AllianceId} found={a != null} type={(a != null ? a.AllianceType : -1)}");
		if (a == null)
		{
			return;
		}
		if (a.AllianceType == 0)
		{
			// open: join immediately
			AllianceJoinHelper.Join(Device, a);
			return;
		}
		// invite-only / closed: queue a request and notify the force's members
		AllianceManager.AddRequest(a, av.UserID);
		JoinRequestAllianceStreamEntry entry = new JoinRequestAllianceStreamEntry();
		entry.SenderID = av.UserID;
		entry.SenderName = av.AvatarName;
		entry.SenderLevel = av.AvatarLevel;
		entry.SenderRole = 1;
		entry.TargetName = av.AvatarName;
		entry.RequestState = 0;
		ResourcesManager.SendAllianceStreamEntryToAllianceMembers(a.AllianceId, entry);
		new AllianceJoinRequestOkMessage(Device).Send();
	}
}

// 14308 LeaveAlliance: no payload.
internal class LeaveAllianceMessage : Message
{
	public LeaveAllianceMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Process()
	{
		ClientAvatar av = Device.Player.Avatar;
		long allianceId = av.AllianceId;
		Alliance a = AllianceManager.Get(allianceId);
		Logger.Write($"[Alliance] Leave player={av.UserID} allianceId={allianceId}");
		if (a != null)
		{
			AllianceManager.RemoveMember(a, av.UserID);
		}
		av.AllianceId = 0L;
		av.AllianceName = null;
		av.AllianceRole = 0;
		av.EnableAlliance = false;
		new AllianceLeaveOkMessage(Device) { AllianceId = allianceId }.Send();
		// Make the leaver's client actually drop the alliance (clears LogicClientAvatar so
		// it stops reporting "already in a force" and lets the player join another).
		new AvailableServerCommandMessage(Device)
		{
			server_command = new LeaveAllianceCommand(Device) { AllianceId = allianceId }
		}.Send();
		if (a != null)
		{
			foreach (Level lvl in ResourcesManager.GetOnlineAllianceMembers(allianceId))
			{
				new AllianceMemberRemovedMessage(lvl.Client) { AvatarId = av.UserID }.Send();
			}
		}
	}
}

// 14307 KickAllianceMember: LogicLong targetId, String.
internal class KickAllianceMemberMessage : Message
{
	internal long TargetId;

	public KickAllianceMemberMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		TargetId = Reader.ReadInt32();
		Reader.ReadString();
	}

	internal override void Process()
	{
		ClientAvatar av = Device.Player.Avatar;
		Alliance a = AllianceManager.Get(av.AllianceId);
		Logger.Write($"[Alliance] Kick by={av.UserID} target={TargetId} allianceId={av.AllianceId}");
		if (a == null || a.GetMember(av.UserID) == null)
		{
			return;
		}
		long allianceId = a.AllianceId;
		AllianceManager.RemoveMember(a, TargetId);
		new KickAllianceMemberOkMessage(Device) { MemberId = TargetId }.Send();
		// tell remaining members; clear + notify the kicked player if online
		foreach (Level lvl in ResourcesManager.GetOnlineAllianceMembers(allianceId))
		{
			new AllianceMemberRemovedMessage(lvl.Client) { AvatarId = TargetId }.Send();
		}
		if (ResourcesManager.m_vInMemoryLevels.TryGetValue(TargetId, out Level target))
		{
			target.Avatar.AllianceId = 0L;
			target.Avatar.AllianceName = null;
			target.Avatar.AllianceRole = 0;
			target.Avatar.EnableAlliance = false;
			new AllianceLeaveOkMessage(target.Client) { AllianceId = allianceId }.Send();
			// Drop the alliance on the kicked player's client as well.
			new AvailableServerCommandMessage(target.Client)
			{
				server_command = new LeaveAllianceCommand(target.Client) { AllianceId = allianceId }
			}.Send();
		}
	}
}

// 14306 ChangeAllianceMemberRole: LogicLong targetId, Int newRole.
internal class ChangeAllianceMemberRoleMessage : Message
{
	internal long TargetId;

	internal int Role;

	public ChangeAllianceMemberRoleMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		TargetId = Reader.ReadInt32();
		Role = Reader.ReadInt32();
	}

	internal override void Process()
	{
		ClientAvatar av = Device.Player.Avatar;
		Alliance a = AllianceManager.Get(av.AllianceId);
		Logger.Write($"[Alliance] ChangeRole by={av.UserID} target={TargetId} role={Role} allianceId={av.AllianceId}");
		if (a == null)
		{
			return;
		}
		AllianceManager.SetRole(a, TargetId, Role);
		if (ResourcesManager.m_vInMemoryLevels.TryGetValue(TargetId, out Level target))
		{
			target.Avatar.AllianceRole = Role;
			// Update the promoted/demoted member's own client avatar role.
			new AvailableServerCommandMessage(target.Client)
			{
				server_command = new ChangeAllianceRoleCommand(target.Client) { AllianceId = a.AllianceId, AllianceRole = Role }
			}.Send();
		}
		foreach (Level lvl in ResourcesManager.GetOnlineAllianceMembers(a.AllianceId))
		{
			new ChangeAllianceMemberRoleOkMessage(lvl.Client) { MemberId = TargetId, Role = Role }.Send();
		}
	}
}
