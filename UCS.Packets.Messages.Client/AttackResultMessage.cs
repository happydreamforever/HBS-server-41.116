using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Combat;
using UCS.Logic;
using UCS.Logic.Enums;
using UCS.Logic.Manager;
using UCS.Logic.StreamEntry;
using UCS.Database;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client
{
    internal class AttackResultMessage : Message
    {
        internal int Stars = 0;
        internal int DestructionPct = 0;
        internal int LootGold = 0;
        internal int LootWood = 0;
        internal int LootStone = 0;
        internal int LootIron = 0;

        public AttackResultMessage(Device device, Reader reader)
            : base(device, reader)
        {
        }

        internal override void Decode()
        {
            Stars = Reader.ReadInt32();
            DestructionPct = Reader.ReadInt32();
            LootGold = Reader.ReadInt32();
            LootWood = Reader.ReadInt32();
            LootStone = Reader.ReadInt32();
            LootIron = Reader.ReadInt32();
            Logger.Write($"[AttackResult] stars={Stars} destruction={DestructionPct}% loot={LootGold}/{LootWood}/{LootStone}/{LootIron}");
        }

        internal override void Process()
        {
            if (Device.PendingBattleIsHammermanDefence)
            {
                ProcessHammermanDefence();
                return;
            }

            long attackerId = Device.Player.Avatar.UserID;
            long defenderId = Device.PendingBattleTargetId;
            bool isNpc = Device.PendingBattleIsNpc;

            if (defenderId == 0L)
            {
                Logger.Write("[AttackResult] No pending battle target");
                return;
            }

            int scoreChange = VictoryPointManager.CalculateScoreChange(Stars, DestructionPct, isNpc);
            VictoryPointManager.ApplyScoreChange(Device.Player.Avatar, scoreChange);
            VictoryPointManager.PersistAvatar(Device.Player.Avatar);

            if (!isNpc)
            {
                VictoryPointManager.ApplyDefenderScoreChange(defenderId, scoreChange);
                CombatStateManager.OnBattleEnd(defenderId, DestructionPct, attackerId, Stars, scoreChange);
                AddAttackLogEntry(defenderId, scoreChange, Stars > 0);
            }
            else
            {
                NpcBaseGenerationManager.AdvanceGeneration(defenderId);
            }

            Device.PendingBattleTargetId = 0L;
            Device.PendingBattleIsNpc = false;
            Device.PlayerState = State.LOGGED;

            new OwnHomeDataMessage(Device).Send();
            new AvatarStreamMessage(Device).Send();
            new CanProceedMessage(Device).Send();

            Logger.Write($"[AttackResult] Attacker {attackerId} vs Defender {defenderId} npc={isNpc} stars={Stars} VP change={scoreChange} new VP={Device.Player.Avatar.m_vScore}");
        }

        // Hammerman Strikes Back: the client just finished playing back the raid on
        // the player's own base. PendingBattleTargetId is the player, so the normal
        // branch would award VP to the attacker and immediately take it back from
        // the "defender", and would write a self-attack entry into the defence log.
        // Instead: treat a surviving headquarters (fewer than 3 stars) as a
        // successful defence, clear the wave, and refresh the client so the event
        // node / commodity show the next wave.
        private void ProcessHammermanDefence()
        {
            long playerId = Device.Player.Avatar.UserID;
            bool headquartersSurvived = Stars < 3;
            int stage = Device.Player.Avatar.HammermanStage;

            Device.PendingBattleTargetId = 0L;
            Device.PendingBattleIsNpc = false;
            Device.PendingBattleIsHammermanDefence = false;
            Device.PlayerState = State.LOGGED;

            if (headquartersSurvived)
            {
                Device.Player.Avatar.AdvanceHammermanStage();
            }

            VictoryPointManager.PersistAvatar(Device.Player.Avatar);

            new OwnHomeDataMessage(Device).Send();
            new AvatarStreamMessage(Device).Send();
            new CanProceedMessage(Device).Send();

            Logger.Write($"[AttackResult] Hammerman defence for player {playerId}: " +
                $"stars={Stars} destruction={DestructionPct}% survived={headquartersSurvived} " +
                $"stage {stage} -> {Device.Player.Avatar.HammermanStage}");
        }

        private void AddAttackLogEntry(long defenderId, int scoreChange, bool isVictory)
        {
            ClientAvatar defenderAvatar = new ClientAvatar();
            defenderAvatar.LoadFromJSONHBSimple(defenderId, "testtesttoken");

            long entryId = System.DateTime.UtcNow.Ticks;
            bool townHallDestroyed = Stars >= 3;

            var entry = new AttackLogAvatarStreamEntry
            {
                EntryID = entryId,
                IsNew = true,
                BattleReport = BattleReportData.CreateForAttack(
                    DestructionPct,
                    isVictory,
                    townHallDestroyed,
                    entryId),
                OwnAttack = new OwnAttackData
                {
                    TargetId = defenderId,
                    EvilEventType = -1,
                    TargetLevel = defenderAvatar.AvatarLevel,
                    TargetMedals = defenderAvatar.m_vScore,
                    TargetName = defenderAvatar.AvatarName
                }
            };

            string entryData = entry.SaveToJObject.ToString(Newtonsoft.Json.Formatting.None);
            ActivityLogManager.StoreActivityForActivityLog(
                Device.Player.Avatar.UserID,
                1,
                entryData,
                entryId,
                true);
        }
    }
}