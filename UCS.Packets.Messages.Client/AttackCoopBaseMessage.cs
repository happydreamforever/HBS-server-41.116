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
		// Opens the spectate session (under-attack marker + 24165 broadcast)
		// for the fight just armed. Same ordering law as Begin above: the
		// recording must exist before anything references it.
		CoopSpectateManager.Register(Device, alliance, coopBase, CoopBaseIndex);
		// No stream entry is broadcast at attack START: the battle-log entry
		// for a coop attack is the Watch vehicle itself (its BattleReport
		// carries the replay id the View battle button needs), and no replay
		// exists until the battle ends. A replay-less type-30 entry here was
		// the live "View battle not available" bug - BattleLogPopover::
		// isReplayEnabled (0x229ea8) disables the button whenever
		// getAttackReplayId() is 0. CoopReplayManager.Finish broadcasts the
		// entry with the stored replay once GoHome lands; the under-attack
		// state meanwhile rides 24333/24166, not the stream.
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
