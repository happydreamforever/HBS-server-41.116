using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class StartCoopMissionMessage : Message
{
	internal int MissionId;

	public StartCoopMissionMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		MissionId = Reader.ReadInt32();
	}

	internal override void Process()
	{
		ClientAvatar avatar = Device.Player.Avatar;
		Alliance alliance = AllianceManager.Get(avatar.AllianceId);
		if (alliance == null || !avatar.EnableAlliance || avatar.AllianceId == 0L)
		{
			new CoopMissionStartFailedMessage(Device) { Reason = 1 }.Send();
			return;
		}
		if (avatar.AllianceRole < 2)
		{
			new CoopMissionStartFailedMessage(Device) { Reason = 2 }.Send();
			return;
		}
		// The client speaks 0-based operation indexes on this wire (its
		// CoopMapScreen area index — the FIRST operation arrives as 0), while
		// the catalog is 1-based (mission id N = map cluster aN). Translate;
		// out-of-range values fail below as mission_not_found.
		int missionId = MissionId + 1;
		if (!AllianceManager.TryStartCoopMission(alliance.AllianceId, missionId, out Alliance updated, out string failure))
		{
			Logger.Write($"[Alliance] StartCoopMission failed alliance={alliance.AllianceId} wire={MissionId} mission={missionId} reason={failure}");
			new CoopMissionStartFailedMessage(Device)
			{
				Reason = failure switch
				{
					"mission_not_found" => 3,
					"mission_active" => 4,
					_ => 5
				}
			}.Send();
			return;
		}
		Logger.Write($"[Alliance] StartCoopMission alliance={updated.AllianceId} wire={MissionId} mission={missionId}");
		foreach (Level member in ResourcesManager.GetOnlineAllianceMembers(updated.AllianceId))
		{
			new CoopMissionDataMessage(member.Client).Send();
			new AllianceDataMessage(member.Client)
			{
				Alliance = updated
			}.Send();
			// Op start resets the sabotage escalation to the base cost; push
			// it so the button gate doesn't hold the previous op's cost.
			SabotageCostMessage.SendCurrent(member.Client);
		}
	}
}

internal class WriteCoopBaseNoteMessage : Message
{
	internal string Note;

	internal int CoopBaseIndex;

	public WriteCoopBaseNoteMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		Note = Reader.ReadString();
		CoopBaseIndex = Reader.ReadInt32();
	}

	internal override void Process()
	{
		ClientAvatar avatar = Device.Player.Avatar;
		if (!AllianceManager.TryUpdateCoopBaseNote(avatar.AllianceId, CoopBaseIndex, Note, avatar.AvatarName, out Alliance alliance, out CoopBase coopBase))
		{
			new ScoutCoopBaseFailedMessage(Device) { Reason = 1 }.Send();
			return;
		}
		Logger.Write($"[Alliance] WriteCoopBaseNote alliance={alliance.AllianceId} base={CoopBaseIndex} note='{Note}'");
		CoopBaseNote note = new CoopBaseNote(Note, avatar.AvatarName, 0);
		foreach (Level member in ResourcesManager.GetOnlineAllianceMembers(alliance.AllianceId))
		{
			new NoteEditedMessage(member.Client)
			{
				CoopBaseNote = note
			}.Send();
			new CoopBaseStatusMessage(member.Client)
			{
				CoopBase = coopBase
			}.Send();
		}
	}
}
