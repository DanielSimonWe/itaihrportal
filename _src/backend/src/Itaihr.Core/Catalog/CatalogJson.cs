using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Itaihr.Core.Domain;

namespace Itaihr.Core.Catalog;

public static class CatalogJson
{
    public static Dictionary<string, object?> Payload(string? json)
    {
        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json) || json == "{}") return result;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return result;
            foreach (var prop in doc.RootElement.EnumerateObject())
                result[prop.Name] = Convert(prop.Value);
        }
        catch (JsonException)
        {
            return result;
        }
        return result;
    }

    public static Dictionary<string, object?> DirRow(CatalogEntry entry, bool english)
    {
        var row = Payload(entry.PayloadJson);
        row["t"] = entry.Title;
        row["p"] = entry.Publisher;
        row["u"] = entry.SourceUrl;
        row["d"] = english ? entry.DescriptionEn ?? entry.DescriptionDe : entry.DescriptionDe;
        row["l"] = entry.Location;
        row["c"] = entry.Country;
        row["dt"] = entry.PublishedOn?.ToString("yyyy-MM-dd");
        row["verified"] = entry.Verified;
        row["status"] = entry.Status.ToString();
        if (row.TryGetValue("g", out var tags) && tags is string tag && !string.IsNullOrWhiteSpace(tag))
            row["g"] = new[] { tag };
        if (!row.ContainsKey("p") || row["p"] is null) row["p"] = entry.Publisher;
        if ((!row.ContainsKey("d") || row["d"] is null) && row.TryGetValue("x", out var text))
            row["d"] = english ? entry.DescriptionEn ?? text : text;
        if (!row.ContainsKey("dt") && row.TryGetValue("d", out var date) && date is string ds && ds.Length >= 10 && ds[4] == '-')
            row["dt"] = ds;
        return row;
    }

    public static object JobRow(JobPosting job, bool english)
    {
        var payload = Payload(job.PayloadJson);
        return new
        {
            id = job.Id,
            t = job.Title,
            c = job.Publisher,
            apply = TestJobsCatalog.IsTestJob(job) ? "internal" : "external",
            o = job.Location,
            l = job.Country,
            m = job.WorkMode ?? Str(payload, "m"),
            a = job.Category ?? Str(payload, "a"),
            g = Str(payload, "g"),
            v = Str(payload, "v"),
            k = "job",
            e = job.EntryLevel,
            d = job.PublishedOn?.ToString("yyyy-MM-dd"),
            u = job.SourceUrl,
            s = job.SourceName,
            x = Teaser(english ? job.DescriptionEn ?? job.DescriptionDe : job.DescriptionDe),
            verified = job.Verified,
            status = job.Status.ToString()
        };
    }

    public static string? Str(Dictionary<string, object?> payload, string key)
        => payload.TryGetValue(key, out var value) ? value?.ToString() : null;

    public static string? Teaser(string? text, int max = 180)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        var cleaned = Regex.Replace(text, "<[^>]+>", " ");
        cleaned = WebUtility.HtmlDecode(cleaned);
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
        if (cleaned.Length <= max) return cleaned;
        var cut = cleaned[..max];
        var space = cut.LastIndexOf(' ');
        if (space >= 80) cut = cut[..space];
        return cut.TrimEnd('.', ',', ';', ':', '!', '?', '-') + " …";
    }

    private static object? Convert(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.TryGetInt64(out var n) ? n : value.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        JsonValueKind.Array => value.EnumerateArray().Select(Convert).ToList(),
        JsonValueKind.Object => value.EnumerateObject().ToDictionary(p => p.Name, p => Convert(p.Value)),
        _ => value.ToString()
    };
}
