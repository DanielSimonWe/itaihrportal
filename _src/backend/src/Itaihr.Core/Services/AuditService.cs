using Itaihr.Core.Data;
using Itaihr.Core.Domain;

namespace Itaihr.Core.Services;

public sealed class AuditService(AppDbContext db)
{
    public async Task WriteAsync(Guid? actorId, string action, string target, string detail, CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorId,
            Action = action,
            Target = target,
            Detail = detail.Length > 2000 ? detail[..2000] : detail
        });
        await db.SaveChangesAsync(ct);
    }
}
