using System.Security.Cryptography;

static class SessionAuth
{
    public const string UserCookie = "itaihr_user";
    public const string ProviderCookie = "itaihr_provider";
    public const string AdminCookie = "itaihr_admin";
    public const string CsrfCookie = "itaihr_csrf";
    public const string CsrfHeader = "X-CSRF-Token";

    public static string? UserToken(HttpRequest req)
        => First(req.Headers["X-User-Token"], req.Headers["X-Provider-Token"], req.Cookies[UserCookie], req.Cookies[ProviderCookie]);

    public static string? ProviderToken(HttpRequest req)
        => First(req.Headers["X-Provider-Token"], req.Cookies[ProviderCookie], req.Cookies[UserCookie]);

    public static string? AdminToken(HttpRequest req)
        => First(req.Headers["X-Admin-Token"], req.Cookies[AdminCookie]);

    public static bool HasHeaderAuth(HttpRequest req)
        => !string.IsNullOrWhiteSpace(req.Headers["X-User-Token"])
           || !string.IsNullOrWhiteSpace(req.Headers["X-Provider-Token"])
           || !string.IsNullOrWhiteSpace(req.Headers["X-Admin-Token"]);

    public static bool HasSessionCookie(HttpRequest req)
        => !string.IsNullOrWhiteSpace(req.Cookies[UserCookie])
           || !string.IsNullOrWhiteSpace(req.Cookies[ProviderCookie])
           || !string.IsNullOrWhiteSpace(req.Cookies[AdminCookie]);

    public static void SetSession(HttpResponse response, HttpRequest request, string cookie, string token, int hours)
    {
        response.Cookies.Append(cookie, token, Cookie(request, httpOnly: true, hours));
        EnsureCsrf(response, request);
    }

    public static void ClearSessions(HttpResponse response, HttpRequest request)
    {
        var expired = Cookie(request, httpOnly: true, hours: 0);
        expired.Expires = DateTimeOffset.UnixEpoch;
        response.Cookies.Append(UserCookie, "", expired);
        response.Cookies.Append(ProviderCookie, "", expired);
        response.Cookies.Append(AdminCookie, "", expired);
    }

    public static void EnsureCsrf(HttpResponse response, HttpRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.Cookies[CsrfCookie])) return;
        var value = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        response.Cookies.Append(CsrfCookie, value, Cookie(request, httpOnly: false, hours: 12));
        request.HttpContext.Items[CsrfCookie] = value;
    }

    public static bool CsrfValid(HttpRequest request)
    {
        var cookie = request.Cookies[CsrfCookie] ?? request.HttpContext.Items[CsrfCookie] as string;
        var header = request.Headers[CsrfHeader].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(cookie) || string.IsNullOrWhiteSpace(header) || cookie.Length != header.Length)
            return false;
        return CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(cookie),
            System.Text.Encoding.UTF8.GetBytes(header));
    }

    private static CookieOptions Cookie(HttpRequest request, bool httpOnly, int hours) => new()
    {
        HttpOnly = httpOnly,
        Secure = request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = hours <= 0 ? TimeSpan.Zero : TimeSpan.FromHours(hours),
        IsEssential = true
    };

    private static string? First(params string?[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
