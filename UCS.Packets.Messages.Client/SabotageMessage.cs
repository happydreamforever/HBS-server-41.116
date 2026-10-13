using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Clan.StreamEntry.Entries;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Packets.Commands.Server;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14311 SabotageMessage: one int32, CoopBaseIndex - the coop base tile index
// of the battlefield the player is viewing (client sends [LogicLevel+0xd0],
// which NpcDataMessage.CoopBaseTileIndex filled). On success the client needs,
// in order: refreshed base card, updated intel + next (escalated) sabotage
// cost, the effect command, and finally 24314 with a code >= 6 - the only
// thing that clears the pending flag that would otherwise jam the button.
internal class SabotageMessage : Message
{
	internal int CoopBaseIndex;

	private static readonly Random SeedRandom = new Random();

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
		int result = AllianceManager.TryRegisterCoopSabotage(avatar.AllianceId, avatar.UserID, CoopBaseIndex, out Alliance alliance, out CoopBase coopBase);
		if (result != CoopSabotageResult.Success)
		{
			new SabotageResultMessage(Device) { Result = result }.Send();
			return;
		}
		new CoopBaseStatusMessage(Device)
		{
			CoopBase = coopBase
		}.Send();
		new IntelMessage(Device).Send();
		new SabotageCostMessage(Device)
		{
			SabotageCost = CoopMissionCatalog.GetSabotageCost(alliance.CoopMission)
		}.Send();
		// Command 9 LogicSabotageCommand decodes two ints: int1 must equal the
		// viewed level's coop tile index (makeSabotage requires
		// [cmd+0xc] == [level+0xd0], which NpcDataMessage.CoopBaseTileIndex
		// set) or the command silently drops; int2 seeds the client-side
		// Random(...) that picks which defense gets destroyed.
		new AvailableServerCommandMessage(Device)
		{
			server_command = new SabotageCommand(Device)
			{
				DataId = coopBase.TileIndex,
				UnknownInt = SeedRandom.Next()
			}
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
				Difficulty = completedAlliance.CoopMission.AreaIndex,
				VpsGained = attackCount * 10 + sabotageCount * 5,
				TotalVps = completedAlliance.Score + attackCount * 10 + sabotageCount * 5,
				AttackCount = attackCount,
				SabotageCount = sabotageCount,
				ReportCount = attackCount + sabotageCount,
				NewItemsCount = 0
			};
			ResourcesManager.SendAvatarStreamEntryToAllianceMembers(completedAlliance.AllianceId, summaryEntry);
		}
		new SabotageResultMessage(Device) { Result = result }.Send();
	}
}
