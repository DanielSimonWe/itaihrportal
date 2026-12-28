using System.Text.Json;
using System.Text.RegularExpressions;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Catalog;

public sealed class JobSearchAgent(AppDbContext db, AtsJobClient ats, LlmReviewClient llm, ILogger<JobSearchAgent> log)
{
    public Task<AgentRun> RunDachAsync(CancellationToken ct = default) => RunAsync("search-dach", JobRegion.Dach, ct);
    public Task<AgentRun> RunEuropeAsync(CancellationToken ct = default) => RunAsync("search-europe", JobRegion.Europe, ct);

    public async Task<AgentRun> RunAsync(string agent, string region, CancellationToken ct = default)
    {
        await AgentProfiles.EnsureAllAsync(db, ct);
        var skill = await db.AgentSkills.FindAsync([agent], ct);
        var run = new AgentRun { Agent = agent, Message = region == JobRegion.Dach ? "DACH" : "Europa ohne DACH" };
        db.AgentRuns.Add(run);
        if (skill is { Enabled: false })
        {
            run.Status = "skipped";
            run.FinishedAt = DateTimeOffset.UtcNow;
            run.Message = "Agent ist deaktiviert.";
            await db.SaveChangesAsync(ct);
            return run;
        }
        await SeedKnownSourcesAsync(ct);
        if (AgentProfiles.Flag(skill?.ConfigJson, "discover", true))
            await DiscoverAsync(agent, region, skill?.Instructions, ct);

        var sources = await db.ImportSources.Where(x => x.Enabled && x.UsageAllowed && x.Category == "job" && x.SourceType != "catalog" && x.SourceType != "portal").ToListAsync(ct);
        var created = 0;
        var fetched = 0;
        var seen = new HashSet<string>(await db.Jobs.Select(x => x.SourceUrl).ToListAsync(ct), StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources)
        {
            source.AutoPublish = false;
            try
            {
                var jobs = await ats.FetchAsync(source, ct);
                fetched += jobs.Count;
                foreach (var job in jobs)
                {
                    var jobRegion = JobRegion.Classify(job.Country, job.Location);
                    if (!JobRegion.Matches(region, jobRegion)) continue;
                    if (!JobRelevance.IsRelevant(job.Title, job.Description, null)) continue;
                    if (await UpsertJobAsync(source, job, jobRegion!, seen, ct)) created++;
                    source.JobsSeen++;
                }
                source.LastSuccessAt = DateTimeOffset.UtcNow;
                source.LastError = null;
            }
            catch (Exception ex)
            {
                source.LastError = ex.Message.Length > 400 ? ex.Message[..400] : ex.Message;
                log.LogWarning(ex, "Quelle {Name} konnte nicht gelesen werden.", source.Name);
            }
            SourceReliability.Apply(source, SourceReliability.Evaluate(source));
        }

        await db.SaveChangesAsync(ct);
        run.Fetched = fetched;
        run.Created = created;
        run.Status = "ok";
        run.FinishedAt = DateTimeOffset.UtcNow;
        run.EstimatedCostEur = await CostSince(agent, run.StartedAt, ct);
        run.Message = $"{run.Message}: {created} neue Stellen, ungeprüft";
        await db.SaveChangesAsync(ct);
        return run;
    }

