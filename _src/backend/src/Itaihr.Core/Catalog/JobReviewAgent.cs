using System.Text.Json;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Catalog;

public sealed class JobReviewAgent(AppDbContext db, AppOptions options, MailOutbox mail, LlmReviewClient llm, ILogger<JobReviewAgent> log)
{
    public const string SkillKey = "review-jobs";
    public const string DefaultSkill = """
        Du prüfst öffentliche Stellenanzeigen für ITAIHR.
        Zielgruppe: HR, IT & HR und AI & HR in Europa.
        Eine Stelle ist in Ordnung, wenn Titel, Arbeitgeber, Original-URL und erkennbarer HR-Bezug vorhanden sind.
        Jobportal-URLs sind keine gültige Originalquelle.
        Erfinde nichts. Kennzeichne nichts als verifiziert.
        Wenn die Prüfvorgabe unklar ist, stelle eine kurze Rückfrage an den Administrator.
        Antworte als JSON: {"verdict":"ok"|"unsicher"|"rueckfrage","reason":"...","question":"..."}
        """;

    public async Task<AgentRun> ReviewAsync(CancellationToken ct = default)
    {
        var run = new AgentRun { Agent = SkillKey };
        db.AgentRuns.Add(run);
        await AgentProfiles.EnsureAllAsync(db, ct);
        var skill = await EnsureSkillAsync(ct);
        if (!skill.Enabled)
        {
            run.Status = "skipped";
            run.FinishedAt = DateTimeOffset.UtcNow;
            run.Message = "Agent ist deaktiviert.";
            await db.SaveChangesAsync(ct);
            return run;
        }
        var sampleFloor = Math.Max(SourceReliability.SampleFloor, AgentProfiles.Number(skill.ConfigJson, "sampleFloor", SourceReliability.SampleFloor));
        var sampleThreshold = Math.Clamp(AgentProfiles.Number(skill.ConfigJson, "sampleThreshold", SourceReliability.SampleThreshold), 1, 100);

        var sources = await db.ImportSources.ToListAsync(ct);
        foreach (var source in sources)
        {
            source.AutoPublish = false;
            SourceReliability.Apply(source, SourceReliability.Evaluate(source, sampleThreshold), sampleThreshold);
        }

        var jobs = await db.Jobs.Where(x => x.Status == CatalogStatus.ImportedUnverified).ToListAsync(ct);
        var flagged = 0;
        var reviewed = 0;
        foreach (var job in jobs)
        {
            var source = job.ImportSourceId is { } sid ? sources.FirstOrDefault(x => x.Id == sid) : MatchSource(sources, job);
            if (source is not null)
            {
                job.ImportSourceId = source.Id;
                source.AutoPublish = false;
            }

            var mustCheck = source is null || SourceReliability.MustCheck(source, job.Id, sampleFloor);
            if (!mustCheck)
            {
                job.LastCheckedAt = DateTimeOffset.UtcNow;
                job.ReviewJson = JsonSerializer.Serialize(new { mode = "sample-skip", verified = false });
                continue;
            }

            reviewed++;
            if (source is not null) source.JobsChecked++;
            var reasons = ImportReviewService.Reasons(job);
            if (PortalHosts.IsPortal(job.SourceUrl)) reasons.Add("Quelle ist ein Jobportal, keine Arbeitgeberseite");
            if (!JobRelevance.IsRelevant(job.Title, job.DescriptionDe, job.Category)) reasons.Add("Kein erkennbarer HR-Bezug");
            if (job.Region is null && job.ImportSourceId is not null) reasons.Add("Region nicht erkennbar");

            string? question = null;
            if (llm.Enabled && job.ImportSourceId is not null && reviewed <= 40)
            {
                var llmResult = await llm.CompleteAsync(SkillKey, skill.Instructions ?? DefaultSkill,
                    $"Titel: {job.Title}\nArbeitgeber: {job.Publisher}\nQuelle: {job.SourceUrl}\nOrt: {job.Location}\nLand: {job.Country}\nBeschreibung: {job.DescriptionDe}",
                    ct);
                var parsed = ParseVerdict(llmResult.Text);
                if (parsed.Verdict is "unsicher" or "rueckfrage")
                    reasons.Add(string.IsNullOrWhiteSpace(parsed.Reason) ? "LLM-Prüfung unsicher" : parsed.Reason);
                if (parsed.Verdict == "rueckfrage" || llmResult.Text?.Contains("rückfrage", StringComparison.OrdinalIgnoreCase) == true)
                    question = string.IsNullOrWhiteSpace(parsed.Question) ? parsed.Reason : parsed.Question;
            }

            job.LastCheckedAt = DateTimeOffset.UtcNow;
            job.Verified = false;
            job.ReviewJson = JsonSerializer.Serialize(new { mode = source?.CheckMode ?? "full", reasons, verified = false });
            if (reasons.Count == 0)
            {
                if (source is not null) source.JobsAccepted++;
                continue;
            }

            job.Status = CatalogStatus.InReview;
            flagged++;
            if (!await db.Approvals.AnyAsync(x => x.TargetId == job.Id && x.Status == "offen", ct))
            {
                db.Approvals.Add(new Approval
                {
                    TargetType = "job",
                    TargetId = job.Id,
                    Status = "offen",
                    Reason = string.Join("; ", reasons)
                });
            }
            if (!string.IsNullOrWhiteSpace(question))
                await AskAsync(question, job, ct);
        }

        foreach (var source in sources)
            SourceReliability.Apply(source, SourceReliability.Evaluate(source, sampleThreshold), sampleThreshold);

        await db.SaveChangesAsync(ct);
        if (flagged > 0 && !string.IsNullOrWhiteSpace(options.AdminEmail))
        {
            await mail.SendAsync(options.AdminEmail, "ITAIHR: Stellenprüfung unsicher",
                $"{flagged} Stellen sind unsicher und liegen im Prüfbereich. Es wurde nichts automatisch als verifiziert gekennzeichnet.", ct);
        }

        run.Reviewed = reviewed;
        run.Flagged = flagged;
        run.Status = "ok";
        run.FinishedAt = DateTimeOffset.UtcNow;
        run.EstimatedCostEur = (await db.LlmUsages.Where(x => x.Agent == SkillKey).ToListAsync(ct))
            .Where(x => x.CreatedAt >= run.StartedAt).Sum(x => x.EstimatedCostEur);
        run.Message = $"{reviewed} geprüft, {flagged} im Prüfbereich, nichts automatisch verifiziert";
        await db.SaveChangesAsync(ct);
        log.LogInformation("Stellenprüfung: {Reviewed} geprüft, {Flagged} unsicher.", reviewed, flagged);
        return run;
    }

