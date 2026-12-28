using Microsoft.EntityFrameworkCore;

namespace Itaihr.Core.Data;

public static class SchemaPatch
{
    public static async Task ApplyAsync(AppDbContext db, CancellationToken ct = default)
    {
        await EnsureActivityEventsAsync(db, ct);
        if (!db.Database.IsSqlite()) return;
        if (!await ColumnExistsAsync(db, "Payments", "ExternalCapture", ct))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Payments ADD COLUMN ExternalCapture TEXT;", ct);
        if (!await ColumnExistsAsync(db, "Payments", "CheckoutUrl", ct))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Payments ADD COLUMN CheckoutUrl TEXT;", ct);
        if (!await ColumnExistsAsync(db, "Invoices", "ExternalId", ct))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Invoices ADD COLUMN ExternalId TEXT;", ct);
        await EnsureImportSourceColumnsAsync(db, ct);
        await EnsureJobColumnsAsync(db, ct);
        await EnsureCatalogValidityAsync(db, ct);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS AgentSkills (
                Key TEXT NOT NULL PRIMARY KEY,
                Instructions TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            """, ct);
        await AddAgentSkillColumnsAsync(db, ct);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS AgentQuestions (
                Id TEXT NOT NULL PRIMARY KEY,
                CreatedAt TEXT NOT NULL,
                Agent TEXT NOT NULL,
                Status TEXT NOT NULL,
                Question TEXT NOT NULL,
                ContextJson TEXT NOT NULL,
                Answer TEXT NULL,
                AnsweredAt TEXT NULL
            );
            """, ct);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS LlmUsages (
                Id TEXT NOT NULL PRIMARY KEY,
                CreatedAt TEXT NOT NULL,
                Agent TEXT NOT NULL,
                Model TEXT NOT NULL,
                InputTokens INTEGER NOT NULL,
                OutputTokens INTEGER NOT NULL,
                EstimatedCostEur TEXT NOT NULL,
                Ok INTEGER NOT NULL,
                Error TEXT NULL
            );
            """, ct);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS AgentRuns (
                Id TEXT NOT NULL PRIMARY KEY,
                StartedAt TEXT NOT NULL,
                FinishedAt TEXT NULL,
                Agent TEXT NOT NULL,
                Status TEXT NOT NULL,
                Fetched INTEGER NOT NULL,
                Created INTEGER NOT NULL,
                Reviewed INTEGER NOT NULL,
                Flagged INTEGER NOT NULL,
                EstimatedCostEur TEXT NOT NULL,
                Message TEXT NULL
            );
            """, ct);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS WebhookReceipts (
                Id TEXT NOT NULL PRIMARY KEY,
                CreatedAt TEXT NOT NULL,
                Source TEXT NOT NULL,
                EventId TEXT NOT NULL,
                Type TEXT NOT NULL,
                Ok INTEGER NOT NULL
            );
            """, ct);
        await db.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IF NOT EXISTS IX_WebhookReceipts_EventId ON WebhookReceipts (EventId);", ct);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS JobQueue (
                Id TEXT NOT NULL PRIMARY KEY,
                CreatedAt TEXT NOT NULL,
                Kind TEXT NOT NULL,
                PayloadJson TEXT NOT NULL,
                Status TEXT NOT NULL,
                Attempts INTEGER NOT NULL,
                MaxAttempts INTEGER NOT NULL,
                AvailableAt TEXT NOT NULL,
                LockedUntil TEXT NULL,
                LockOwner TEXT NULL,
                FinishedAt TEXT NULL,
                Error TEXT NULL
            );
            """, ct);
        await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_JobQueue_Status_AvailableAt ON JobQueue (Status, AvailableAt);", ct);
    }

    private static async Task EnsureActivityEventsAsync(AppDbContext db, CancellationToken ct)
    {
        if (db.Database.IsSqlite())
        {
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS ActivityEvents (
                    Id TEXT NOT NULL PRIMARY KEY,
                    UserId TEXT NULL,
                    Kind TEXT NOT NULL,
                    Source TEXT NOT NULL,
                    Route TEXT NULL,
                    SealCiphertext TEXT NOT NULL,
                    CreatedAt TEXT NOT NULL
                );
                """, ct);
            await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_ActivityEvents_CreatedAt ON ActivityEvents (CreatedAt);", ct);
            await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_ActivityEvents_UserId_CreatedAt ON ActivityEvents (UserId, CreatedAt);", ct);
            await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_ActivityEvents_Kind ON ActivityEvents (Kind);", ct);
            await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_ActivityEvents_Source ON ActivityEvents (Source);", ct);
            return;
        }

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "ActivityEvents" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "UserId" uuid NULL,
                "Kind" character varying(40) NOT NULL,
                "Source" character varying(12) NOT NULL,
                "Route" character varying(200) NULL,
                "SealCiphertext" text NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL
            );
            """, ct);
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_ActivityEvents_CreatedAt" ON "ActivityEvents" ("CreatedAt");""", ct);
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_ActivityEvents_UserId_CreatedAt" ON "ActivityEvents" ("UserId", "CreatedAt");""", ct);
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_ActivityEvents_Kind" ON "ActivityEvents" ("Kind");""", ct);
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_ActivityEvents_Source" ON "ActivityEvents" ("Source");""", ct);
    }

    private static async Task<bool> ColumnExistsAsync(AppDbContext db, string table, string column, CancellationToken ct)
    {
        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        if (cmd.Connection!.State != System.Data.ConnectionState.Open)
            await db.Database.OpenConnectionAsync(ct);
        if (table is not ("Payments" or "Invoices" or "ImportSources" or "Jobs" or "AgentSkills"
            or "Trainings" or "Software" or "AiTools" or "ServiceProviders" or "News" or "Events" or "Projects"))
            throw new InvalidOperationException("Unbekannte Tabelle für SchemaPatch.");
        cmd.CommandText = $"SELECT 1 FROM pragma_table_info('{table}') WHERE name=$column LIMIT 1;";
        var columnParam = cmd.CreateParameter();
        columnParam.ParameterName = "$column";
        columnParam.Value = column;
        cmd.Parameters.Add(columnParam);
        var result = await cmd.ExecuteScalarAsync(ct);
        return result is not null && result is not DBNull;
    }

    private static async Task EnsureImportSourceColumnsAsync(AppDbContext db, CancellationToken ct)
    {
        await AddColumnIfMissing(db, "ImportSources", "Region", "TEXT NOT NULL DEFAULT 'both'", ct);
        await AddColumnIfMissing(db, "ImportSources", "EmployerName", "TEXT NULL", ct);
        await AddColumnIfMissing(db, "ImportSources", "BoardToken", "TEXT NULL", ct);
        await AddColumnIfMissing(db, "ImportSources", "ReliabilityScore", "INTEGER NOT NULL DEFAULT 0", ct);
        await AddColumnIfMissing(db, "ImportSources", "ReliabilityJson", "TEXT NOT NULL DEFAULT '{}'", ct);
        await AddColumnIfMissing(db, "ImportSources", "CheckMode", "TEXT NOT NULL DEFAULT 'full'", ct);
        await AddColumnIfMissing(db, "ImportSources", "SamplePercent", "INTEGER NOT NULL DEFAULT 100", ct);
        await AddColumnIfMissing(db, "ImportSources", "JobsSeen", "INTEGER NOT NULL DEFAULT 0", ct);
        await AddColumnIfMissing(db, "ImportSources", "JobsChecked", "INTEGER NOT NULL DEFAULT 0", ct);
        await AddColumnIfMissing(db, "ImportSources", "JobsAccepted", "INTEGER NOT NULL DEFAULT 0", ct);
        await AddColumnIfMissing(db, "ImportSources", "JobsRejected", "INTEGER NOT NULL DEFAULT 0", ct);
        await AddColumnIfMissing(db, "ImportSources", "DiscoveredVia", "TEXT NULL", ct);
    }

    private static async Task EnsureJobColumnsAsync(AppDbContext db, CancellationToken ct)
    {
        await AddColumnIfMissing(db, "Jobs", "ImportSourceId", "TEXT NULL", ct);
        await AddColumnIfMissing(db, "Jobs", "Region", "TEXT NULL", ct);
        await AddColumnIfMissing(db, "Jobs", "ReviewJson", "TEXT NOT NULL DEFAULT '{}'", ct);
    }

    private static async Task EnsureCatalogValidityAsync(AppDbContext db, CancellationToken ct)
    {
        foreach (var table in new[] { "Jobs", "Trainings", "Software", "AiTools", "ServiceProviders", "News", "Events", "Projects" })
        {
            if (!await ColumnExistsAsync(db, table, "ValidUntil", ct))
                await db.Database.ExecuteSqlRawAsync(AddColumnSql(table, "ValidUntil"), ct);
            if (!await ColumnExistsAsync(db, table, "LinkCheckedAt", ct))
                await db.Database.ExecuteSqlRawAsync(AddColumnSql(table, "LinkCheckedAt"), ct);
            if (!await ColumnExistsAsync(db, table, "LinkFailures", ct))
                await db.Database.ExecuteSqlRawAsync(AddColumnSql(table, "LinkFailures"), ct);
            if (!await ColumnExistsAsync(db, table, "ArchiveReason", ct))
                await db.Database.ExecuteSqlRawAsync(AddColumnSql(table, "ArchiveReason"), ct);
        }
    }

    private static string AddColumnSql(string table, string column) => (table, column) switch
    {
        ("Jobs", "ValidUntil") => "ALTER TABLE Jobs ADD COLUMN ValidUntil TEXT NULL;",
        ("Jobs", "LinkCheckedAt") => "ALTER TABLE Jobs ADD COLUMN LinkCheckedAt TEXT NULL;",
        ("Jobs", "LinkFailures") => "ALTER TABLE Jobs ADD COLUMN LinkFailures INTEGER NOT NULL DEFAULT 0;",
        ("Jobs", "ArchiveReason") => "ALTER TABLE Jobs ADD COLUMN ArchiveReason TEXT NULL;",
        ("Trainings", "ValidUntil") => "ALTER TABLE Trainings ADD COLUMN ValidUntil TEXT NULL;",
        ("Trainings", "LinkCheckedAt") => "ALTER TABLE Trainings ADD COLUMN LinkCheckedAt TEXT NULL;",
        ("Trainings", "LinkFailures") => "ALTER TABLE Trainings ADD COLUMN LinkFailures INTEGER NOT NULL DEFAULT 0;",
        ("Trainings", "ArchiveReason") => "ALTER TABLE Trainings ADD COLUMN ArchiveReason TEXT NULL;",
        ("Software", "ValidUntil") => "ALTER TABLE Software ADD COLUMN ValidUntil TEXT NULL;",
        ("Software", "LinkCheckedAt") => "ALTER TABLE Software ADD COLUMN LinkCheckedAt TEXT NULL;",
        ("Software", "LinkFailures") => "ALTER TABLE Software ADD COLUMN LinkFailures INTEGER NOT NULL DEFAULT 0;",
        ("Software", "ArchiveReason") => "ALTER TABLE Software ADD COLUMN ArchiveReason TEXT NULL;",
        ("AiTools", "ValidUntil") => "ALTER TABLE AiTools ADD COLUMN ValidUntil TEXT NULL;",
        ("AiTools", "LinkCheckedAt") => "ALTER TABLE AiTools ADD COLUMN LinkCheckedAt TEXT NULL;",
        ("AiTools", "LinkFailures") => "ALTER TABLE AiTools ADD COLUMN LinkFailures INTEGER NOT NULL DEFAULT 0;",
        ("AiTools", "ArchiveReason") => "ALTER TABLE AiTools ADD COLUMN ArchiveReason TEXT NULL;",
        ("ServiceProviders", "ValidUntil") => "ALTER TABLE ServiceProviders ADD COLUMN ValidUntil TEXT NULL;",
        ("ServiceProviders", "LinkCheckedAt") => "ALTER TABLE ServiceProviders ADD COLUMN LinkCheckedAt TEXT NULL;",
        ("ServiceProviders", "LinkFailures") => "ALTER TABLE ServiceProviders ADD COLUMN LinkFailures INTEGER NOT NULL DEFAULT 0;",
        ("ServiceProviders", "ArchiveReason") => "ALTER TABLE ServiceProviders ADD COLUMN ArchiveReason TEXT NULL;",
        ("News", "ValidUntil") => "ALTER TABLE News ADD COLUMN ValidUntil TEXT NULL;",
        ("News", "LinkCheckedAt") => "ALTER TABLE News ADD COLUMN LinkCheckedAt TEXT NULL;",
        ("News", "LinkFailures") => "ALTER TABLE News ADD COLUMN LinkFailures INTEGER NOT NULL DEFAULT 0;",
        ("News", "ArchiveReason") => "ALTER TABLE News ADD COLUMN ArchiveReason TEXT NULL;",
        ("Events", "ValidUntil") => "ALTER TABLE Events ADD COLUMN ValidUntil TEXT NULL;",
        ("Events", "LinkCheckedAt") => "ALTER TABLE Events ADD COLUMN LinkCheckedAt TEXT NULL;",
        ("Events", "LinkFailures") => "ALTER TABLE Events ADD COLUMN LinkFailures INTEGER NOT NULL DEFAULT 0;",
        ("Events", "ArchiveReason") => "ALTER TABLE Events ADD COLUMN ArchiveReason TEXT NULL;",
        ("Projects", "ValidUntil") => "ALTER TABLE Projects ADD COLUMN ValidUntil TEXT NULL;",
        ("Projects", "LinkCheckedAt") => "ALTER TABLE Projects ADD COLUMN LinkCheckedAt TEXT NULL;",
        ("Projects", "LinkFailures") => "ALTER TABLE Projects ADD COLUMN LinkFailures INTEGER NOT NULL DEFAULT 0;",
        ("Projects", "ArchiveReason") => "ALTER TABLE Projects ADD COLUMN ArchiveReason TEXT NULL;",
        _ => throw new InvalidOperationException("Unbekannte Spalte für SchemaPatch.")
    };

    private static async Task AddAgentSkillColumnsAsync(AppDbContext db, CancellationToken ct)
    {
        if (!await ColumnExistsAsync(db, "AgentSkills", "Enabled", ct))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE AgentSkills ADD COLUMN Enabled INTEGER NOT NULL DEFAULT 1;", ct);
        if (!await ColumnExistsAsync(db, "AgentSkills", "ConfigJson", ct))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE AgentSkills ADD COLUMN ConfigJson TEXT NOT NULL DEFAULT '{}';", ct);
    }

    private static async Task AddColumnIfMissing(AppDbContext db, string table, string column, string definition, CancellationToken ct)
    {
        if (await ColumnExistsAsync(db, table, column, ct)) return;
        var sql = (table, column) switch
        {
            ("ImportSources", "Region") => "ALTER TABLE ImportSources ADD COLUMN Region TEXT NOT NULL DEFAULT 'both';",
            ("ImportSources", "EmployerName") => "ALTER TABLE ImportSources ADD COLUMN EmployerName TEXT NULL;",
            ("ImportSources", "BoardToken") => "ALTER TABLE ImportSources ADD COLUMN BoardToken TEXT NULL;",
            ("ImportSources", "ReliabilityScore") => "ALTER TABLE ImportSources ADD COLUMN ReliabilityScore INTEGER NOT NULL DEFAULT 0;",
            ("ImportSources", "ReliabilityJson") => "ALTER TABLE ImportSources ADD COLUMN ReliabilityJson TEXT NOT NULL DEFAULT '{}';",
            ("ImportSources", "CheckMode") => "ALTER TABLE ImportSources ADD COLUMN CheckMode TEXT NOT NULL DEFAULT 'full';",
            ("ImportSources", "SamplePercent") => "ALTER TABLE ImportSources ADD COLUMN SamplePercent INTEGER NOT NULL DEFAULT 100;",
            ("ImportSources", "JobsSeen") => "ALTER TABLE ImportSources ADD COLUMN JobsSeen INTEGER NOT NULL DEFAULT 0;",
            ("ImportSources", "JobsChecked") => "ALTER TABLE ImportSources ADD COLUMN JobsChecked INTEGER NOT NULL DEFAULT 0;",
            ("ImportSources", "JobsAccepted") => "ALTER TABLE ImportSources ADD COLUMN JobsAccepted INTEGER NOT NULL DEFAULT 0;",
            ("ImportSources", "JobsRejected") => "ALTER TABLE ImportSources ADD COLUMN JobsRejected INTEGER NOT NULL DEFAULT 0;",
            ("ImportSources", "DiscoveredVia") => "ALTER TABLE ImportSources ADD COLUMN DiscoveredVia TEXT NULL;",
            ("Jobs", "ImportSourceId") => "ALTER TABLE Jobs ADD COLUMN ImportSourceId TEXT NULL;",
            ("Jobs", "Region") => "ALTER TABLE Jobs ADD COLUMN Region TEXT NULL;",
            ("Jobs", "ReviewJson") => "ALTER TABLE Jobs ADD COLUMN ReviewJson TEXT NOT NULL DEFAULT '{}';",
            _ => throw new InvalidOperationException("Unbekannte Spalte für SchemaPatch.")
        };
        await db.Database.ExecuteSqlRawAsync(sql, ct);
    }
}
