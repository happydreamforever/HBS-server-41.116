using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;
using UCS.Logic.Combat;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

// P3: WarAttackResultMessage. Sent after a war attack completes. Records the
// attack in WarManager and reports stars + destruction. Wire format not fully
// decompiled; body falls back to test_values.json with real values patched in.
internal class WarAttackResultMessage : Message
{
    internal long WarId = 0L;
    internal int Stars = 0;
    internal int DestructionPct = 0;
    internal int LootGold = 0;
    internal int LootWood = 0;
    internal int LootStone = 0;
    internal int LootIron = 0;

    public WarAttackResultMessage(Device client) : base(client)
    {
        Identifier = 24410;
    }

    internal override void Encode()
    {
        long attackerId = Device.Player.Avatar.UserID;
        WarState war = WarId != 0L ? WarManager.GetOrCreate(WarId) : WarManager.FindActiveWarForAlliance(Device.Player.Avatar.AllianceId);
        if (war != null)
        {
            WarManager.RecordTaskForceAttack(war, attackerId, Device.PendingBattleTargetId, Stars, DestructionPct);
        }
        JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
        JArray body = (JArray)jObject["WarAttackResultMessage"].DeepClone();
        JObject result = (JObject)body[0];
        result["stars"] = Stars;
        result["destruction_pct"] = DestructionPct;
        result["loot_gold"] = LootGold;
        result["loot_wood"] = LootWood;
        result["loot_stone"] = LootStone;
        result["loot_iron"] = LootIron;
        result["attacker_id"] = attackerId;
        if (war != null)
        {
            result["war_id"] = war.WarId;
            result["attacks_remaining"] = WarManager.RemainingAttacks(war, attackerId);
        }
        Data.AddString(result.ToString(Newtonsoft.Json.Formatting.None));
        Logger.Write($"[War] attack result stars={Stars} dest={DestructionPct}% war={war?.WarId}");
    }
}
