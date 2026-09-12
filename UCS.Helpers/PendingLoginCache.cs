#nullable enable
using System;
using System.Collections.Concurrent;

namespace UCS.Helpers;

internal static class PendingLoginCache
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(120);

    private static readonly ConcurrentDictionary<string, (long PlayerId, string PassToken, DateTime ExpiresAt)>
        _pending = new();

    public static void Record(string ip, long playerId, string passToken)
    {
        if (string.IsNullOrEmpty(ip)) return;
        _pending[ip] = (playerId, passToken, DateTime.UtcNow + Ttl);
    }

    public static bool TryConsume(string ip, out long playerId, out string passToken)
    {
        playerId = 0;
        passToken = "";
        if (string.IsNullOrEmpty(ip)) return false;
        if (!_pending.TryRemove(ip, out var entry)) return false;
        if (DateTime.UtcNow > entry.ExpiresAt) return false;
        playerId = entry.PlayerId;
        passToken = entry.PassToken;
        return true;
    }
}
