using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Clan.StreamEntry.Entries;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class SabotageMessage : Message
{
	internal int CoopBaseIndex;

	public SabotageMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		CoopBaseIndex = Reader.ReadInt32();
	}

	internal override void Process()
	{
		ClientAvatar avatar = Device.Player.Avatar;
		Logger.Write($"[Alliance] Sabotage player={avatar.UserID} base={CoopBaseIndex}");
		if (AllianceManager.TryRegisterCoopSabotage(avatar.AllianceId, CoopBaseIndex, out Alliance alliance, out CoopBase coopBase))
		{
			new CoopBaseStatusMessage(Device)
			{
				CoopBase = coopBase
			}.Send();
			if (alliance.CoopMission?.Bases != null && alliance.CoopMission.Bases.Count > 0 && alliance.CoopMission.Bases.TrueForAll((CoopBase b) => b.State == 2) && AllianceManager.TryMarkCoopSummaryReported(alliance.AllianceId, out Alliance completedAlliance))
			{
				int attackCount = 0;
				int sabotageCount = 0;
				foreach (CoopBase b in completedAlliance.CoopMission.Bases)
				{
					attackCount += b.AttackCount;
					sabotageCount += b.SabotageCount;
				}
				CoopMissionSummaryStreamEntry summaryEntry = new CoopMissionSummaryStreamEntry
				{
					MissionId = completedAlliance.CoopMission.MissionId,
					Difficulty = completedAlliance.CoopMission.Difficulty,
					VpsGained = attackCount * 10 + sabotageCount * 5,
					TotalVps = completedAlliance.Score + attackCount * 10 + sabotageCount * 5,
					AttackCount = attackCount,
					SabotageCount = sabotageCount,
					ReportCount = attackCount + sabotageCount,
					NewItemsCount = 0
				};
				summaryEntry.SetSender(Device.Player);
				ResourcesManager.SendAllianceStreamEntryToAllianceMembers(completedAlliance.AllianceId, summaryEntry);
			}
		}
		new SabotageCostMessage(Device).Send();
		new SabotageResultMessage(Device).Send();
	}
}
