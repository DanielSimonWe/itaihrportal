using System.Text.Json;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itaihr.Core.Catalog;

public sealed class CatalogImportService(AppDbContext db, AppOptions options)
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public async Task<ImportRun> ImportExistingCatalogAsync(CancellationToken ct = default)
    {
        var run = new ImportRun { Status = "running", Message = "Vorhandener Katalog, Status ungeprüft" };
        db.ImportRuns.Add(run);
        if (!await db.ImportSources.AnyAsync(x => x.Name == "Vorhandener Katalog", ct))
        {
            db.ImportSources.Add(new ImportSource
            {
                Name = "Vorhandener Katalog",
                Url = "local://catalog",
                SourceType = "catalog",
                Category = "snapshot",
                UsageAllowed = true,
                AutoPublish = false,
                Enabled = true,
                TrustLevel = 0
            });
        }
        await db.SaveChangesAsync(ct);

        var root = options.CatalogRoot;
        var created = 0;
        var updated = 0;
        var duplicates = 0;
        var fetched = 0;

        created += await ImportJobsAsync(root, ct);
        foreach (var kind in new[] { "jobs", "trainings", "software", "ai", "providers", "news", "events" })
        {
            var de = Path.Combine(root, "data", "dir", $"{kind}.json");
            var en = Path.Combine(root, "en", "data", "dir", $"{kind}.json");
            if (!File.Exists(de)) continue;
            var deRows = JsonSerializer.Deserialize<List<DirRow>>(await File.ReadAllTextAsync(de, ct), JsonOpts) ?? [];
            var enRows = File.Exists(en)
                ? JsonSerializer.Deserialize<List<DirRow>>(await File.ReadAllTextAsync(en, ct), JsonOpts) ?? []
                : [];
            var enByUrl = enRows.Where(x => !string.IsNullOrWhiteSpace(x.u)).GroupBy(x => x.u!).ToDictionary(g => g.Key, g => g.First());
            fetched += deRows.Count;
            foreach (var row in deRows)
            {
                if (string.IsNullOrWhiteSpace(row.u) || string.IsNullOrWhiteSpace(row.t)) continue;
                enByUrl.TryGetValue(row.u, out var enRow);
                var result = await UpsertDirAsync(kind, row, enRow, ct);
                if (result == 1) created++;
                else if (result == 2) updated++;
                else duplicates++;
            }
        }

        await db.SaveChangesAsync(ct);
        run.Fetched = fetched;
        run.Created = created;
        run.Updated = updated;
        run.Duplicates = duplicates;
        run.Status = "ok";
        run.FinishedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return run;
    }

    private async Task<int> ImportJobsAsync(string root, CancellationToken ct)
    {
        var path = Path.Combine(root, "data", "jobs.js");
        if (!File.Exists(path)) return 0;
        var text = await File.ReadAllTextAsync(path, ct);
        var json = ExtractJson(text);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("jobs", out var jobs)) return 0;
        var created = 0;
        foreach (var job in jobs.EnumerateArray())
        {
            var url = job.GetProperty("u").GetString() ?? "";
            if (string.IsNullOrWhiteSpace(url)) continue;
            var existing = await db.Jobs.FirstOrDefaultAsync(x => x.SourceUrl == url, ct);
            var published = ParseDate(job.TryGetProperty("d", out var d) ? d.GetString() : null);
            var description = job.TryGetProperty("x", out var x) ? x.GetString() : null;
            var title = job.GetProperty("t").GetString() ?? "";
            var validUntil = ValidityParser.FromText(title) ?? ValidityParser.FromText(description);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var expired = validUntil is { } until ? until < today : published is { } p && p < today.AddDays(-45);
            if (existing is null)
            {
                db.Jobs.Add(new JobPosting
                {
                    SourceUrl = url,
                    Title = title,
                    Publisher = job.TryGetProperty("c", out var c) ? c.GetString() ?? "" : "",
                    DescriptionDe = description,
                    Location = job.TryGetProperty("o", out var o) ? o.GetString() : null,
                    Country = job.TryGetProperty("l", out var l) ? l.GetString() : null,
                    PublishedOn = published,
                    WorkMode = job.TryGetProperty("m", out var m) ? m.GetString() : null,
                    Category = job.TryGetProperty("a", out var a) ? a.GetString() : null,
                    EntryLevel = job.TryGetProperty("e", out var e) && e.ValueKind == JsonValueKind.True,
                    TagsJson = job.TryGetProperty("g", out var g) ? JsonSerializer.Serialize(g.GetString()) : "[]",
                    SourceName = job.TryGetProperty("s", out var s) ? s.GetString() : "jobs.js",
                    Status = expired ? CatalogStatus.Archived : CatalogStatus.ImportedUnverified,
                    Verified = false,
                    ValidUntil = validUntil,
                    ArchiveReason = expired ? validUntil is { } day ? $"Gültig bis {day:dd.MM.yyyy}" : "Älter als 45 Tage und ohne spätere Frist" : null,
                    PayloadJson = job.GetRawText()
                });
                created++;
            }
            else if (existing.ValidUntil is null && validUntil is not null)
                existing.ValidUntil = validUntil;
        }
        await db.SaveChangesAsync(ct);
        return created;
    }

    private async Task<int> UpsertDirAsync(string kind, DirRow row, DirRow? en, CancellationToken ct)
    {
        var published = ParseDate(row.dt);
        var validUntil = ValidityParser.FromText(row.t) ?? ValidityParser.FromText(row.d);
        if (kind == "events") validUntil ??= ValidityParser.EventEnd(row.end, row.dt, row.d);
        if (kind == "trainings" && ValidityParser.ScheduledTraining(row.fm)) validUntil ??= ValidityParser.TrainingEnd(row.dt);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var expired = validUntil is { } until && until < today
            || kind == "jobs" && validUntil is null && published is { } p && p < today.AddDays(-45);
        var status = expired ? CatalogStatus.Archived : CatalogStatus.ImportedUnverified;
        switch (kind)
        {
            case "jobs":
                return await Upsert(db.Jobs, row, en, status, validUntil, e =>
                {
                    e.WorkMode = row.m;
                    e.Category = row.k ?? row.a;
                    e.EntryLevel = row.e == 1;
                    e.TagsJson = JsonSerializer.Serialize(row.g ?? []);
                }, ct);
            case "trainings":
                return await Upsert(db.Trainings, row, en, status, validUntil, e =>
                {
                    e.Format = row.fm;
                    e.PriceText = row.pr;
                }, ct);
            case "software":
                return await Upsert(db.Software, row, en, status, validUntil, e =>
                {
                    e.License = row.lic;
                    e.OpenSource = row.os == 1;
                }, ct);
            case "ai":
                return await Upsert(db.AiTools, row, en, status, validUntil, e =>
                {
                    e.Subtype = row.st;
                    e.License = row.lic;
                }, ct);
            case "providers":
                return await Upsert(db.ServiceProviders, row, en, status, validUntil, _ => { }, ct);
            case "news":
                return await Upsert(db.News, row, en, status, validUntil, _ => { }, ct);
            case "events":
                return await Upsert(db.Events, row, en, status, validUntil, e => e.EndsOn = ParseDate(row.end), ct);
            default:
                return 0;
        }
    }

    private async Task<int> Upsert<T>(DbSet<T> set, DirRow row, DirRow? en, CatalogStatus status, DateOnly? validUntil, Action<T> extra, CancellationToken ct)
        where T : CatalogEntry, new()
    {
        var existing = await set.FirstOrDefaultAsync(x => x.SourceUrl == row.u, ct);
        if (existing is null)
        {
            var entity = new T
            {
                SourceUrl = row.u!,
                Title = row.t ?? "",
                Publisher = row.p ?? "",
                DescriptionDe = row.d,
                DescriptionEn = en?.d,
                Location = row.l,
                Country = row.c,
                PublishedOn = ParseDate(row.dt),
                Status = status,
                Verified = false,
                SourceName = "dir-snapshot",
                ValidUntil = validUntil,
                ArchiveReason = status == CatalogStatus.Archived ? validUntil is { } day ? $"Gültig bis {day:dd.MM.yyyy}" : "Älter als 45 Tage und ohne spätere Frist" : null,
                PayloadJson = JsonSerializer.Serialize(row)
            };
            extra(entity);
            set.Add(entity);
            return 1;
        }

        existing.DescriptionEn ??= en?.d;
        existing.ValidUntil ??= validUntil;
        existing.LastCheckedAt = DateTimeOffset.UtcNow;
        return 2;
    }

    private static DateOnly? ParseDate(string? value)
        => DateOnly.TryParse(value, out var d) ? d : null;

    private static string ExtractJson(string text)
    {
        var idx = text.IndexOf('{');
        if (idx < 0) throw new InvalidOperationException("jobs.js enthält kein JSON-Objekt.");
        return text[idx..].Trim().TrimEnd(';');
    }

    private sealed class DirRow
    {
        public string? t { get; set; }
        public string? p { get; set; }
        public string? u { get; set; }
        public string? d { get; set; }
        public string? l { get; set; }
        public string? c { get; set; }
        public string? dt { get; set; }
        public string[]? g { get; set; }
        public string? k { get; set; }
        public string? a { get; set; }
        public string? m { get; set; }
        public int e { get; set; }
        public string? fm { get; set; }
        public string? pr { get; set; }
        public string? lic { get; set; }
        public int os { get; set; }
        public string? st { get; set; }
        public string? end { get; set; }
    }
}
