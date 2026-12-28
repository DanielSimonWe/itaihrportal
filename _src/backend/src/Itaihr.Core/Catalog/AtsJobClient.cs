using System.Text.Json;
using System.Xml.Linq;
using Itaihr.Core.Domain;
using Itaihr.Core.Services;

namespace Itaihr.Core.Catalog;

public sealed class AtsJobClient(SafeHttpFetcher http)
{
    public async Task<List<FoundJob>> FetchAsync(ImportSource source, CancellationToken ct = default)
    {
        var type = source.SourceType.ToLowerInvariant();
        return type switch
        {
            "greenhouse" => await Greenhouse(source, ct),
            "lever" => await Lever(source, ct),
            "ashby" => await Ashby(source, ct),
            "smartrecruiters" => await SmartRecruiters(source, ct),
            "personio" => await Personio(source, ct),
            _ => []
        };
    }

    public static ImportSource? FromJobUrl(string url, string employer, string? sourceName)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || PortalHosts.IsPortal(url)) return null;
        var host = uri.Host.ToLowerInvariant();
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (host.Contains("greenhouse.io") && parts.Length >= 1)
            return Source(employer, $"https://boards-api.greenhouse.io/v1/boards/{parts[0]}/jobs", "greenhouse", parts[0], sourceName);
        if (host.Contains("lever.co") && parts.Length >= 1)
            return Source(employer, $"https://api.lever.co/v0/postings/{parts[0]}?mode=json", "lever", parts[0], sourceName);
        if (host.Contains("ashbyhq.com") && parts.Length >= 1)
            return Source(employer, $"https://api.ashbyhq.com/posting-api/job-board/{parts[0]}", "ashby", parts[0], sourceName);
        if (host.Contains("smartrecruiters.com") && parts.Length >= 1)
            return Source(employer, $"https://api.smartrecruiters.com/v1/companies/{parts[0]}/postings?limit=100", "smartrecruiters", parts[0], sourceName);
        if (host.Contains("personio."))
            return Source(employer, $"https://{uri.Host}/xml?language=de", "personio", uri.Host, sourceName);
        return null;
    }

    private async Task<List<FoundJob>> Greenhouse(ImportSource source, CancellationToken ct)
    {
        var json = await http.GetStringAsync(source.Url, ct);
        if (json is null) return [];
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("jobs", out var jobs)) return [];
        var rows = new List<FoundJob>();
        foreach (var job in jobs.EnumerateArray())
        {
            var url = Str(job, "absolute_url");
            var title = Str(job, "title");
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(title) || PortalHosts.IsPortal(url)) continue;
            var loc = job.TryGetProperty("location", out var location) ? Str(location, "name") : null;
            var html = Str(job, "content");
            rows.Add(new FoundJob(title, source.EmployerName ?? source.Name, url, loc, loc, Html(html), ParseDate(Str(job, "updated_at")), source.Name, ValidityParser.FromText(Plain(html))));
        }
        return rows;
    }

    private async Task<List<FoundJob>> Lever(ImportSource source, CancellationToken ct)
    {
        var json = await http.GetStringAsync(source.Url, ct);
        if (json is null) return [];
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];
        var rows = new List<FoundJob>();
        foreach (var job in doc.RootElement.EnumerateArray())
        {
            var url = Str(job, "hostedUrl") ?? Str(job, "applyUrl");
            var title = Str(job, "text");
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(title) || PortalHosts.IsPortal(url)) continue;
            var loc = job.TryGetProperty("categories", out var cat) ? Str(cat, "location") : null;
            var created = job.TryGetProperty("createdAt", out var ts) && ts.TryGetInt64(out var ms)
                ? DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime)
                : (DateOnly?)null;
            var text = Str(job, "descriptionPlain") ?? Str(job, "description");
            rows.Add(new FoundJob(title, source.EmployerName ?? source.Name, url, loc, loc, text, created, source.Name, ValidityParser.FromText(text)));
        }
        return rows;
    }

    private async Task<List<FoundJob>> Ashby(ImportSource source, CancellationToken ct)
    {
        var json = await http.GetStringAsync(source.Url, ct);
        if (json is null) return [];
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("jobs", out var jobs)) return [];
        var rows = new List<FoundJob>();
        foreach (var job in jobs.EnumerateArray())
        {
            var url = Str(job, "jobUrl") ?? Str(job, "applyUrl");
            var title = Str(job, "title");
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(title) || PortalHosts.IsPortal(url)) continue;
            var loc = Str(job, "location");
            var text = Str(job, "descriptionPlain") ?? Str(job, "descriptionHtml");
            rows.Add(new FoundJob(title, source.EmployerName ?? source.Name, url, loc, loc, text, ParseDate(Str(job, "publishedAt")), source.Name, ValidityParser.FromText(Plain(text))));
        }
        return rows;
    }

    private async Task<List<FoundJob>> SmartRecruiters(ImportSource source, CancellationToken ct)
    {
        var json = await http.GetStringAsync(source.Url, ct);
        if (json is null) return [];
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("content", out var jobs)) return [];
        var rows = new List<FoundJob>();
        foreach (var job in jobs.EnumerateArray())
        {
            var id = Str(job, "id");
            var title = Str(job, "name");
            var company = source.BoardToken ?? "";
            var url = string.IsNullOrWhiteSpace(id) ? null : $"https://jobs.smartrecruiters.com/{company}/{id}";
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(title)) continue;
            string? loc = null, country = null;
            if (job.TryGetProperty("location", out var location))
            {
                loc = string.Join(", ", new[] { Str(location, "city"), Str(location, "country") }.Where(x => !string.IsNullOrWhiteSpace(x)));
                country = Str(location, "country");
            }
            rows.Add(new FoundJob(title, source.EmployerName ?? source.Name, url, loc, country, null, ParseDate(Str(job, "releasedDate")), source.Name, null));
        }
        return rows;
    }

    private async Task<List<FoundJob>> Personio(ImportSource source, CancellationToken ct)
    {
        var xml = await http.GetStringAsync(source.Url, ct);
        if (xml is null) return [];
        var doc = XDocument.Parse(xml);
        var rows = new List<FoundJob>();
        foreach (var job in doc.Descendants("position"))
        {
            var id = job.Element("id")?.Value;
            var title = job.Element("name")?.Value;
            var host = source.BoardToken ?? new Uri(source.Url).Host;
            var url = string.IsNullOrWhiteSpace(id) ? null : $"https://{host}/job/{id}";
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(title)) continue;
            var loc = job.Element("office")?.Value;
            var text = job.Element("jobDescriptions")?.Value;
            rows.Add(new FoundJob(title, source.EmployerName ?? source.Name, url, loc, loc, text, ParseDate(job.Element("createdAt")?.Value), source.Name, ValidityParser.FromText(text)));
        }
        return rows;
    }

    private static ImportSource Source(string employer, string url, string type, string token, string? sourceName) => new()
    {
        Name = string.IsNullOrWhiteSpace(sourceName) ? $"{employer} Karriere ({type})" : sourceName,
        Url = url,
        SourceType = type,
        Category = "job",
        EmployerName = employer,
        BoardToken = token,
        Region = "both",
        UsageAllowed = true,
        AutoPublish = false,
        Enabled = true,
        TrustLevel = 0,
        CheckMode = "full",
        SamplePercent = 100
    };

    private static string? Str(JsonElement el, string name)
        => el.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateOnly? ParseDate(string? value)
        => DateTimeOffset.TryParse(value, out var d) ? DateOnly.FromDateTime(d.UtcDateTime) : DateOnly.TryParse(value, out var day) ? day : null;

    private static string? Html(string? value)
    {
        var text = Plain(value);
        return text is { Length: > 400 } ? text[..400] : text;
    }

    private static string? Plain(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(value, "<[^>]+>", " "));
        return System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
    }
}

public sealed record FoundJob(string Title, string Employer, string Url, string? Location, string? Country, string? Description, DateOnly? PublishedOn, string SourceName, DateOnly? ValidUntil);
