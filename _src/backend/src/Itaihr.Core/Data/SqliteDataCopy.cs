using Itaihr.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itaihr.Core.Data;

public static class SqliteDataCopy
{
    public static async Task<IReadOnlyDictionary<string, int>> CopyAsync(string sqlitePath, AppDbContext target, CancellationToken ct = default)
    {
        if (!target.Database.IsNpgsql())
            throw new InvalidOperationException("Die Datenübernahme braucht PostgreSQL als Ziel.");
        sqlitePath = Path.GetFullPath(sqlitePath);
        if (!File.Exists(sqlitePath))
            throw new FileNotFoundException("SQLite-Datei nicht gefunden.", sqlitePath);

        var sqliteOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={sqlitePath}")
            .Options;
        await using var source = new AppDbContext(sqliteOptions);

        await target.Database.ExecuteSqlRawAsync("""
            TRUNCATE TABLE
                "AgentQuestions", "AgentRuns", "AgentSkills", "AiTools", "Approvals", "AssistantLogs",
                "ActivityEvents", "AuditLogs", "ClickStats", "Companies", "ConversationParticipants", "Conversations",
                "EmailTokens", "Events", "ImportRuns", "ImportSources", "Invoices", "JobQueue", "Jobs",
                "Leads", "LlmUsages", "Messages", "News", "Orders", "Packages", "PageStats", "Payments",
                "Projects", "ProviderProfiles", "Reports", "ServiceProviders", "Sessions", "Settings",
                "Software", "Subscribers", "Trainings", "UserRoles", "Users", "WebhookReceipts",
                "WorkflowExecutions", "Workflows"
            CASCADE;
            """, ct);

        var counts = new Dictionary<string, int>();
        counts["Packages"] = await Copy(source.Packages, target.Packages, target, ct);
        counts["Users"] = await Copy(source.Users, target.Users, target, ct);
        counts["UserRoles"] = await Copy(source.UserRoles, target.UserRoles, target, ct);
        counts["Sessions"] = await Copy(source.Sessions, target.Sessions, target, ct);
        counts["EmailTokens"] = await Copy(source.EmailTokens, target.EmailTokens, target, ct);
        counts["Companies"] = await Copy(source.Companies, target.Companies, target, ct);
        counts["ProviderProfiles"] = await Copy(source.ProviderProfiles, target.ProviderProfiles, target, ct);
        counts["Jobs"] = await Copy(source.Jobs, target.Jobs, target, ct);
        counts["Trainings"] = await Copy(source.Trainings, target.Trainings, target, ct);
        counts["Software"] = await Copy(source.Software, target.Software, target, ct);
        counts["AiTools"] = await Copy(source.AiTools, target.AiTools, target, ct);
        counts["ServiceProviders"] = await Copy(source.ServiceProviders, target.ServiceProviders, target, ct);
        counts["News"] = await Copy(source.News, target.News, target, ct);
        counts["Events"] = await Copy(source.Events, target.Events, target, ct);
        counts["Projects"] = await Copy(source.Projects, target.Projects, target, ct);
        counts["Leads"] = await Copy(source.Leads, target.Leads, target, ct);
        counts["Reports"] = await Copy(source.Reports, target.Reports, target, ct);
        counts["Subscribers"] = await Copy(source.Subscribers, target.Subscribers, target, ct);
        counts["Orders"] = await Copy(source.Orders, target.Orders, target, ct);
        counts["Payments"] = await Copy(source.Payments, target.Payments, target, ct);
        counts["Invoices"] = await Copy(source.Invoices, target.Invoices, target, ct);
        counts["Conversations"] = await Copy(source.Conversations, target.Conversations, target, ct);
        counts["ConversationParticipants"] = await Copy(source.ConversationParticipants, target.ConversationParticipants, target, ct);
        counts["Messages"] = await Copy(source.Messages, target.Messages, target, ct);
        counts["ImportSources"] = await Copy(source.ImportSources, target.ImportSources, target, ct);
        counts["ImportRuns"] = await Copy(source.ImportRuns, target.ImportRuns, target, ct);
        counts["Workflows"] = await Copy(source.Workflows, target.Workflows, target, ct);
        counts["WorkflowExecutions"] = await Copy(source.WorkflowExecutions, target.WorkflowExecutions, target, ct);
        counts["Approvals"] = await Copy(source.Approvals, target.Approvals, target, ct);
        counts["AuditLogs"] = await Copy(source.AuditLogs, target.AuditLogs, target, ct);
        counts["ActivityEvents"] = await Copy(source.ActivityEvents, target.ActivityEvents, target, ct);
        counts["Settings"] = await Copy(source.Settings, target.Settings, target, ct);
        counts["WebhookReceipts"] = await Copy(source.WebhookReceipts, target.WebhookReceipts, target, ct);
        counts["PageStats"] = await Copy(source.PageStats, target.PageStats, target, ct);
        counts["ClickStats"] = await Copy(source.ClickStats, target.ClickStats, target, ct);
        counts["AssistantLogs"] = await Copy(source.AssistantLogs, target.AssistantLogs, target, ct);
        counts["JobQueue"] = await Copy(source.JobQueue, target.JobQueue, target, ct);
        counts["AgentSkills"] = await Copy(source.AgentSkills, target.AgentSkills, target, ct);
        counts["AgentQuestions"] = await Copy(source.AgentQuestions, target.AgentQuestions, target, ct);
        counts["LlmUsages"] = await Copy(source.LlmUsages, target.LlmUsages, target, ct);
        counts["AgentRuns"] = await Copy(source.AgentRuns, target.AgentRuns, target, ct);
        return counts;
    }

    private static async Task<int> Copy<T>(DbSet<T> source, DbSet<T> targetSet, AppDbContext target, CancellationToken ct) where T : class
    {
        var rows = await source.AsNoTracking().ToListAsync(ct);
        if (rows.Count == 0) return 0;
        foreach (var row in rows)
        {
            if (row is UserRole role)
                role.User = null!;
        }
        targetSet.AddRange(rows);
        await target.SaveChangesAsync(ct);
        target.ChangeTracker.Clear();
        return rows.Count;
    }
}
