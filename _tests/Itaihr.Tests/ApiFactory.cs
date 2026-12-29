using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Security;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Itaihr.Tests;

[CollectionDefinition("api", DisableParallelization = true)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public string EncryptionKey { get; } = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    public string MailDir { get; } = Path.Combine(Path.GetTempPath(), $"itaihr-mail-{Guid.NewGuid():N}");
    public string SqlitePath { get; } = Path.Combine(Path.GetTempPath(), $"itaihr-test-{Guid.NewGuid():N}.db");
    public string AuditDir { get; } = Path.Combine(Path.GetTempPath(), $"itaihr-audit-{Guid.NewGuid():N}");
    private string? _adminToken;

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        Environment.SetEnvironmentVariable("APP_ENV", "development");
        Environment.SetEnvironmentVariable("DATABASE_PROVIDER", "sqlite");
        Environment.SetEnvironmentVariable("SQLITE_PATH", SqlitePath);
        Environment.SetEnvironmentVariable("SECRET_KEY", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
        Environment.SetEnvironmentVariable("ENCRYPTION_KEY_V1", EncryptionKey);
        Environment.SetEnvironmentVariable("ADMIN_EMAIL", "admin@example.com");
        Environment.SetEnvironmentVariable("OPS_NOTIFY_EMAIL", "ops@example.com");
        Environment.SetEnvironmentVariable("ADMIN_PASSWORD", "AdminPassword12");
        Directory.CreateDirectory(MailDir);
        Directory.CreateDirectory(AuditDir);
        Environment.SetEnvironmentVariable("MAIL_DROP_PATH", MailDir);
        Environment.SetEnvironmentVariable("AUDIT_KEY_DIR", AuditDir);
        Environment.SetEnvironmentVariable("SMTP_HOST", "");
        Environment.SetEnvironmentVariable("STRIPE_SECRET_KEY", "");
        Environment.SetEnvironmentVariable("STRIPE_PUBLISHABLE_KEY", "");
        Environment.SetEnvironmentVariable("STRIPE_WEBHOOK_SECRET", "");
        Environment.SetEnvironmentVariable("PAYPAL_CLIENT_ID", "");
        Environment.SetEnvironmentVariable("PAYPAL_SECRET", "");
        Environment.SetEnvironmentVariable("LLM_PROVIDER", "none");
        Environment.SetEnvironmentVariable("LLM_BASE_URL", "");
        Environment.SetEnvironmentVariable("LLM_API_KEY", "");
        Environment.SetEnvironmentVariable("LLM_MODEL", "");
        Environment.SetEnvironmentVariable("LOGIN_RATE_LIMIT", "1000");
        Environment.SetEnvironmentVariable("REQUEST_RATE_LIMIT", "10000");
        Environment.SetEnvironmentVariable("PUBLIC_WRITE_RATE_LIMIT", "10000");
        Environment.SetEnvironmentVariable("PUBLIC_WRITE_BODY_LIMIT", "32768");
    }

    protected override Microsoft.Extensions.Hosting.IHost CreateHost(Microsoft.Extensions.Hosting.IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DatabaseMigrator.ApplyAsync(db).GetAwaiter().GetResult();
        scope.ServiceProvider.GetRequiredService<Itaihr.Core.Catalog.CatalogImportService>().ImportExistingCatalogAsync().GetAwaiter().GetResult();
        return host;
    }

    public async Task<HttpClient> AdminClientAsync()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Admin-Token", await AdminTokenAsync());
        return client;
    }

    public async Task<string> AdminTokenAsync()
    {
        if (_adminToken is not null) return _adminToken;
        const string email = "suite-admin@example.com";
        const string password = "CorrectHorseBattery";
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await db.Users.AnyAsync(x => x.Email == email))
            {
                var user = new AppUser { Email = email, PasswordHash = new PasswordHasher().Hash(password), EmailVerified = true, Status = AccountStatus.Verified };
                user.Roles.Add(new UserRole { Role = RoleNames.Administrator });
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }
        }
        var client = CreateClient();
        var login = await client.PostAsJsonAsync("/api/admin/login", new { email, password, totp = "123456" });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        _adminToken = body.GetProperty("token").GetString();
        return _adminToken!;
    }

    public async Task<(HttpClient Client, string Email, string Token)> UserClientAsync(string name = "Test")
    {
        var client = CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name, role = "User" })).EnsureSuccessStatusCode();
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(x => x.Email == email);
            user.EmailVerified = true;
            user.Status = AccountStatus.Verified;
            await db.SaveChangesAsync();
        }
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        client.DefaultRequestHeaders.Add("X-User-Token", token);
        return (client, email, token);
    }

    public string? ReadMailTo(string email)
    {
        if (!Directory.Exists(MailDir)) return null;
        foreach (var file in Directory.GetFiles(MailDir, "*.txt").OrderByDescending(File.GetLastWriteTimeUtc))
        {
            var text = File.ReadAllText(file);
            if (text.Contains("To: " + email, StringComparison.OrdinalIgnoreCase)) return text;
        }
        return null;
    }

    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "_src", "frontend"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Projektwurzel nicht gefunden.");
    }
}
