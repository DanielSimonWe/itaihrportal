using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Catalog;

public sealed class CatalogCleanupAgent(AppDbContext db, ILinkChecker links, ILogger<CatalogCleanupAgent> log)
{
    public const string Key = "cleanup";

    public async Task<AgentRun> RunAsync(bool manual, CancellationToken ct = default)
    {
        await AgentProfiles.EnsureAllAsync(db, ct);
        var skill = await db.AgentSkills.FindAsync([Key], ct);
        var run = new AgentRun { Agent = Key };
        db.AgentRuns.Add(run);
        if (skill is { Enabled: false })
        {
            run.Status = "skipped";
            run.FinishedAt = DateTimeOffset.UtcNow;
            run.Message = "Agent ist deaktiviert.";
            await db.SaveChangesAsync(ct);
            return run;
        }
        if (!manual)
        {
            var recent = (await db.AgentRuns.Where(x => x.Agent == Key && x.Status == "ok").ToListAsync(ct))
                .Any(x => x.FinishedAt > DateTimeOffset.UtcNow.AddHours(-20));
            if (recent)
            {
                run.Status = "skipped";
                run.FinishedAt = DateTimeOffset.UtcNow;
                run.Message = "Heute schon gelaufen.";
                await db.SaveChangesAsync(ct);
                return run;
            }
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var jobMaxAge = Math.Clamp(AgentProfiles.Number(skill?.ConfigJson, "jobMaxAgeDays", CatalogExpiryService.JobMaxAgeDays), 7, 365);
        var failuresNeeded = Math.Clamp(AgentProfiles.Number(skill?.ConfigJson, "failuresBeforeArchive", 2), 2, 5);
        var batch = Math.Clamp(AgentProfiles.Number(skill?.ConfigJson, "linkBatch", 80), 1, 200);
        var checkLinks = AgentProfiles.Flag(skill?.ConfigJson, "checkLinks", true);

        var archived = 0;
        archived += await SweepAsync(db.Jobs, today, jobMaxAge, ct);
        archived += await SweepAsync(db.Trainings, today, null, ct);
        archived += await SweepAsync(db.Software, today, null, ct);
        archived += await SweepAsync(db.AiTools, today, null, ct);
        archived += await SweepAsync(db.ServiceProviders, today, null, ct);
        archived += await SweepAsync(db.News, today, null, ct);
        archived += await SweepAsync(db.Events, today, null, ct);
        archived += await SweepAsync(db.Projects, today, null, ct);
        await db.SaveChangesAsync(ct);

        var checkedLinks = 0;
        var dead = 0;
        if (checkLinks)
        {
            var due = await DueAsync(ct);
            foreach (var entry in due.Take(batch))
            {
                ct.ThrowIfCancellationRequested();
                if (entry is JobPosting testJob && TestJobsCatalog.IsTestJob(testJob))
                {
                    entry.LinkCheckedAt = DateTimeOffset.UtcNow;
                    entry.LinkFailures = 0;
                    checkedLinks++;
                    continue;
                }
                var probe = await links.CheckAsync(entry.SourceUrl, ct);
                entry.LinkCheckedAt = DateTimeOffset.UtcNow;
                checkedLinks++;
                if (probe.State == LinkState.Alive)
                {
                    entry.LinkFailures = 0;
                    continue;
                }
                if (probe.State != LinkState.Dead) continue;
                entry.LinkFailures++;
                if (entry.LinkFailures < failuresNeeded) continue;
                Archive(entry, $"Link nicht mehr erreichbar ({probe.Detail})");
                dead++;
                archived++;
            }
            await db.SaveChangesAsync(ct);
        }

        run.Reviewed = checkedLinks;
        run.Flagged = dead;
        run.Created = archived;
        run.Status = "ok";
        run.FinishedAt = DateTimeOffset.UtcNow;
        run.Message = $"{archived} archiviert, davon {dead} wegen totem Link. {checkedLinks} Links geprüft. Nichts gelöscht.";
        await db.SaveChangesAsync(ct);
        log.LogInformation("Aufräumen: {Message}", run.Message);
        return run;
    }

    private async Task<int> SweepAsync<T>(DbSet<T> set, DateOnly today, int? jobMaxAge, CancellationToken ct) where T : CatalogEntry
    {
        var rows = await set.Where(x => x.Status != CatalogStatus.Archived && x.Status != CatalogStatus.Rejected && x.Status != CatalogStatus.Expired).ToListAsync(ct);
        var changed = 0;
        foreach (var row in rows)
        {
            RememberValidity(row);
            if (row.ValidUntil is { } until && until < today)
            {
                Archive(row, $"Gültig bis {until:dd.MM.yyyy}");
                changed++;
                continue;
            }
            if (jobMaxAge is { } days && row.ValidUntil is null && row.PublishedOn is { } published && published < today.AddDays(-days))
            {
                Archive(row, $"Älter als {days} Tage und ohne spätere Frist");
                changed++;
            }
        }
        return changed;
    }

    private static void RememberValidity(CatalogEntry row)
    {
        if (row.ValidUntil is not null) return;
        row.ValidUntil = ValidityParser.FromText(row.Title) ?? ValidityParser.FromText(row.DescriptionDe) ?? ValidityParser.FromText(row.DescriptionEn);
        if (row.ValidUntil is not null) return;
        if (row is EventListing ev)
            row.ValidUntil = ev.EndsOn ?? ev.PublishedOn ?? ValidityParser.EventEnd(null, null, ev.DescriptionDe);
        else if (row is TrainingOffer training && ValidityParser.ScheduledTraining(training.Format))
            row.ValidUntil = ValidityParser.TrainingEnd(training.PublishedOn?.ToString("yyyy-MM-dd"));
    }

    private async Task<List<CatalogEntry>> DueAsync(CancellationToken ct)
    {
        var stale = DateTimeOffset.UtcNow.AddDays(-7);
        var rows = new List<CatalogEntry>();
        rows.AddRange(await Open(db.Jobs, ct));
        rows.AddRange(await Open(db.Trainings, ct));
        rows.AddRange(await Open(db.Software, ct));
        rows.AddRange(await Open(db.AiTools, ct));
        rows.AddRange(await Open(db.ServiceProviders, ct));
        rows.AddRange(await Open(db.News, ct));
        rows.AddRange(await Open(db.Events, ct));
        rows.AddRange(await Open(db.Projects, ct));
        return rows
            .Where(x => x.LinkCheckedAt is null || x.LinkCheckedAt < stale || x.LinkFailures > 0)
            .OrderBy(x => x.LinkFailures > 0 ? 0 : 1)
            .ThenBy(x => x.LinkCheckedAt ?? DateTimeOffset.MinValue)
            .ToList();
    }

    private static async Task<List<T>> Open<T>(DbSet<T> set, CancellationToken ct) where T : CatalogEntry
        => await set.Where(x => x.Status != CatalogStatus.Archived && x.Status != CatalogStatus.Rejected && x.Status != CatalogStatus.Expired).ToListAsync(ct);

    public static void Archive(CatalogEntry entry, string reason)
    {
        entry.Status = CatalogStatus.Archived;
        entry.Verified = false;
        entry.ArchiveReason = reason;
        entry.LastCheckedAt = DateTimeOffset.UtcNow;
    }
}
