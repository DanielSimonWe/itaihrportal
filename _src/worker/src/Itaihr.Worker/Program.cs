using Itaihr.Core;
using Itaihr.Core.Catalog;
using Itaihr.Core.Data;
using Itaihr.Core.Services;
using Itaihr.Worker;
using Microsoft.EntityFrameworkCore;

LoadDotEnv();
var builder = Host.CreateApplicationBuilder(args);
var options = BuildOptions();
options.ValidateOrThrow();
builder.Services.AddSingleton(options);
builder.Services.AddDbContext<AppDbContext>(opt =>
{
    if (options.DatabaseProvider.Equals("npgsql", StringComparison.OrdinalIgnoreCase))
        opt.UseNpgsql(options.ConnectionString, npgsql => npgsql.MigrationsAssembly("Itaihr.Migrations.PostgreSQL"));
    else
        opt.UseSqlite(options.ConnectionString);
});
builder.Services.AddScoped<MailOutbox>();
builder.Services.AddScoped<OpsNotify>();
builder.Services.AddScoped<AdminActivityDigestService>();
builder.Services.AddScoped<JobQueueService>();
builder.Services.AddHttpClient<LlmReviewClient>();
builder.Services.AddHttpClient<SafeHttpFetcher>();
builder.Services.AddScoped<AtsJobClient>();
builder.Services.AddScoped<JobSearchAgent>();
builder.Services.AddScoped<JobReviewAgent>();
builder.Services.AddScoped<ImportReviewService>();
builder.Services.AddScoped<CatalogExpiryService>();
builder.Services.AddScoped<ILinkChecker>(sp => sp.GetRequiredService<SafeHttpFetcher>());
builder.Services.AddScoped<CatalogCleanupAgent>();
builder.Services.AddHostedService<Worker>();
var host = builder.Build();
if (options.IsDevelopment)
{
    using var scope = host.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (await db.Database.CanConnectAsync())
        await SchemaPatch.ApplyAsync(db);
}
host.Run();

static AppOptions BuildOptions()
{
    var repo = FindRepoRoot(Directory.GetCurrentDirectory());
    var env = Environment.GetEnvironmentVariable("APP_ENV") ?? "development";
    var provider = Environment.GetEnvironmentVariable("DATABASE_PROVIDER")
                   ?? (env.Equals("development", StringComparison.OrdinalIgnoreCase) ? "sqlite" : "npgsql");
    var sqlitePath = Environment.GetEnvironmentVariable("SQLITE_PATH") ?? Path.Combine(repo, "var", "dev", "itaihr.db");
    var key = Environment.GetEnvironmentVariable("ENCRYPTION_KEY_V1") ?? "";
    return new AppOptions
    {
        EnvironmentName = env,
        PublicBaseUrl = Environment.GetEnvironmentVariable("PUBLIC_BASE_URL") ?? "http://localhost:8002",
        DatabaseProvider = provider,
        ConnectionString = provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase)
            ? $"Data Source={sqlitePath}"
            : Environment.GetEnvironmentVariable("DATABASE_URL") ?? "",
        SecretKey = Environment.GetEnvironmentVariable("SECRET_KEY") ?? "",
        EncryptionKeyVersion = int.TryParse(Environment.GetEnvironmentVariable("ENCRYPTION_KEY_CURRENT_VERSION"), out var v) ? v : 1,
        EncryptionKeys = string.IsNullOrWhiteSpace(key) ? [] : new Dictionary<int, string> { [1] = key },
        SmtpHost = Environment.GetEnvironmentVariable("SMTP_HOST"),
        SmtpPort = int.TryParse(Environment.GetEnvironmentVariable("SMTP_PORT"), out var smtpPort) && smtpPort > 0 ? smtpPort : 587,
        SmtpUser = Environment.GetEnvironmentVariable("SMTP_USER"),
        SmtpPassword = Environment.GetEnvironmentVariable("SMTP_PASSWORD"),
        SmtpFrom = Environment.GetEnvironmentVariable("SMTP_FROM"),
        SmtpFromName = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SMTP_FROM_NAME")) ? "ITAIHR" : Environment.GetEnvironmentVariable("SMTP_FROM_NAME")!,
        AdminEmail = Environment.GetEnvironmentVariable("ADMIN_EMAIL"),
        OpsNotifyEmail = Environment.GetEnvironmentVariable("OPS_NOTIFY_EMAIL"),
        LlmProvider = Environment.GetEnvironmentVariable("LLM_PROVIDER") ?? "none",
        LlmBaseUrl = Environment.GetEnvironmentVariable("LLM_BASE_URL"),
        LlmApiKey = Environment.GetEnvironmentVariable("LLM_API_KEY"),
        LlmModel = Environment.GetEnvironmentVariable("LLM_MODEL"),
        LlmMonthlyBudgetEur = decimal.TryParse(Environment.GetEnvironmentVariable("LLM_MONTHLY_BUDGET_EUR"), out var budget) ? budget : 0,
        LlmTimeoutSeconds = int.TryParse(Environment.GetEnvironmentVariable("LLM_TIMEOUT_SECONDS"), out var timeout) ? timeout : 20,
        MailDropPath = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MAIL_DROP_PATH"))
            ? Path.Combine(repo, "var", "dev", "mail")
            : Environment.GetEnvironmentVariable("MAIL_DROP_PATH")!
    };
}

static string FindRepoRoot(string start)
{
    var dir = new DirectoryInfo(start);
    while (dir is not null)
    {
        if (Directory.Exists(Path.Combine(dir.FullName, "_src", "frontend"))) return dir.FullName;
        dir = dir.Parent;
    }
    return start;
}

static void LoadDotEnv()
{
    var file = Path.Combine(FindRepoRoot(Directory.GetCurrentDirectory()), ".env");
    if (!File.Exists(file)) return;
    foreach (var line in File.ReadAllLines(file))
    {
        var trim = line.Trim();
        if (trim.Length == 0 || trim.StartsWith('#') || !trim.Contains('=')) continue;
        var i = trim.IndexOf('=');
        var k = trim[..i].Trim();
        var val = trim[(i + 1)..].Trim();
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(k)))
            Environment.SetEnvironmentVariable(k, val);
    }
}
