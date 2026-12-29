using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Services;

public sealed class OpsNotify(AppOptions options, MailOutbox mail, ILogger<OpsNotify> log)
{
    public async Task EventAsync(string title, string body, CancellationToken ct = default)
    {
        var to = options.OpsNotifyEmail;
        if (string.IsNullOrWhiteSpace(to) || !to.Contains('@')) return;
        try
        {
            var text = $"{body.Trim()}\n\nZeit: {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm} UTC\nUmgebung: {options.EnvironmentName}\n{options.PublicBaseUrl.TrimEnd('/')}";
            await mail.SendAsync(to.Trim(), "ITAIHR: " + title, text, ct);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Hinweismail konnte nicht gesendet werden.");
        }
    }

    public async Task CustomerAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(to) || !to.Contains('@')) return;
        try
        {
            var html = MailTemplate.Html(options, subject.StartsWith("ITAIHR:", StringComparison.OrdinalIgnoreCase) ? subject[7..].Trim() : subject, body);
            await mail.SendAsync(to.Trim(), subject, body, html, ct);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Kundenmail konnte nicht gesendet werden.");
        }
    }
}
