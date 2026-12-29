using Itaihr.Core.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Services;

public sealed class AdminActivityDigestService(
    AppDbContext db,
    AppOptions options,
    MailOutbox mail,
    ILogger<AdminActivityDigestService> log)
{
    public async Task<bool> RunAsync(CancellationToken ct = default)
    {
        TimeZoneInfo berlin;
        try
        {
            berlin = TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows() ? "W. Europe Standard Time" : "Europe/Berlin");
        }
        catch (TimeZoneNotFoundException)
        {
            berlin = TimeZoneInfo.Utc;
        }

        var nowBerlin = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, berlin);
        if (nowBerlin.Hour < 20) return false;

        var dayKey = nowBerlin.ToString("yyyy-MM-dd");
        var settingKey = "admin_digest_" + dayKey;
        if (await db.Settings.AnyAsync(x => x.Key == settingKey, ct))
            return false;

        var dayStart = new DateTimeOffset(nowBerlin.Year, nowBerlin.Month, nowBerlin.Day, 0, 0, 0, nowBerlin.Offset);
        var fromUtc = dayStart.ToUniversalTime();
        var toUtc = dayStart.AddDays(1).ToUniversalTime();
        var rows = (await db.ActivityEvents.AsNoTracking()
            .Where(e => e.Source == "admin")
            .Select(e => new { e.Kind, e.Route, e.CreatedAt })
            .ToListAsync(ct))
            .Where(e => e.CreatedAt >= fromUtc && e.CreatedAt < toUtc)
            .OrderBy(e => e.CreatedAt)
            .Take(500)
            .ToList();

        var to = string.IsNullOrWhiteSpace(options.OpsNotifyEmail) ? options.AdminEmail : options.OpsNotifyEmail;
        if (string.IsNullOrWhiteSpace(to) || !to.Contains('@'))
        {
            log.LogWarning("Admin-Digest übersprungen: keine Admin-Adresse.");
            return false;
        }

        var lines = rows.Count == 0
            ? "Heute keine Admin-Ereignisse."
            : string.Join('\n', rows.Select(r =>
                $"{TimeZoneInfo.ConvertTime(r.CreatedAt, berlin):HH:mm}  {r.Kind}  {r.Route ?? "—"}"));
        var body = $"Admin-Aktivität {dayKey}\n\n{lines}\n\n{options.PublicBaseUrl.TrimEnd('/')}/admin.html";
        var sent = await mail.SendAsync(to, $"ITAIHR Admin-Aktivität {dayKey}", body, ct);
        db.Settings.Add(new Domain.SystemSetting { Key = settingKey, Value = sent ? "sent" : "skipped" });
        await db.SaveChangesAsync(ct);
        log.LogInformation("Admin-Digest {Day}: {Count} Ereignisse, Mail={Sent}", dayKey, rows.Count, sent);
        return sent;
    }
}
