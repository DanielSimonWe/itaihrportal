using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Catalog;

public sealed class ImportReviewService(AppDbContext db, AppOptions options, MailOutbox mail, LlmReviewClient llm, ILogger<ImportReviewService> log)
{
    public async Task<int> ReviewPendingAsync(CancellationToken ct = default)
    {
        var flagged = 0;
        flagged += await ReviewSet(db.Trainings, "training", ct);
        flagged += await ReviewSet(db.Software, "software", ct);
        flagged += await ReviewSet(db.AiTools, "ai_tool", ct);
        flagged += await ReviewSet(db.ServiceProviders, "service_provider", ct);
        flagged += await ReviewSet(db.News, "news", ct);
        flagged += await ReviewSet(db.Events, "community_event", ct);
        await db.SaveChangesAsync(ct);

        if (flagged > 0)
        {
            var to = options.AdminEmail;
            var body = $"{flagged} importierte Einträge sind unsicher und liegen im Prüfbereich. Bitte in der Verwaltung prüfen. Es wurde nichts automatisch als verifiziert gekennzeichnet.";
            if (!string.IsNullOrWhiteSpace(to))
                await mail.SendAsync(to, "ITAIHR: Importprüfung unsicher", body, ct);
            log.LogWarning("Importprüfung: {Count} unsichere Einträge.", flagged);
        }

        return flagged;
    }

    private async Task<int> ReviewSet<T>(DbSet<T> set, string type, CancellationToken ct) where T : CatalogEntry
    {
        var rows = await set.Where(x => x.Status == CatalogStatus.ImportedUnverified).ToListAsync(ct);
        var flagged = 0;
        var llmUsed = 0;
        foreach (var row in rows)
        {
            var reasons = Reasons(row);
            if (llm.Enabled && reasons.Count > 0 && llmUsed < 10)
            {
                llmUsed++;
                var verdict = await llm.ReviewCatalogAsync(row, ct);
                if (!string.IsNullOrWhiteSpace(verdict) && verdict.Contains("unsicher", StringComparison.OrdinalIgnoreCase))
                    reasons.Add("LLM-Prüfung unsicher");
            }
            row.LastCheckedAt = DateTimeOffset.UtcNow;
            if (reasons.Count == 0) continue;
            var exists = await db.Approvals.AnyAsync(x => x.TargetId == row.Id && x.Status == "offen", ct);
            if (exists) continue;
            row.Status = CatalogStatus.InReview;
            row.LastCheckedAt = DateTimeOffset.UtcNow;
            db.Approvals.Add(new Approval
            {
                TargetType = type,
                TargetId = row.Id,
                Status = "offen",
                Reason = string.Join("; ", reasons)
            });
            flagged++;
        }
        return flagged;
    }

    public static List<string> Reasons(CatalogEntry row)
    {
        var reasons = new List<string>();
        if (string.IsNullOrWhiteSpace(row.Title)) reasons.Add("Titel fehlt");
        if (string.IsNullOrWhiteSpace(row.SourceUrl) || !Uri.TryCreate(row.SourceUrl, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
            reasons.Add("Quellen-URL fehlt oder ist ungültig");
        if (string.IsNullOrWhiteSpace(row.DescriptionDe) && string.IsNullOrWhiteSpace(row.DescriptionEn))
            reasons.Add("Beschreibung fehlt");
        if (string.IsNullOrWhiteSpace(row.Publisher)) reasons.Add("Herausgeber fehlt");
        return reasons;
    }
}
