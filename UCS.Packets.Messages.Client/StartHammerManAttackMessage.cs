using UCS.Core;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Logic.Combat;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class StartHammerManAttackMessage : Message
{
    internal byte[] data;

    internal string hexString;

    public StartHammerManAttackMessage(Device device, Reader reader)
        : base(device, reader)
    {
    }

    internal override void Decode()
    {
    }

    internal override void Process()
    {
        long attackerId = Device.Player.Avatar.UserID;
        long defenderId = Device.PendingBattleTargetId;

        if (defenderId == 0L)
        {
            Logger.WriteDebug("StartHammerManAttack: no pending battle target, using self");
            defenderId = attackerId;
        }

        if (!Device.PendingBattleIsNpc && defenderId != attackerId)
        {
            // P2: shield/guard validation
            if (!CombatStateManager.CanAttack(attackerId, defenderId))
            {
                Logger.Write($"[Combat] attack refused: {attackerId} -> {defenderId} (target shielded/guarded)");
                new AttackHomeFailedMessage(Device) { Reason = 0 }.Send();
                return;
            }
            CombatStateManager.RecordAttack(attackerId, defenderId);

            // P3: Task Force war validation — if both players are in alliances at war,
            // enforce the war attack rules (per-player cap, distinct opponents).
            long attackerAlliance = Device.Player.Avatar.AllianceId;
            long defenderAlliance = GetPlayerAllianceId(defenderId);
            if (attackerAlliance != 0L && defenderAlliance != 0L && attackerAlliance != defenderAlliance)
            {
                string err = WarManager.ValidateTaskForceAttack(attackerAlliance, defenderAlliance, attackerId, defenderId);
                if (err != null)
                {
                    Logger.Write($"[War] task-force attack refused: {attackerId}(ally {attackerAlliance}) -> {defenderId}(ally {defenderAlliance}): {err}");
                    new AttackHomeFailedMessage(Device) { Reason = 2 }.Send();
                    return;
                }
            }
        }

        new HomeBattleReplayDataMessage(Device)
        {
            TargetPlayerId = defenderId,
            IsNpc = Device.PendingBattleIsNpc
        }.Send();
    }

    // P3: look up a player's alliance id from the in-memory level cache or save file.
    // Returns 0 if the player has no alliance.
    private static long GetPlayerAllianceId(long playerId)
    {
        // in-memory first
        if (ResourcesManager.m_vInMemoryLevels.TryGetValue(playerId, out Level lvl))
        {
            return lvl.Avatar != null ? lvl.Avatar.AllianceId : 0L;
        }
        // fall back to save file
        try
        {
            string path = $"Saves/pp/{playerId}.json";
            if (System.IO.File.Exists(path))
            {
                Newtonsoft.Json.Linq.JObject j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(path));
                Newtonsoft.Json.Linq.JToken t = j["AllianceId"];
                if (t != null && t.Type != Newtonsoft.Json.Linq.JTokenType.Null)
                    return t.Value<long>(0L);
            }
        }
        catch { }
        return 0L;
    }
}
