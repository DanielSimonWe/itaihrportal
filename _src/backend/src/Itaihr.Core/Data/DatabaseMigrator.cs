using Microsoft.EntityFrameworkCore;

namespace Itaihr.Core.Data;

public static class DatabaseMigrator
{
    public const string InitialMigration = "20261221145552_InitialCreate";

    public static async Task ApplyAsync(AppDbContext db, CancellationToken ct = default)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
        var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToList();
        if (applied.Count == 0 && pending.Count > 0 && await TableExistsAsync(db, "Users", ct))
        {
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                    "ProductVersion" TEXT NOT NULL
                );
                """, ct);
            await db.Database.ExecuteSqlRawAsync(
                """INSERT OR IGNORE INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES ({0}, {1});""",
                InitialMigration, "10.0.11");
        }

        await db.Database.MigrateAsync(ct);
        await SchemaPatch.ApplyAsync(db, ct);
    }

    private static async Task<bool> TableExistsAsync(AppDbContext db, string name, CancellationToken ct)
    {
        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        if (cmd.Connection!.State != System.Data.ConnectionState.Open)
            await db.Database.OpenConnectionAsync(ct);
        cmd.CommandText = db.Database.IsSqlite()
            ? "SELECT 1 FROM sqlite_master WHERE type='table' AND name=$name LIMIT 1;"
            : "SELECT 1 FROM information_schema.tables WHERE table_schema='public' AND table_name=@name LIMIT 1;";
        var p = cmd.CreateParameter();
        p.ParameterName = db.Database.IsSqlite() ? "$name" : "name";
        p.Value = name;
        cmd.Parameters.Add(p);
        var result = await cmd.ExecuteScalarAsync(ct);
        return result is not null && result is not DBNull;
    }
}
