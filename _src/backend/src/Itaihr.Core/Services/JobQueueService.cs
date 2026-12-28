using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itaihr.Core.Services;

public sealed class JobQueueService(AppDbContext db)
{
    public async Task<JobQueueItem> EnqueueAsync(string kind, string payloadJson = "{}", CancellationToken ct = default)
    {
        var item = new JobQueueItem { Kind = kind, PayloadJson = payloadJson };
        db.JobQueue.Add(item);
        await db.SaveChangesAsync(ct);
        return item;
    }

    public async Task EnsureQueuedAsync(string kind, CancellationToken ct = default)
    {
        var open = await db.JobQueue.AnyAsync(x => x.Kind == kind && (x.Status == "queued" || x.Status == "running"), ct);
        if (!open) await EnqueueAsync(kind, ct: ct);
    }

    public async Task<JobQueueItem?> ClaimAsync(string owner, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var item = (await db.JobQueue
            .Where(x => x.Status == "queued" || x.Status == "running")
            .ToListAsync(ct))
            .Where(x => x.AvailableAt <= now && (x.Status == "queued" || x.LockedUntil is null || x.LockedUntil < now))
            .OrderBy(x => x.AvailableAt)
            .FirstOrDefault();
        if (item is null)
        {
            await tx.CommitAsync(ct);
            return null;
        }

        item.Status = "running";
        item.LockOwner = owner;
        item.LockedUntil = now.AddMinutes(10);
        item.Attempts++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return item;
    }

    public async Task CompleteAsync(JobQueueItem item, CancellationToken ct = default)
    {
        item.Status = "done";
        item.FinishedAt = DateTimeOffset.UtcNow;
        item.LockedUntil = null;
        item.Error = null;
        await db.SaveChangesAsync(ct);
    }

    public async Task FailAsync(JobQueueItem item, string error, CancellationToken ct = default)
    {
        item.Error = error.Length > 1000 ? error[..1000] : error;
        item.LockedUntil = null;
        if (item.Attempts >= item.MaxAttempts)
        {
            item.Status = "failed";
            item.FinishedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            item.Status = "queued";
            item.AvailableAt = DateTimeOffset.UtcNow.AddMinutes(Math.Min(30, item.Attempts * 2));
        }
        await db.SaveChangesAsync(ct);
    }
}
