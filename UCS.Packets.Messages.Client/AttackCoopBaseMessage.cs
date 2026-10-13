using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Clan.StreamEntry.Entries;
using UCS.Logic.Clan;
using UCS.Logic.Enums;
using UCS.Logic;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class AttackCoopBaseMessage : Message
{
	internal int CoopBaseIndex;

	public AttackCoopBaseMessage(Device device, Reader reader)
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
		if (!AllianceManager.TryGetCoopBase(avatar.AllianceId, CoopBaseIndex, out Alliance alliance, out CoopBase coopBase))
		{
			new AttackCoopBaseFailedMessage(Device) { Reason = 1 }.Send();
			return;
		}
		Device.PlayerState = State.IN_BATTLE;
		Device.ClearPendingBattle();
		Device.PendingBattleTargetId = coopBase.BaseId;
		Device.PendingBattleIsNpc = true;
		Logger.Write($"[Alliance] AttackCoopBase player={avatar.UserID} alliance={alliance.AllianceId} base={CoopBaseIndex}");
		new NpcDataMessage(Device)
		{
			LevelID = Math.Max(1, coopBase.TileIndex),
			CoopBaseTileIndex = coopBase.TileIndex,
			ScoutMode = false,
			LevelFileOverride = string.IsNullOrEmpty(coopBase.LevelFile) ? "level/generate/harbor_empty.json" : coopBase.LevelFile,
			NpcGlobalIdOverride = coopBase.NpcGlobalId
		}.Send();
		// NpcDataMessage.Encode runs on Send and re-arms the pending battle for
		// the plain NPC flow (ClearPendingBattle + TargetId/IsNpc only), so the
		// coop recording must be armed AFTER the send or the ClearPendingBattle
		// inside Encode wipes it and ExecuteCommands/GoHome never see IsCoop -
		// the live "recording silently lost" bug.
		Device.PendingBattleIsCoop = true;
		CoopReplayManager.Begin(Device, alliance, coopBase);
		int missionId = alliance.CoopMission?.MissionId ?? -1;
		// The entry is only broadcast for a live mission: the client's
		// battle-log sidebar resolves each coop attack entry's tile through
		// MessageManager::isCurrentMission(entry.MissionId) and indexes its
		// list with the result - an entry that is "not the current mission"
		// becomes tile -1 and SIGSEGVs the log list the moment it opens.
		if (missionId > 0)
		{
			CoopAttackStreamEntry entry = new CoopAttackStreamEntry
			{
				BaseId = coopBase.BaseId,
				TileIndex = coopBase.TileIndex,
				MissionId = missionId,
				AttackerAvatarID = avatar.UserID,
				AttackerName = avatar.AvatarName ?? "",
				AttackerLevel = avatar.AvatarLevel,
				AttackerScore = avatar.m_vScore,
				AttackerNumberOnePosCounter = avatar.NumberOnePosCounter
			};
			ResourcesManager.SendAvatarStreamEntryToAllianceMembers(alliance.AllianceId, entry);
		}
		new CoopBaseRealTimeStatusMessage(Device)
		{
			CoopBase = coopBase.ToRealTime()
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
	}
}
