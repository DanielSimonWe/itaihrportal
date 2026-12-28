using System.Collections.Concurrent;
using Itaihr.Core.Security;

namespace Itaihr.Core.Services;

public sealed class AuditUnlockStore(TokenHasher tokens, AppOptions options)
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _until = new(StringComparer.Ordinal);

    public (string Token, int Minutes) Issue()
    {
        var minutes = Math.Clamp(options.AuditUnlockMinutes, 1, 60);
        var raw = tokens.NewToken();
        _until[tokens.Hash(raw)] = DateTimeOffset.UtcNow.AddMinutes(minutes);
        return (raw, minutes);
    }

    public bool IsUnlocked(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var hash = tokens.Hash(raw);
        if (!_until.TryGetValue(hash, out var until)) return false;
        if (until > DateTimeOffset.UtcNow) return true;
        _until.TryRemove(hash, out _);
        return false;
    }

    public void Revoke(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return;
        _until.TryRemove(tokens.Hash(raw), out _);
    }
}
