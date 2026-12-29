using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Itaihr.Core.Services;

public sealed record MailAction(string Label, string Url);

public static class MailTemplate
{
    private static readonly Regex UrlPattern = new(@"https?://[^\s<]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string Html(AppOptions options, string title, string text, MailAction? action = null, string? highlight = null)
    {
        var baseUrl = options.PublicBaseUrl.TrimEnd('/');
        var logo = HtmlEncode(baseUrl + "/assets/itaihr-logo-mail.png");
        var body = Paragraphs(text);
        var highlightHtml = string.IsNullOrWhiteSpace(highlight)
            ? ""
            : $"""
               <tr><td style="padding:4px 0 22px;">
                 <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f4f2ec;border:1px solid #e8e4db;border-radius:12px;">
                   <tr><td style="padding:16px 18px;text-align:center;">
                     <div style="font-family:Helvetica,Arial,sans-serif;font-size:11px;font-weight:700;letter-spacing:.12em;text-transform:uppercase;color:#8e3531;margin-bottom:8px;">Bestätigungscode</div>
                     <div style="font-family:ui-monospace,Menlo,Consolas,monospace;font-size:30px;letter-spacing:.2em;color:#16130f;font-weight:700;">{HtmlEncode(highlight)}</div>
                   </td></tr>
                 </table>
               </td></tr>
               """;
        var button = action is null || string.IsNullOrWhiteSpace(action.Url)
            ? ""
            : $"""
               <tr><td style="padding:4px 0 18px;">
                 <a href="{HtmlEncode(action.Url)}" style="display:inline-block;background:#8e3531;color:#ffffff;text-decoration:none;font-family:Helvetica,Arial,sans-serif;font-weight:700;font-size:15px;line-height:1;padding:14px 22px;border-radius:8px;">{HtmlEncode(action.Label)}</a>
               </td></tr>
               <tr><td style="padding:0 0 8px;font-family:Helvetica,Arial,sans-serif;font-size:13px;line-height:1.55;color:#5c554c;">Falls der Button nicht funktioniert, kopieren Sie diesen Link:<br>
                 <a href="{HtmlEncode(action.Url)}" style="color:#8e3531;word-break:break-all;">{HtmlEncode(action.Url)}</a>
               </td></tr>
               """;

        return $"""
            <!doctype html>
            <html lang="de">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width,initial-scale=1">
              <title>{HtmlEncode(title)}</title>
            </head>
            <body style="margin:0;padding:0;background:#faf9f6;color:#16130f;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#faf9f6;padding:28px 12px;">
                <tr><td align="center">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:580px;background:#ffffff;border:1px solid #e8e4db;border-radius:16px;overflow:hidden;">
                    <tr>
                      <td style="height:4px;width:33.33%;background:#111111;font-size:0;line-height:0;">&nbsp;</td>
                      <td style="height:4px;width:33.33%;background:#8e3531;font-size:0;line-height:0;">&nbsp;</td>
                      <td style="height:4px;width:33.34%;background:#c2a766;font-size:0;line-height:0;">&nbsp;</td>
                    </tr>
                    <tr><td colspan="3" style="padding:26px 28px 8px;background:#faf9f6;">
                      <a href="{HtmlEncode(baseUrl)}" style="text-decoration:none;">
                        <img src="{logo}" width="220" alt="ITAIHR – IT &amp; AI Service for HR" style="display:block;width:220px;max-width:100%;height:auto;border:0;">
                      </a>
                    </td></tr>
                    <tr><td colspan="3" style="padding:18px 28px 6px;background:#ffffff;">
                      <div style="font-family:Helvetica,Arial,sans-serif;font-size:12px;font-weight:700;letter-spacing:.1em;text-transform:uppercase;color:#8e3531;">ITAIHR</div>
                      <h1 style="margin:8px 0 0;font-family:Helvetica,Arial,sans-serif;font-size:26px;line-height:1.25;color:#16130f;">{HtmlEncode(title)}</h1>
                    </td></tr>
                    <tr><td colspan="3" style="padding:10px 28px 22px;background:#ffffff;font-family:Helvetica,Arial,sans-serif;font-size:16px;line-height:1.6;color:#16130f;">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0">
                        <tr><td style="padding:4px 0 12px;color:#5c554c;">{body}</td></tr>
                        {highlightHtml}
                        {button}
                      </table>
                    </td></tr>
                    <tr><td colspan="3" style="padding:20px 28px 22px;background:#faf9f6;border-top:1px solid #e8e4db;">
                      <img src="{logo}" width="160" alt="ITAIHR" style="display:block;width:160px;max-width:100%;height:auto;border:0;margin-bottom:12px;">
                      <div style="font-family:Helvetica,Arial,sans-serif;font-size:13px;line-height:1.6;color:#5c554c;">Alles, was IT und AI für Human Resources wichtig macht – an einem Ort.</div>
                      <div style="font-family:Helvetica,Arial,sans-serif;font-size:12px;line-height:1.7;color:#877c71;margin-top:12px;">
                        softwarenaut GmbH · Max-Planck-Straße 4 · 85609 Dornach bei München<br>
                        <a href="{HtmlEncode(baseUrl)}" style="color:#8e3531;text-decoration:none;">{HtmlEncode(baseUrl.Replace("https://", "").Replace("http://", ""))}</a>
                        · <a href="{HtmlEncode(baseUrl + "/impressum.html")}" style="color:#8e3531;text-decoration:none;">Impressum</a>
                        · <a href="{HtmlEncode(baseUrl + "/datenschutz.html")}" style="color:#8e3531;text-decoration:none;">Datenschutz</a>
                      </div>
                    </td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }

    public static string FromPlain(AppOptions options, string subject, string text)
    {
        var title = subject.StartsWith("ITAIHR:", StringComparison.OrdinalIgnoreCase)
            ? subject[7..].Trim()
            : subject;
        var url = UrlPattern.Match(text).Value.TrimEnd('.', ',', ';');
        MailAction? action = string.IsNullOrWhiteSpace(url) ? null : new MailAction("Weiter zu ITAIHR", url);
        var cleaned = string.IsNullOrWhiteSpace(url) ? text : text.Replace(url, "").Trim();
        return Html(options, title, cleaned, action);
    }

    private static string Paragraphs(string text)
    {
        var blocks = text.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.None);
        var html = new StringBuilder();
        foreach (var block in blocks)
        {
            var lines = block.Split('\n').Select(line => Linkify(HtmlEncode(line)));
            html.Append("<p style=\"margin:0 0 12px;\">").Append(string.Join("<br>", lines)).Append("</p>");
        }
        return html.ToString();
    }

    private static string Linkify(string encoded)
        => UrlPattern.Replace(encoded, match => $"<a href=\"{match.Value}\" style=\"color:#8e3531;\">{match.Value}</a>");

    private static string HtmlEncode(string value) => WebUtility.HtmlEncode(value);
}
