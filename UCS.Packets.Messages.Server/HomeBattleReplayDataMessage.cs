using System;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;
using UCS.Logic;
using UCS.Logic.Combat;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

// P1: HomeBattleReplayDataMessage (24114) now records against the real target
// whose PlayerID was captured by VisitedHomeDataMessage (for PvP) or
// NpcDataMessage (for NPC). The static replay.json + test_values.json is still
// used as the replay body, but it's patched with the target's real PlayerID,
// name, level, and alliance so the post-battle stats reflect the actual fight.
internal class HomeBattleReplayDataMessage : Message
{
    internal long TargetPlayerId = 0L;
    internal bool IsNpc = false;

    public HomeBattleReplayDataMessage(Device client)
        : base(client)
    {
        Identifier = 24114;
    }

    internal override void Encode()
    {
        long attackerId = Device.Player.Avatar.UserID;
        long targetId = TargetPlayerId != 0L ? TargetPlayerId : attackerId;

        // P3: if this is a Task Force attack, ensure the war target is marked as
        // attacked by the attacker. The actual stars/destruction are patched into
        // the replay below; the per-war record happens here so the count is
        // incremented even though the battle sim is still stubbed.
        if (!IsNpc && targetId != attackerId)
        {
            long attackerAlliance = Device.Player.Avatar.AllianceId;
            long defenderAlliance = ReadAllianceIdFromSave(targetId);
            if (attackerAlliance != 0L && defenderAlliance != 0L && attackerAlliance != defenderAlliance)
            {
                WarState war = WarManager.FindWarBetween(attackerAlliance, defenderAlliance);
                if (war != null && war.Phase == WarPhase.WarDay)
                {
                    // 1 star, 0% destruction — will be overridden by the actual
                    // battle result if/when the client reports it back.
                    WarManager.RecordTaskForceAttack(war, attackerId, targetId, stars: 1, destructionPct: 0);
                }
            }
        }

        string input = File.ReadAllText("Config/replay.json");
        Regex regex = new Regex("\\s");
        string text = regex.Replace(input, "");

        // P1: patch the replay with real attacker / target ids so the client shows
        // the correct names and scores in the post-battle screen. The original
        // replay.json is the only source of replay commands (the actual battle
        // simulation is still stubbed).
        try
        {
            JObject replay = JObject.Parse(text);
            JObject attackerInfo = new JObject
            {
                { "id", attackerId },
                { "name", Device.Player.Avatar.AvatarName ?? "" },
                { "level", Device.Player.Avatar.AvatarLevel },
                { "score", Device.Player.Avatar.m_vScore },
                { "alliance_id", Device.Player.Avatar.AllianceId }
            };
            JObject targetInfo = BuildTargetInfo(targetId);
            replay["attacker"] = attackerInfo;
            replay["defender"] = targetInfo;
            text = replay.ToString(Newtonsoft.Json.Formatting.None);
        }
        catch (Exception ex)
        {
            Logger.WriteDebug($"HomeBattleReplayDataMessage: patch failed ({ex.Message}), using raw replay");
        }

        Logger.WriteDebug(text);
        Data.AddCompressed(text);
        JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
        Data.AddRange(TestValueManager.ReadJToken(jObject["HomeBattleReplayDataMessage_end"]));
    }

    private JObject BuildTargetInfo(long targetId)
    {
        JObject info = new JObject
        {
            { "id", targetId },
            { "name", "NPC" },
            { "level", 1 },
            { "score", 0 },
            { "alliance_id", 0L }
        };

        if (IsNpc) return info;

        try
        {
            string path = $"Saves/pp/{targetId}.json";
            if (File.Exists(path))
            {
                JObject save = JObject.Parse(File.ReadAllText(path));
                info["name"] = save.Value<string>("AvatarName") ?? "Unknown";
                info["level"] = save.Value<int?>("Level") ?? 1;
                info["score"] = save.Value<int?>("Score") ?? 0;
                JToken alliance = save["AllianceId"];
                if (alliance != null && alliance.Type != JTokenType.Null)
                    info["alliance_id"] = alliance.Value<long>();
            }
        }
        catch { }
        return info;
    }

    private static long ReadAllianceIdFromSave(long playerId)
    {
        try
        {
            string path = $"Saves/pp/{playerId}.json";
            if (File.Exists(path))
            {
                JObject save = JObject.Parse(File.ReadAllText(path));
                JToken t = save["AllianceId"];
                if (t != null && t.Type != JTokenType.Null) return t.Value<long>();
            }
        }
        catch { }
        return 0L;
    }
}
