using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Packets.Commands.Server;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14301 (0x37dd) CreateAlliance. Wire layout from libg CreateAllianceMessage::decode:
// String name, String description, Int type, Int badge, Int requiredScore, Bool chatFilterOn.
internal class CreateAllianceMessage : Message
{
	internal string AllianceName;

	internal string AllianceDescription;

	internal int AllianceType;

	internal int AllianceBadge;

	internal int RequiredScore;

	internal bool ChatFilterOn;

	public CreateAllianceMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		AllianceName = Reader.ReadString();          // +0x30
		AllianceDescription = Reader.ReadString();   // +0x34
		AllianceBadge = Reader.ReadInt32();          // +0x38 (badge, read before type)
		AllianceType = Reader.ReadInt32();           // +0x3c (join type: 0/1/2)
		RequiredScore = Reader.ReadInt32();          // +0x40
		ChatFilterOn = Reader.ReadBoolean();         // +0x44
	}

	internal override void Process()
	{
		Logger.Write($"[Alliance] CreateAlliance name='{AllianceName}' desc='{AllianceDescription}' type={AllianceType} badge={AllianceBadge} requiredScore={RequiredScore} chatFilter={ChatFilterOn}");
		ClientAvatar av = Device.Player.Avatar;
		AllianceMember founder = new AllianceMember
		{
			AvatarId = av.UserID,
			Name = av.AvatarName ?? "",
			Level = av.AvatarLevel < 1 ? 1 : av.AvatarLevel,
			Score = av.m_vScore,
			Role = 2
		};
		Alliance alliance = AllianceManager.Create(AllianceName, AllianceDescription, AllianceType, AllianceBadge, RequiredScore, ChatFilterOn, founder);
		av.AllianceId = alliance.AllianceId;
		av.AllianceName = alliance.AllianceName;
		av.AllianceBadge = alliance.AllianceBadge;
		av.AllianceRole = 2; // Role.LEADER
		av.EnableAlliance = true;
		Logger.Write($"[Alliance] created id={alliance.AllianceId} leader={av.UserID}; sending AllianceData (24301)");
		new AllianceDataMessage(Device)
		{
			Alliance = alliance
		}.Send();
		// Set the founder's client avatar alliance immediately (leader) so Leave/Edit work
		// without waiting for the next OwnHomeData / a relog.
		new AvailableServerCommandMessage(Device)
		{
			server_command = new JoinAllianceCommand(Device) { AllianceId = alliance.AllianceId, AllianceName = alliance.AllianceName, Badge = alliance.AllianceBadge, IsLeader = true }
		}.Send();
	}
}