    public async Task SeedKnownSourcesAsync(CancellationToken ct = default)
    {
        var jobs = await db.Jobs.ToListAsync(ct);
        foreach (var job in jobs)
        {
            job.Region ??= JobRegion.Classify(job.Country, job.Location);
            var parsed = AtsJobClient.FromJobUrl(job.SourceUrl, job.Publisher, job.SourceName);
            if (parsed is null) continue;
            var existing = await db.ImportSources.FirstOrDefaultAsync(x => x.Url == parsed.Url, ct);
            if (existing is null)
            {
                parsed.DiscoveredVia = "catalog";
                db.ImportSources.Add(parsed);
                existing = parsed;
            }
            job.ImportSourceId ??= existing.Id;
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task DiscoverAsync(string agent, string region, string? instructions, CancellationToken ct)
    {
        if (!llm.Enabled) return;
        var prompt = string.IsNullOrWhiteSpace(instructions) ? AgentProfiles.DefaultInstructions(agent) : instructions;
        var result = await llm.DiscoverAsync(agent, prompt, ct);
        if (string.IsNullOrWhiteSpace(result.Text)) return;
        foreach (var hit in ParseDiscoveries(result.Text))
        {
            if (PortalHosts.IsPortal(hit.CareerUrl)) continue;
            var parsed = AtsJobClient.FromJobUrl(hit.CareerUrl, hit.Employer, $"{hit.Employer} Karriere");
            if (parsed is null)
            {
                if (!Uri.TryCreate(hit.CareerUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https") continue;
                parsed = new ImportSource
                {
                    Name = $"{hit.Employer} Karriere",
                    Url = hit.CareerUrl,
                    SourceType = "career",
                    Category = "job",
                    EmployerName = hit.Employer,
                    Region = "both",
                    UsageAllowed = false,
                    Enabled = false,
                    AutoPublish = false,
                    CheckMode = "full",
                    SamplePercent = 100
                };
            }
            parsed.DiscoveredVia = string.IsNullOrWhiteSpace(hit.FoundVia) ? "discovery" : hit.FoundVia;
            parsed.Enabled = parsed.SourceType != "career" && parsed.UsageAllowed;
            if (await db.ImportSources.AnyAsync(x => x.Url == parsed.Url, ct)) continue;
            db.ImportSources.Add(parsed);
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<bool> UpsertJobAsync(ImportSource source, FoundJob job, string region, HashSet<string> seen, CancellationToken ct)
    {
        if (PortalHosts.IsPortal(job.Url)) return false;
        if (!seen.Add(job.Url))
        {
            var existing = await db.Jobs.FirstOrDefaultAsync(x => x.SourceUrl == job.Url, ct);
            if (existing is not null)
            {
                existing.LastCheckedAt = DateTimeOffset.UtcNow;
                existing.ImportSourceId ??= source.Id;
                existing.Region ??= region;
                existing.ValidUntil ??= job.ValidUntil ?? ValidityParser.FromText(job.Description);
            }
            return false;
        }

        var validUntil = job.ValidUntil ?? ValidityParser.FromText(job.Description) ?? ValidityParser.FromText(job.Title);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var expired = validUntil is { } until ? until < today : job.PublishedOn is { } p && p < today.AddDays(-45);
        var group = JobRelevance.GuessGroup(job.Title, job.Description, null);
        db.Jobs.Add(new JobPosting
        {
            SourceUrl = job.Url,
            Title = job.Title,
            Publisher = job.Employer,
            DescriptionDe = job.Description ?? $"{group}-Stelle bei {job.Employer}. Details und Bewerbung direkt beim Arbeitgeber.",
            Location = job.Location,
            Country = job.Country,
            PublishedOn = job.PublishedOn ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Category = group,
            TagsJson = JsonSerializer.Serialize(group),
            SourceName = job.SourceName,
            Status = expired ? CatalogStatus.Archived : CatalogStatus.ImportedUnverified,
            Verified = false,
            ImportSourceId = source.Id,
            Region = region,
            ValidUntil = validUntil,
            ArchiveReason = expired ? validUntil is { } day ? $"Gültig bis {day:dd.MM.yyyy}" : "Älter als 45 Tage und ohne spätere Frist" : null,
            PayloadJson = JsonSerializer.Serialize(new { g = group, s = job.SourceName })
        });
        return true;
    }

    private async Task<decimal> CostSince(string agent, DateTimeOffset started, CancellationToken ct)
        => (await db.LlmUsages.Where(x => x.Agent == agent).ToListAsync(ct))
            .Where(x => x.CreatedAt >= started)
            .Sum(x => x.EstimatedCostEur);

    private static List<DiscoveryHit> ParseDiscoveries(string text)
    {
        var hits = new List<DiscoveryHit>();
        var json = text;
        var start = text.IndexOf('[');
        var end = text.LastIndexOf(']');
        if (start >= 0 && end > start) json = text[start..(end + 1)];
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return hits;
            foreach (var row in doc.RootElement.EnumerateArray())
            {
                var employer = row.TryGetProperty("employer", out var e) ? e.GetString() : null;
                var url = row.TryGetProperty("career_url", out var u) ? u.GetString() : null;
                var via = row.TryGetProperty("found_via", out var v) ? v.GetString() : null;
                if (string.IsNullOrWhiteSpace(employer) || string.IsNullOrWhiteSpace(url)) continue;
                hits.Add(new DiscoveryHit(employer, url, via));
            }
        }
        catch (JsonException)
        {
            foreach (Match match in Regex.Matches(text, @"https://[^\s""']+"))
            {
                var url = match.Value.TrimEnd('.', ',', ')');
                if (!PortalHosts.IsPortal(url)) hits.Add(new DiscoveryHit("Unbekannter Arbeitgeber", url, "discovery"));
            }
        }
        return hits;
    }

    private sealed record DiscoveryHit(string Employer, string CareerUrl, string? FoundVia);
}
