using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Database;
using UCS.Logic.Manager;

namespace UCS.Core;

public static class OutpostManager
{
    private const string DbPath = "Saves/outpost_ownership.json";
    private static JObject _db;
    private static readonly object _lock = new();

    private static JObject Outposts
    {
        get
        {
            lock (_lock)
            {
                if (_db == null)
                {
                    _db = GameStateStore.TryReadAllText(DbPath, out string json)
                        ? JObject.Parse(json)
                        : new JObject { ["outposts"] = new JObject() };
                }
                return (JObject)_db["outposts"];
            }
        }
    }

    private static void Save()
    {
        try
        {
            GameStateStore.WriteAllText(DbPath, _db.ToString());
        }
        catch
        {
            _db = null;
            throw;
        }
    }

    public static long GetOwner(int levelId)
    {
        lock (_lock) return Outposts[levelId.ToString()]?.Value<long>("owner") ?? 0;
    }

    public static string GetNpcName(int levelId)
    {
        lock (_lock) return Outposts[levelId.ToString()]?.Value<string>("npc");
    }

    public static string GetLevelFile(int levelId)
    {
        lock (_lock) return Outposts[levelId.ToString()]?.Value<string>("levelFile");
    }

    public static int GetOutpostRes(int levelId)
    {
        lock (_lock) return Outposts[levelId.ToString()]?.Value<int>("res") ?? 0;
    }

    public static int GetOutpostProduction(int levelId)
    {
        lock (_lock) return Outposts[levelId.ToString()]?.Value<int>("production") ?? 0;
    }

    public static void Capture(int levelId, string npcName, string levelFile,
        int outpostRes, int outpostProduction, long ownerId)
    {
        lock (_lock)
        {
            Outposts[levelId.ToString()] = new JObject
            {
                ["owner"]      = ownerId,
                ["npc"]        = npcName,
                ["levelFile"]  = levelFile,
                ["res"]        = outpostRes,
                ["production"] = outpostProduction,
                ["captured"]   = TimeManager.getLocalTimeStamp()
            };
            Save();
        }
    }

    public static void Release(int levelId)
    {
        lock (_lock)
        {
            Outposts.Remove(levelId.ToString());
            Save();
        }
    }

    // Returns the levelId of the first outpost owned by this player, or -1.
    public static int FindByOwner(long ownerId)
    {
        lock (_lock)
        {
            foreach (var prop in Outposts.Properties())
                if (prop.Value.Value<long>("owner") == ownerId)
                    return int.Parse(prop.Name);
            return -1;
        }
    }

    // Returns the levelId matching both ownerId and a specific levelId (for multi-outpost).
    public static int FindByOwnerAndId(long ownerId, int levelId)
    {
        lock (_lock)
        {
            string key = levelId.ToString();
            if (Outposts[key]?.Value<long>("owner") == ownerId)
                return levelId;
            return FindByOwner(ownerId); // fallback to any outpost
        }
    }

    // Per-player outpost save path.
    public static string GetSavePath(long playerId, int levelId) =>
        $"Saves/outpost/{playerId}_{levelId}.json";
}
