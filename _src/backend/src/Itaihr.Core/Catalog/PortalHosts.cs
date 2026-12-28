namespace Itaihr.Core.Catalog;

public static class PortalHosts
{
    private static readonly string[] Hosts =
    [
        "indeed.", "stepstone.", "linkedin.", "xing.", "glassdoor.", "monster.",
        "stellenanzeigen.", "kimeta.", "jobware.", "arbeitsagentur.", "jobboerse.",
        "google.com/search", "jooble.", "adzuna.", "talent.com", "reed.co.uk",
        "totaljobs.", "infojobs.", "welcome to the jungle", "welcometothejungle."
    ];

    public static bool IsPortal(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        var host = uri.Host + uri.AbsolutePath;
        return Hosts.Any(h => host.Contains(h, StringComparison.OrdinalIgnoreCase));
    }
}
