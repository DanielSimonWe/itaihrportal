using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itaihr.Core.Catalog;

public sealed class CatalogExpiryService(AppDbContext db)
{
    public const int JobMaxAgeDays = 45;

    public async Task<int> ExpireOldJobsAsync(CancellationToken ct = default)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-JobMaxAgeDays));
        var jobs = await db.Jobs
            .Where(x => x.Status != CatalogStatus.Expired && x.Status != CatalogStatus.Rejected && x.Status != CatalogStatus.Archived)
            .ToListAsync(ct);
        var changed = 0;
        foreach (var job in jobs)
        {
            if (job.ValidUntil is { } until && until < DateOnly.FromDateTime(DateTime.UtcNow))
            {
                CatalogCleanupAgent.Archive(job, $"Gültig bis {until:dd.MM.yyyy}");
                changed++;
            }
            else if (job.ValidUntil is null && job.PublishedOn is { } published && published < cutoff)
            {
                CatalogCleanupAgent.Archive(job, $"Älter als {JobMaxAgeDays} Tage und ohne spätere Frist");
                changed++;
            }
        }
        if (changed > 0) await db.SaveChangesAsync(ct);
        return changed;
    }
}
