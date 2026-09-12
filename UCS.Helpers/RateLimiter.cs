using System;
using System.Collections.Concurrent;

namespace UCS.Helpers;

internal sealed class RateLimiter
{
    private readonly int _maxRequests;
    private readonly TimeSpan _window;
    private readonly ConcurrentDictionary<string, (int Count, DateTime WindowStart)> _state = new();

    public RateLimiter(int maxRequests, TimeSpan window)
    {
        _maxRequests = maxRequests;
        _window = window;
    }

    public bool Allow(string key)
    {
        DateTime now = DateTime.UtcNow;
        var updated = _state.AddOrUpdate(
            key,
            _ => (1, now),
            (_, prev) =>
            {
                if (now - prev.WindowStart > _window) return (1, now);
                return (prev.Count + 1, prev.WindowStart);
            });
        return updated.Count <= _maxRequests;
    }
}
