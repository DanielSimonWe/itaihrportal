using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Services;

public sealed class MailOutbox(AppOptions options, ILogger<MailOutbox> log)
{
    public Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default)
        => SendAsync(to, subject, body, html: null, ct);

    public async Task<bool> SendAsync(string to, string subject, string body, string? html, CancellationToken ct = default)
    {
        html ??= MailTemplate.FromPlain(options, subject, body);

        if (!options.MailEnabled)
        {
            if (options.IsDevelopment)
            {
                var dir = string.IsNullOrWhiteSpace(options.MailDropPath) ? Path.Combine("var", "dev", "mail") : options.MailDropPath;
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.txt");
                await File.WriteAllTextAsync(file, $"To: {to}\nSubject: {subject}\n\n{body}\n\n--- html ---\n{html}", ct);
            }
            log.LogInformation("E-Mail-Versand ist deaktiviert.");
            return false;
        }

        try
        {
            using var client = new SmtpClient(options.SmtpHost, options.SmtpPort)
            {
                EnableSsl = true,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 20000,
                Credentials = string.IsNullOrWhiteSpace(options.SmtpUser)
                    ? CredentialCache.DefaultNetworkCredentials
                    : new NetworkCredential(options.SmtpUser, options.SmtpPassword)
            };
            var from = string.IsNullOrWhiteSpace(options.SmtpFromName)
                ? new MailAddress(options.SmtpFrom!)
                : new MailAddress(options.SmtpFrom!, options.SmtpFromName);
            using var message = new MailMessage(from, new MailAddress(to))
            {
                Subject = subject,
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8,
                Body = body,
                IsBodyHtml = false
            };
            message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(body, Encoding.UTF8, MediaTypeNames.Text.Plain));
            message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html));
            await client.SendMailAsync(message, ct);
            log.LogInformation("E-Mail an {Recipient} gesendet.", to);
            return true;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "E-Mail an {Recipient} konnte nicht gesendet werden.", to);
            return false;
        }
    }
}
