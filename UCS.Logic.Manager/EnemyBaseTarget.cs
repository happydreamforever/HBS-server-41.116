using System;
using UCS.Core;
using UCS.Database;
using UCS.Files.CSV_Logic;
using UCS.Helpers;
using UCS.Packets;

namespace UCS.Logic.Manager;

// The plain "Enemy Base" npc islands (regions.csv TID_NPC_BASE nodes the client
// labels "Enemy Base!") normally serve a generated npc layout and leave no
// trace anywhere when beaten. EnemyBasePlayerId pins a REAL saved player
// behind those tiles: scouting/attacking one serves that player's actual base,
// and a won raid settles as PvP - the raid lands in THEIR battle log with the
// retaliate path (GoHomeMessage.PlaceRetaliationTarget), so two accounts can
// fight the retaliate loop against each other. 0 disables the feature.
internal static class EnemyBaseTarget
{
    internal const string ConfigKey = "EnemyBasePlayerId";

    // Call-time read like the other config keys, so a config edit plus restart
    // repoints every Enemy Base tile without a rebuild.
    internal static long PlayerId()
    {
        string raw = Utils.ParseConfigString(ConfigKey, "0");
        return long.TryParse(raw, out long id) ? id : 0;
    }

    // The battle must not hand the attacker a failed packet when the id is
    // stale - NpcDataMessage reads the save with no fallback of its own.
    internal static bool PlayerExists()
    {
        long id = PlayerId();
        return id > 0 && GameStateStore.Exists($"Saves/level/{id}.json");
    }

    // True when the tile is a plain npc island for THIS attacker: no
    // PvpTargetStore placement lives on it (those keep their own real
    // opponents and retaliate flow) and the regions.csv node is an npc base
    // node - the same node names NpcDataMessage binds npc rows by. The home
    // region's islands are the scripted tutorial fights and the boss tiles
    // keep their event battles (the same exclusions the 24133 binding makes),
    // so the pin only claims generic enemy bases in explored regions.
    internal static bool IsEnemyBaseTile(Device device, int tile)
    {
        if (device?.Player?.Avatar == null || tile <= 0)
        {
            return false;
        }
        long attacker = device.Player.Avatar.UserID;
        long enemy = PlayerId();
        if (enemy <= 0 || enemy == attacker)
        {
            return false;
        }
        if (PvpTargetStore.OpponentFor(attacker, tile) > 0)
        {
            return false;
        }
        int nodeIdx = tile & 255;
        Regions regions = CSVManager.Tables.GetWithGlobalID((tile >> 8) + 38000000) as Regions;
        string nodeName = regions?.Nodes != null && nodeIdx >= 0 && nodeIdx < regions.Nodes.Length
            ? regions.Nodes[nodeIdx]
            : null;
        bool npcNode = string.Equals(nodeName, "npc_base", StringComparison.Ordinal)
            || string.Equals(nodeName, "npc_outpost", StringComparison.Ordinal);
        if (!npcNode)
        {
            return false;
        }
        // Logged at debug so a tap on a special island explains why it stayed
        // vanilla - the tutorial island sits right next to the home island and
        // reads as just another "Enemy Base!" on the map.
        if ((tile >> 8) == 0 ||
            tile == ClientAvatar.DrTTropicalTile || tile == ClientAvatar.DrTVolcanoTile ||
            tile == 14848 || tile == ClientAvatar.GearheartTile)
        {
            Logger.WriteDebug($"[EnemyBase] tile {tile} skipped - home-region tutorial or boss island, keeping its vanilla battle.");
            return false;
        }
        return true;
    }
}
