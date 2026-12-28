using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Services;

public sealed class MailOutbox(AppOptions options, ILogger<MailOutbox> log)
{
    public async Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        if (!options.MailEnabled)
        {
            if (options.IsDevelopment)
            {
                var dir = string.IsNullOrWhiteSpace(options.MailDropPath) ? Path.Combine("var", "dev", "mail") : options.MailDropPath;
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.txt");
                await File.WriteAllTextAsync(file, $"To: {to}\nSubject: {subject}\n\n{body}", ct);
            }
            log.LogInformation("E-Mail-Versand ist deaktiviert.");
            return false;
        }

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
            Body = body,
            SubjectEncoding = System.Text.Encoding.UTF8,
            BodyEncoding = System.Text.Encoding.UTF8
        };
        await client.SendMailAsync(message, ct);
        log.LogInformation("E-Mail an {Recipient} gesendet.", to);
        return true;
    }
}
