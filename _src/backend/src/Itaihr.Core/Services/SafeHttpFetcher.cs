using System.Net;
using System.Net.Sockets;

namespace Itaihr.Core.Services;

public sealed class SafeHttpFetcher(HttpClient http) : ILinkChecker
{
    public async Task<LinkProbe> CheckAsync(string url, CancellationToken ct = default)
    {
        if (!await IsAllowedAsync(url, ct))
            return new LinkProbe(LinkState.Unknown, 0, "Adresse nicht erlaubt oder gerade nicht auflösbar");
        try
        {
            var head = await SendAsync(HttpMethod.Head, url, ct);
            if (head.State != LinkState.Unknown || head.Status is not (405 or 403 or 501 or 0)) return head;
            return await SendAsync(HttpMethod.Get, url, ct);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new LinkProbe(LinkState.Unknown, 0, "Zeitüberschreitung");
        }
        catch (HttpRequestException)
        {
            return new LinkProbe(LinkState.Unknown, 0, "Abruf fehlgeschlagen");
        }
    }

    private async Task<LinkProbe> SendAsync(HttpMethod method, string url, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(12));
        using var req = new HttpRequestMessage(method, url);
        req.Headers.TryAddWithoutValidation("User-Agent", Environment.GetEnvironmentVariable("IMPORT_USER_AGENT") ?? "ITAIHR-Importer/1.0 (+https://itaihr.com)");
        req.Headers.TryAddWithoutValidation("Accept", "text/html,application/json;q=0.8,*/*;q=0.5");
        using var res = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        var code = (int)res.StatusCode;
        if (code is 404 or 410) return new LinkProbe(LinkState.Dead, code, $"HTTP {code}");
        if (code is >= 200 and < 400) return new LinkProbe(LinkState.Alive, code, $"HTTP {code}");
        return new LinkProbe(LinkState.Unknown, code, $"HTTP {code}");
    }

    public async Task<string?> GetStringAsync(string url, CancellationToken ct = default)
    {
        if (!await IsAllowedAsync(url, ct)) return null;
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.TryAddWithoutValidation("User-Agent", Environment.GetEnvironmentVariable("IMPORT_USER_AGENT") ?? "ITAIHR-Importer/1.0 (+https://itaihr.com)");
        req.Headers.TryAddWithoutValidation("Accept", "application/json, application/xml, text/xml, text/html;q=0.8");
        using var res = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!res.IsSuccessStatusCode) return null;
        var len = res.Content.Headers.ContentLength;
        if (len is > 2_000_000) return null;
        var text = await res.Content.ReadAsStringAsync(ct);
        return text.Length > 2_000_000 ? null : text;
    }

    public static async Task<bool> IsAllowedAsync(string url, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps) return false;
        if (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.Host, ct);
            return addresses.All(IsPublic);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsPublic(IPAddress address)
    {
        if (IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal) return false;
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            if (b[0] == 10 || b[0] == 127 || b[0] == 0) return false;
            if (b[0] == 169 && b[1] == 254) return false;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return false;
            if (b[0] == 192 && b[1] == 168) return false;
        }
        return true;
    }
}