    public async Task AnswerAsync(Guid id, string answer, bool updateSkill, CancellationToken ct = default)
    {
        var question = await db.AgentQuestions.FindAsync([id], ct) ?? throw new InvalidOperationException("Rückfrage nicht gefunden.");
        question.Answer = answer;
        question.Status = "beantwortet";
        question.AnsweredAt = DateTimeOffset.UtcNow;
        if (updateSkill && !string.IsNullOrWhiteSpace(answer))
        {
            var skill = await EnsureSkillAsync(ct);
            skill.Instructions = skill.Instructions.Trim() + "\n\nZusatz aus Admin-Rückfrage:\n" + answer.Trim();
            skill.UpdatedAt = DateTimeOffset.UtcNow;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task RecordDecisionAsync(JobPosting job, bool accepted, CancellationToken ct = default)
    {
        if (job.ImportSourceId is not { } sid) return;
        var source = await db.ImportSources.FindAsync([sid], ct);
        if (source is null) return;
        source.AutoPublish = false;
        if (accepted) source.JobsAccepted++;
        else source.JobsRejected++;
        var skill = await db.AgentSkills.FindAsync([SkillKey], ct);
        var sampleThreshold = Math.Clamp(AgentProfiles.Number(skill?.ConfigJson, "sampleThreshold", SourceReliability.SampleThreshold), 1, 100);
        SourceReliability.Apply(source, SourceReliability.Evaluate(source, sampleThreshold), sampleThreshold);
        await db.SaveChangesAsync(ct);
    }

    private async Task AskAsync(string question, JobPosting job, CancellationToken ct)
    {
        var exists = await db.AgentQuestions.AnyAsync(x => x.Status == "offen" && x.Question == question, ct);
        if (exists) return;
        db.AgentQuestions.Add(new AgentQuestion
        {
            Agent = SkillKey,
            Question = question,
            ContextJson = JsonSerializer.Serialize(new { job.Id, job.Title, job.Publisher, job.SourceUrl })
        });
    }

    private async Task<AgentSkill> EnsureSkillAsync(CancellationToken ct)
    {
        var skill = await db.AgentSkills.FindAsync([SkillKey], ct);
        if (skill is not null) return skill;
        skill = new AgentSkill { Key = SkillKey, Instructions = DefaultSkill };
        db.AgentSkills.Add(skill);
        await db.SaveChangesAsync(ct);
        return skill;
    }

    private static ImportSource? MatchSource(List<ImportSource> sources, JobPosting job)
        => sources.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.EmployerName) && x.EmployerName == job.Publisher)
           ?? sources.FirstOrDefault(x => job.SourceUrl.Contains(x.BoardToken ?? "___", StringComparison.OrdinalIgnoreCase));

    private static (string Verdict, string? Reason, string? Question) ParseVerdict(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return ("unsicher", "LLM ohne Antwort", null);
        try
        {
            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');
            if (start >= 0 && end > start)
            {
                using var doc = JsonDocument.Parse(text[start..(end + 1)]);
                var verdict = doc.RootElement.TryGetProperty("verdict", out var v) ? v.GetString() ?? "unsicher" : "unsicher";
                var reason = doc.RootElement.TryGetProperty("reason", out var r) ? r.GetString() : null;
                var question = doc.RootElement.TryGetProperty("question", out var q) ? q.GetString() : null;
                return (verdict, reason, question);
            }
        }
        catch (JsonException)
        {
        }
        if (text.Contains("unsicher", StringComparison.OrdinalIgnoreCase)) return ("unsicher", text, null);
        if (text.Contains("rückfrage", StringComparison.OrdinalIgnoreCase) || text.Contains("rueckfrage", StringComparison.OrdinalIgnoreCase))
            return ("rueckfrage", text, text);
        return ("ok", null, null);
    }
}
