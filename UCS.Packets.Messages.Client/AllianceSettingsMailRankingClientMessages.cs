using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Packets.Commands.Server;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14316 ChangeAllianceSettings: String desc, Int badge, Int type, Int requiredScore, Bool chatFilter
// (badge at +0x34, type at +0x38 — same order as create).
internal class ChangeAllianceSettingsMessage : Message
{
	internal string Description;

	internal int Badge;

	internal int Type;

	internal int RequiredScore;

	internal bool ChatFilterOn;

	public ChangeAllianceSettingsMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		Description = Reader.ReadString();
		Badge = Reader.ReadInt32();
		Type = Reader.ReadInt32();
		RequiredScore = Reader.ReadInt32();
		ChatFilterOn = Reader.ReadBoolean();
	}

	internal override void Process()
	{
		ClientAvatar av = Device.Player.Avatar;
		Alliance a = AllianceManager.Get(av.AllianceId);
		Logger.Write($"[Alliance] ChangeSettings by={av.UserID} alliance={av.AllianceId} desc='{Description}' badge={Badge} type={Type} score={RequiredScore} filter={ChatFilterOn}");
		if (a == null)
		{
			return;
		}
		AllianceManager.UpdateSettings(a, Description, Badge, Type, RequiredScore, ChatFilterOn);
		av.AllianceBadge = Badge;
		foreach (Level lvl in ResourcesManager.GetOnlineAllianceMembers(a.AllianceId))
		{
			new ChangeAllianceSettingsOkMessage(lvl.Client) { Alliance = a }.Send();
			// Apply the new badge to each member's client avatar + refresh their alliance UI.
			new AvailableServerCommandMessage(lvl.Client)
			{
				server_command = new AllianceSettingsChangedCommand(lvl.Client) { AllianceId = a.AllianceId, Badge = a.AllianceBadge }
			}.Send();
		}
	}
}

// 14401 AskForAllianceRankingList -> AllianceRankingList (empty for now).
internal class AskForAllianceRankingListMessage : Message
{
	public AskForAllianceRankingListMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Process()
	{
		new AllianceRankingListMessage(Device).Send();
	}
}

// 14330 SendAllianceMail: LogicLong recipient, String message. Acknowledged (delivery TODO).
internal class SendAllianceMailMessage : Message
{
	internal long Recipient;

	internal string MailMessage;

	public SendAllianceMailMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		Recipient = Reader.ReadInt32();
		MailMessage = Reader.ReadString();
	}

	internal override void Process()
	{
		Logger.Write($"[Alliance] SendAllianceMail from={Device.Player.Avatar.UserID} to={Recipient} msg='{MailMessage}'");
	}
}
