using System.Collections.Concurrent;

namespace Itaihr.Core.Services;

public sealed class RateLimiter
{
    private readonly ConcurrentDictionary<string, Window> _windows = new();

    public bool Allow(string key, int limit, TimeSpan window)
    {
        var now = DateTimeOffset.UtcNow;
        var slot = _windows.AddOrUpdate(key,
            _ => new Window(now, 1),
            (_, current) => current.Start + window < now ? new Window(now, 1) : current with { Count = current.Count + 1 });
        return slot.Count <= limit;
    }

    private readonly record struct Window(DateTimeOffset Start, int Count);
}
