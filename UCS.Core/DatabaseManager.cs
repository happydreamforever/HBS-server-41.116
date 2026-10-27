using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UCS.Database;
using UCS.Logic;
using UCS.Logic.Clan;

namespace UCS.Core;

// Legacy entry points all use the same MongoDB player document, regardless of
// a caller's historical Save enum. Redis/MySQL are not persistence fallbacks.
internal class DatabaseManager
{
    public void CreateAccount(Level player)
    {
        PlayerSaveMysqlMirror.Ensure(player.Avatar.UserID, player.Avatar.SaveTOJSONHBVer,
            player.homeBaseManager.jsonObject.ToString());
    }

    public Level GetAccount(long playerId)
    {
        if (!GameStateStore.TryReadPlayer(playerId, out _, out _)) return null;
        return new Level(playerId, null);
    }

    public List<long> GetAllPlayerIds() => GameStateStore.GetPlayerIds().ToList();

    public List<long> GetAllClanIds() => AllianceManager.All().Select(alliance => alliance.AllianceId).ToList();

    public long GetMaxAllianceId() => GetAllClanIds().DefaultIfEmpty(0L).Max();

    public long GetMaxPlayerId() => GameStateStore.GetMaximumPlayerId();

    public Task Save(Level player)
    {
        Persist(player);
        return Task.CompletedTask;
    }

    public Task Save(List<Level> players, UCS.Logic.Enums.Save mode = UCS.Logic.Enums.Save.HBSimple)
    {
        if (players == null) throw new ArgumentNullException(nameof(players));
        foreach (Level player in players) Persist(player);
        return Task.CompletedTask;
    }

    private static void Persist(Level player)
    {
        if (player?.Avatar == null || player.homeBaseManager == null) return;
        lock (ResourcesManager.GetPlayerLock(player.Avatar.UserID))
        {
            player.homeBaseManager.ProcessHomeBase();
            PlayerSaveMysqlMirror.Save(player);
        }
    }
}
