using System;
using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Logic.Enums;
using UCS.Packets;

namespace UCS.Logic.Manager;

// 30.125 rolls bonus loot locally. Preserve the actual native battle log;
// rolling again on GoHome would disagree with the battle-end screen.
internal sealed class BattleBonusLoot
{
    internal const int Marker = 0x43475401; // CGT, schema 1
    internal const int WordCount = 24;
    internal int Tile, Won, EndTick, Intel, IntelEligible, ExtraVp;
    internal readonly int[] Counts = new int[17]; // resources 3000005..3000021

    internal static BattleBonusLoot Read(Reader reader)
    {
        if (reader.BaseStream.Length - reader.BaseStream.Position != WordCount * 4)
            return null;
        if (reader.ReadInt32() != Marker) return null;
        var result = new BattleBonusLoot
        {
            Tile = reader.ReadInt32(), Won = reader.ReadInt32(), EndTick = reader.ReadInt32(),
            Intel = reader.ReadInt32(), IntelEligible = reader.ReadInt32(), ExtraVp = reader.ReadInt32()
        };
        long stones = 0, parts = 0;
        for (int i = 0; i < result.Counts.Length; i++)
        {
            int count = result.Counts[i] = reader.ReadInt32();
            if (count < 0 || count > 1024) return null;
            if (i < 12) stones += count;
            if (i >= 13) parts += count;
        }
        // PowerStone (row 17) is powder, not a battle drop. One HQ yields at
        // most one randomly selected prototype part. Boss stones are included.
        if (result.Tile < 0 || result.Won < 0 || result.Won > 1 ||
            result.EndTick <= 0 || result.EndTick > 216000 ||
            result.Intel < 0 || result.Intel > 1 || result.IntelEligible < 0 || result.IntelEligible > 1 ||
            result.ExtraVp < 0 || result.ExtraVp > 1 || result.Intel > result.IntelEligible || result.Counts[12] != 0 || stones > 1024 || parts > 1)
            return null;
        return result;
    }

    internal bool Matches(Device device)
    {
        return device.PlayerState == State.IN_BATTLE && device.PendingBattleBonusEligible &&
            !device.PendingBattleIsHammermanDefence && device.PendingBattleTargetId > 0 &&
            (device.PendingBattleIsNpc ? Tile == device.PendingBattleTargetId :
                device.PendingBattleTargetId != device.Player.Avatar.UserID);
    }

    internal void Credit(Device device)
    {
        if (!Matches(device) || Won != 1) return;
        ClientAvatar avatar = device.Player.Avatar;
        for (int i = 0; i < Counts.Length; i++)
        {
            if (Counts[i] == 0) continue;
            int id = 3000005 + i;
            long total = (long)TraderService.GetResource(avatar, id) + Counts[i];
            TraderService.SetResource(avatar, id, (int)Math.Min(int.MaxValue, total));
            Logger.Write($"[ChanceToGet] tile {Tile}: resource {id} +{Counts[i]} (native roll).");
        }
        if (ExtraVp == 1 && device.PendingBattleIsNpc && avatar.ExtraVpCollected < 200)
        {
            avatar.ExtraVpCollected++;
            VictoryPointManager.ApplyScoreChange(avatar, 1);
        }
        // Intel is a Task Force commodity, not a resources.csv inventory row.
        if (IntelEligible == 1 && avatar.AllianceId != 0 &&
            AllianceManager.Get(avatar.AllianceId)?.GetMember(avatar.UserID) != null)
        {
            avatar.IntelMisses = Intel == 1 ? 0 : Math.Min(100, avatar.IntelMisses + 1);
            if (Intel == 1) AllianceManager.CollectIntel(avatar.AllianceId, avatar.UserID);
        }
        Logger.Write($"[ChanceToGet] confirmed victory tile {Tile}, tick {EndTick}, Intel {Intel}; " +
            $"next Intel miss counter {avatar.IntelMisses}.");
    }
}
