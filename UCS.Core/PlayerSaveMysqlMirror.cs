using System;
using UCS.Database;
using UCS.Logic;

namespace UCS.Core;

// Compatibility name for existing callers. MongoDB is the only mutable store;
// a player save writes avatar and home together in one player document.
internal static class PlayerSaveMysqlMirror
{
    public static void Save(Level level)
    {
        if (level?.Avatar == null || level.homeBaseManager == null) return;
        lock (ResourcesManager.GetPlayerLock(level.Avatar.UserID))
        {
            Save(level.Avatar.UserID, level.Avatar.SaveTOJSONHBVer, level.homeBaseManager.jsonObject.ToString());
        }
    }

    public static void Save(long playerId, string avatarJson, string homeJson)
    {
        if (playerId <= 0) throw new ArgumentOutOfRangeException(nameof(playerId));
        if (string.IsNullOrEmpty(avatarJson)) throw new ArgumentException("Avatar JSON is required", nameof(avatarJson));
        if (string.IsNullOrEmpty(homeJson)) throw new ArgumentException("Home JSON is required", nameof(homeJson));
        lock (ResourcesManager.GetPlayerLock(playerId))
            GameStateStore.WritePlayer(playerId, avatarJson, homeJson);
    }

    public static void Ensure(long playerId, string avatarJson, string homeJson)
    {
        lock (ResourcesManager.GetPlayerLock(playerId))
            GameStateStore.EnsurePlayer(playerId, avatarJson, homeJson);
    }

    public static void SaveHome(long playerId, string homeJson)
    {
        lock (ResourcesManager.GetPlayerLock(playerId))
            GameStateStore.SaveHome(playerId, homeJson);
    }

    public static void SaveJsonFile(string stateKey, string jsonContent)
    {
        GameStateStore.WriteAllText(stateKey, jsonContent);
    }

    // Retained for old admin-command callers. Running servers never read legacy
    // JSON save directories; migration belongs to an explicit offline tool.
    public static (int Saved, int Skipped, int Failed) MigrateJsonSavesToMysql()
    {
        throw new NotSupportedException("JSON/MySQL migration is disabled. Import legacy saves into MongoDB with the offline migration tool.");
    }
}
