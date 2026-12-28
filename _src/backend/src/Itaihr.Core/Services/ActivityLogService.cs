using System.Text.Json;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Services;

public sealed class ActivityLogService(
    AppDbContext db,
    IAdminDataSeal seal,
    ILogger<ActivityLogService> log)
{
    private static readonly HashSet<string> BlockedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "pass", "pwd", "token", "code", "otp", "totp", "cv", "html", "body", "message", "msg", "content", "secret"
    };

    public Task RecordAsync(Guid? userId, string kind, object? details = null, CancellationToken ct = default)
        => RecordAsync(userId, kind, "api", route: null, details, ct);

    public async Task RecordAsync(
        Guid? userId,
        string kind,
        string source,
        string? route,
        object? details = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(kind)) return;
        try
        {
            if (!seal.CanSeal)
            {
                log.LogWarning("Aktivität nicht versiegelt (kein Public Key): {Kind}", kind);
                return;
            }
            var payload = details ?? new { at = DateTimeOffset.UtcNow };
            db.ActivityEvents.Add(new ActivityEvent
            {
                UserId = userId,
                Kind = Clamp(kind, 40).ToLowerInvariant(),
                Source = NormalizeSource(source),
                Route = ClampRoute(route),
                SealCiphertext = seal.Seal(payload)
            });
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Aktivität {Kind} konnte nicht gespeichert werden.", kind);
        }
    }

    public async Task<int> IngestFeAsync(Guid? userId, JsonElement body, CancellationToken ct = default)
    {
        if (!seal.CanSeal) return 0;
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("events", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return 0;

        var accepted = 0;
        var now = DateTimeOffset.UtcNow;
        foreach (var ev in arr.EnumerateArray().Take(50))
        {
            if (ev.ValueKind != JsonValueKind.Object) continue;
            var kind = Str(ev, "kind");
            if (string.IsNullOrWhiteSpace(kind)) continue;
            var route = Str(ev, "route");
            var details = Scrub(ev);
            details["at"] = now;
            if (userId is { } uid) details["userId"] = uid;
            try
            {
                db.ActivityEvents.Add(new ActivityEvent
                {
                    UserId = userId,
                    Kind = Clamp(kind, 40).ToLowerInvariant(),
                    Source = "fe",
                    Route = ClampRoute(route),
                    SealCiphertext = seal.Seal(details)
                });
                accepted++;
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Frontend-Aktivität {Kind} übersprungen.", kind);
            }
        }
        if (accepted > 0)
            await db.SaveChangesAsync(ct);
        return accepted;
    }

    public async Task<object> ListAsync(
        string? kind,
        Guid? userId,
        string? source,
        string? route,
        bool openDetails,
        bool auditUnlocked,
        int take,
        CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 200);
        var q = db.ActivityEvents.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(kind))
            q = q.Where(a => a.Kind == kind.Trim().ToLowerInvariant());
        if (userId is { } uid)
            q = q.Where(a => a.UserId == uid);
        if (!string.IsNullOrWhiteSpace(source))
            q = q.Where(a => a.Source == source.Trim().ToLowerInvariant());
        if (!string.IsNullOrWhiteSpace(route))
        {
            var r = route.Trim();
            q = q.Where(a => a.Route != null && a.Route.Contains(r));
        }
        var rows = (await q.ToListAsync(ct)).OrderByDescending(a => a.CreatedAt).Take(take).ToList();
        var mayOpen = openDetails && auditUnlocked && seal.CanOpen;
        Dictionary<Guid, string>? emails = null;
        if (auditUnlocked)
        {
            var ids = rows.Where(a => a.UserId is not null).Select(a => a.UserId!.Value).Distinct().ToList();
            if (ids.Count > 0)
            {
                emails = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email, ct);
            }
        }
        return new
        {
            canOpenSeals = seal.CanOpen,
            auditUnlocked,
            detailsOpen = mayOpen,
            events = rows.Select(a =>
            {
                object? details = null;
                if (mayOpen)
                {
                    var opened = seal.TryOpen(a.SealCiphertext);
                    if (opened is not null)
                    {
                        try { details = JsonSerializer.Deserialize<JsonElement>(opened); }
                        catch { details = opened; }
                    }
                }
                string? email = null;
                if (auditUnlocked && a.UserId is { } id && emails is not null)
                    emails.TryGetValue(id, out email);
                return new
                {
                    id = a.Id,
                    userId = a.UserId,
                    email,
                    kind = a.Kind,
                    source = a.Source,
                    route = a.Route,
                    createdAt = a.CreatedAt,
                    details,
                    sealedDetails = details is null && !string.IsNullOrEmpty(a.SealCiphertext)
                };
            }).ToList()
        };
    }

    private static string NormalizeSource(string? source)
    {
        var s = (source ?? "api").Trim().ToLowerInvariant();
        return s is "fe" or "admin" or "api" ? s : "api";
    }

    private static string? ClampRoute(string? route)
    {
        if (string.IsNullOrWhiteSpace(route)) return null;
        var r = route.Trim();
        var q = r.IndexOf('?', StringComparison.Ordinal);
        if (q >= 0) r = r[..q];
        return Clamp(r, 200);
    }

    private static Dictionary<string, object?> Scrub(JsonElement ev)
    {
        var d = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in ev.EnumerateObject())
        {
            if (p.NameEquals("kind") || p.NameEquals("route")) continue;
            if (BlockedKeys.Contains(p.Name)) continue;
            d[p.Name] = JsonElementToObject(p.Value, depth: 0);
        }
        return d;
    }

    private static object? JsonElementToObject(JsonElement el, int depth)
    {
        if (depth > 3) return null;
        return el.ValueKind switch
        {
            JsonValueKind.String => Clamp(el.GetString() ?? "", 500),
            JsonValueKind.Number => el.TryGetInt64(out var l) ? l : el.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            JsonValueKind.Array => el.EnumerateArray().Take(20).Select(x => JsonElementToObject(x, depth + 1)).ToList(),
            JsonValueKind.Object => el.EnumerateObject()
                .Where(p => !BlockedKeys.Contains(p.Name))
                .Take(30)
                .ToDictionary(p => p.Name, p => JsonElementToObject(p.Value, depth + 1), StringComparer.OrdinalIgnoreCase),
            _ => null
        };
    }

    private static string Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";

    private static string Clamp(string s, int max) =>
        string.IsNullOrEmpty(s) ? "" : s.Length <= max ? s : s[..max];
}
