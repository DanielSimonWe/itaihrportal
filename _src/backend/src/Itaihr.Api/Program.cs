using System.Net;
using System.Text.Json;
using Itaihr.Core;
using Itaihr.Core.Catalog;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Security;
using Itaihr.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

LoadDotEnv();
if (string.Equals(Environment.GetEnvironmentVariable("APP_ENV"), "development", StringComparison.OrdinalIgnoreCase)
    && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")))
    Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
var cli = args.FirstOrDefault();
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "http://127.0.0.1:8002");

var options = BuildOptions(builder.Environment.ContentRootPath);
options.ValidateOrThrow();
builder.Services.AddSingleton(options);
builder.Services.AddSingleton<PasswordHasher>();
builder.Services.AddSingleton<TokenHasher>();
builder.Services.AddSingleton(sp =>
{
    var keys = options.EncryptionKeys.ToDictionary(x => x.Key, x => Convert.FromBase64String(NormalizeKey(x.Value)));
    return new FieldEncryptor(keys, options.EncryptionKeyVersion);
});
builder.Services.AddSingleton<RateLimiter>();
builder.Services.AddSingleton<IAdminDataSeal, AdminDataSeal>();
builder.Services.AddSingleton<AuditUnlockStore>();
builder.Services.AddScoped<MailOutbox>();
builder.Services.AddScoped<OpsNotify>();
builder.Services.AddScoped<ActivityLogService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<JobQueueService>();
builder.Services.AddScoped<CatalogImportService>();
builder.Services.AddScoped<ImportReviewService>();
builder.Services.AddScoped<CatalogExpiryService>();
builder.Services.AddScoped<ILinkChecker>(sp => sp.GetRequiredService<SafeHttpFetcher>());
builder.Services.AddScoped<CatalogCleanupAgent>();
builder.Services.AddHttpClient<PayPalCheckoutService>();
builder.Services.AddSingleton<StripeCheckoutService>();
builder.Services.AddHttpClient<LlmReviewClient>();
builder.Services.AddHttpClient<SafeHttpFetcher>();
builder.Services.AddScoped<AtsJobClient>();
builder.Services.AddScoped<JobSearchAgent>();
builder.Services.AddScoped<JobReviewAgent>();
builder.Services.AddDbContext<AppDbContext>(opt =>
{
    if (options.DatabaseProvider.Equals("npgsql", StringComparison.OrdinalIgnoreCase))
        opt.UseNpgsql(options.ConnectionString, npgsql => npgsql.MigrationsAssembly("Itaihr.Migrations.PostgreSQL"));
    else
        opt.UseSqlite(options.ConnectionString);
});
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);

builder.Services.Configure<ForwardedHeadersOptions>(forwarded =>
{
    forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    forwarded.KnownProxies.Add(IPAddress.Loopback);
    forwarded.KnownProxies.Add(IPAddress.IPv6Loopback);
    forwarded.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.10.0"), 24));
});

var app = builder.Build();
app.UseForwardedHeaders();
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (Exception)
    {
        if (ctx.Response.HasStarted) throw;
        ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        await ctx.Response.WriteAsJsonAsync(new { error = "Interner Fehler." });
    }
});
{
    var seal = app.Services.GetRequiredService<IAdminDataSeal>();
    var testEnv = options.EnvironmentName.Equals("test", StringComparison.OrdinalIgnoreCase);
    if (!options.IsDevelopment && !testEnv && (!seal.CanSeal || !seal.CanOpen))
        throw new InvalidOperationException("Audit-Schlüssel fehlen. AUDIT_KEY_DIR mit audit_pub.pem und audit_priv.pem setzen.");
}

if (cli is "migrate" or "import-catalog" or "seed" or "copy-sqlite" or "seed-testjobs")
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (cli == "migrate")
    {
        await DatabaseMigrator.ApplyAsync(db);
        await SeedPackagesAsync(db);
        Console.WriteLine("Migration abgeschlossen.");
        return;
    }
    if (!await db.Database.CanConnectAsync())
        throw new InvalidOperationException("Datenbank nicht erreichbar. Zuerst migrate ausführen.");
    if (cli == "copy-sqlite")
    {
        var sqlitePath = args.Skip(1).FirstOrDefault()
            ?? Environment.GetEnvironmentVariable("SQLITE_PATH")
            ?? Path.Combine(FindRepoRoot(Directory.GetCurrentDirectory()), "var", "dev", "itaihr.db");
        if (!Path.IsPathRooted(sqlitePath))
        {
            var fromCwd = Path.GetFullPath(sqlitePath);
            var fromRepo = Path.GetFullPath(Path.Combine(FindRepoRoot(Directory.GetCurrentDirectory()), sqlitePath));
            sqlitePath = File.Exists(fromCwd) ? fromCwd : fromRepo;
        }
        var copied = await SqliteDataCopy.CopyAsync(sqlitePath, db);
        foreach (var (table, count) in copied)
            Console.WriteLine($"{table}: {count}");
        Console.WriteLine("Datenübernahme abgeschlossen.");
        return;
    }
    if (cli == "import-catalog")
    {
        var importer = scope.ServiceProvider.GetRequiredService<CatalogImportService>();
        var run = await importer.ImportExistingCatalogAsync();
        Console.WriteLine($"Import {run.Status}: neu {run.Created}, aktualisiert {run.Updated}, Dubletten {run.Duplicates}");
        await scope.ServiceProvider.GetRequiredService<JobSearchAgent>().SeedKnownSourcesAsync();
        var flagged = await scope.ServiceProvider.GetRequiredService<ImportReviewService>().ReviewPendingAsync();
        var jobReview = await scope.ServiceProvider.GetRequiredService<JobReviewAgent>().ReviewAsync();
        Console.WriteLine($"Prüfung: {flagged + jobReview.Flagged} unsichere Einträge.");
        var cleaned = await scope.ServiceProvider.GetRequiredService<CatalogCleanupAgent>().RunAsync(manual: true);
        Console.WriteLine($"Aufräumen: {cleaned.Message}");
        return;
    }
    if (cli == "seed-testjobs")
    {
        var created = await TestJobsCatalog.SeedAsync(
            db,
            options,
            scope.ServiceProvider.GetRequiredService<PasswordHasher>(),
            Path.Combine(FindRepoRoot(Directory.GetCurrentDirectory()), "var", "testjobs-login.txt"));
        Console.WriteLine($"TESTJOBS bereit. Neue Stellen: {created}.");
        return;
    }
    await SeedAdminAsync(scope.ServiceProvider);
    return;
}

if (!options.IsDevelopment)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!await db.Database.CanConnectAsync())
        throw new InvalidOperationException("Datenbank nicht erreichbar.");
}
else
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (await db.Database.CanConnectAsync())
        await SchemaPatch.ApplyAsync(db);
}

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    ctx.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    if (!options.IsProduction)
        ctx.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    if (!options.IsDevelopment && ctx.Request.IsHttps)
        ctx.Response.Headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
    SessionAuth.EnsureCsrf(ctx.Response, ctx.Request);
    await next();
});

app.Use(async (ctx, next) =>
{
    var limiter = ctx.RequestServices.GetRequiredService<RateLimiter>();
    var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    var path = ctx.Request.Path.Value ?? "";
    var login = path.Contains("/login", StringComparison.OrdinalIgnoreCase)
                || path.Contains("/password", StringComparison.OrdinalIgnoreCase)
                || path.Contains("/forgot", StringComparison.OrdinalIgnoreCase);
    var publicWrite = HttpMethods.IsPost(ctx.Request.Method) && IsPublicWrite(path);
    var limit = login ? options.LoginRateLimit : publicWrite ? options.PublicWriteRateLimit : options.RequestRateLimit;
    var bucket = login ? "login" : publicWrite ? "write" : "req";
    if (!limiter.Allow($"{ip}:{bucket}:{path}", limit, TimeSpan.FromMinutes(1)))
    {
        ctx.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        ctx.Response.Headers.RetryAfter = "60";
        await ctx.Response.WriteAsJsonAsync(new { error = "Zu viele Anfragen. Bitte kurz warten." });
        return;
    }

    if (publicWrite)
    {
        if (ctx.Request.ContentLength is > 0 and var length && length > options.PublicWriteBodyLimit)
        {
            ctx.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            await ctx.Response.WriteAsJsonAsync(new { error = "Die Anfrage ist zu groß." });
            return;
        }
        ctx.Request.EnableBuffering();
        var total = 0;
        var buffer = new byte[4096];
        int read;
        while ((read = await ctx.Request.Body.ReadAsync(buffer)) > 0)
        {
            total += read;
            if (total > options.PublicWriteBodyLimit)
            {
                ctx.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                await ctx.Response.WriteAsJsonAsync(new { error = "Die Anfrage ist zu groß." });
                return;
            }
        }
        ctx.Request.Body.Position = 0;
    }

    if (HttpMethods.IsPost(ctx.Request.Method) || HttpMethods.IsPatch(ctx.Request.Method)
        || HttpMethods.IsPut(ctx.Request.Method) || HttpMethods.IsDelete(ctx.Request.Method))
    {
        var origin = ctx.Request.Headers.Origin.ToString();
        if (!string.IsNullOrWhiteSpace(origin))
        {
            var allowed = OriginAllowed(origin, ctx.Request, options.PublicBaseUrl);
            if (!allowed)
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new { error = "Ungültige Herkunft." });
                return;
            }
        }

        if (!path.StartsWith("/api/webhooks", StringComparison.OrdinalIgnoreCase)
            && SessionAuth.HasSessionCookie(ctx.Request)
            && !SessionAuth.HasHeaderAuth(ctx.Request)
            && !SessionAuth.CsrfValid(ctx.Request))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { error = "Ungültige Sitzung." });
            return;
        }
    }

    await next();
});

app.Use(async (ctx, next) =>
{
    await next();
    try
    {
        var path = ctx.Request.Path.Value ?? "";
        if (!path.StartsWith("/api/admin", StringComparison.OrdinalIgnoreCase)) return;
        if (ctx.Request.Method is not ("POST" or "PUT" or "PATCH" or "DELETE")) return;
        if (ctx.Response.StatusCode >= 400) return;
        if (path.Contains("/login", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/audit/unlock", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/audit/lock", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/logout", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/mfa/", StringComparison.OrdinalIgnoreCase))
            return;
        var auth = ctx.RequestServices.GetRequiredService<AuthService>();
        var admin = await auth.ResolveAsync(SessionAuth.AdminToken(ctx.Request), "admin");
        if (admin is null) return;
        var activity = ctx.RequestServices.GetRequiredService<ActivityLogService>();
        await activity.RecordAsync(admin.Id, "admin_action", "admin", path, new { method = ctx.Request.Method, status = ctx.Response.StatusCode, at = DateTimeOffset.UtcNow });
    }
    catch
    {
        // Die Admin-Aktion darf nicht an der Protokollierung scheitern.
    }
});

app.Use(async (ctx, next) =>
{
    if (!options.IsProduction && ctx.Request.Path.Equals("/robots.txt", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.ContentType = "text/plain; charset=utf-8";
        await ctx.Response.WriteAsync("User-agent: *\nDisallow: /\n");
        return;
    }
    if (!options.IsProduction && ctx.Request.Path.Equals("/sitemap.xml", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.ContentType = "application/xml; charset=utf-8";
        await ctx.Response.WriteAsync("<?xml version=\"1.0\" encoding=\"UTF-8\"?><urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"></urlset>");
        return;
    }
    await next();
});

if (Directory.Exists(options.FrontendRoot))
{
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(options.FrontendRoot) });
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(options.FrontendRoot),
        OnPrepareResponse = ctx =>
        {
            if (options.IsDevelopment)
                ctx.Context.Response.Headers.CacheControl = "no-store";
        }
    });
}

MapApi(app);
app.MapGet("/", (HttpContext ctx) =>
{
    if (options.IsDevelopment) ctx.Response.Headers.CacheControl = "no-store";
    return Results.File(Path.Combine(options.FrontendRoot, "index.html"), "text/html; charset=utf-8");
});
app.MapGet("/en", (HttpContext ctx) =>
{
    if (options.IsDevelopment) ctx.Response.Headers.CacheControl = "no-store";
    return Results.File(Path.Combine(options.FrontendRoot, "en", "index.html"), "text/html; charset=utf-8");
});
app.MapFallback(async context =>
{
    if (options.IsDevelopment) context.Response.Headers.CacheControl = "no-store";
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(new { error = "Nicht gefunden" });
        return;
    }
    var en = context.Request.Path.StartsWithSegments("/en");
    var file = Path.Combine(options.FrontendRoot, en ? "en/404.html" : "404.html");
    context.Response.StatusCode = StatusCodes.Status404NotFound;
    context.Response.ContentType = "text/html; charset=utf-8";
    if (File.Exists(file)) await context.Response.SendFileAsync(file);
    else await context.Response.WriteAsync("Nicht gefunden");
});
app.Run();

static void MapApi(WebApplication app)
{
    app.MapGet("/api/health", () => Results.Json(new { ok = true, time = DateTimeOffset.UtcNow }));
    app.MapGet("/api/ready", async (AppDbContext db) =>
    {
        var ok = await db.Database.CanConnectAsync();
        return Results.Json(new { ok, time = DateTimeOffset.UtcNow }, statusCode: ok ? 200 : 503);
    });

    app.MapGet("/api/jobs", async (AppDbContext db, HttpRequest req, string? lang) =>
    {
        var en = IsEnglish(req, lang);
        var rows = await db.Jobs.Where(x => x.Status != CatalogStatus.Expired && x.Status != CatalogStatus.Rejected && x.Status != CatalogStatus.Archived && x.Status != CatalogStatus.InReview)
            .OrderByDescending(x => x.PublishedOn).ToListAsync();
        var jobs = rows.Select(j => CatalogJson.JobRow(j, en));
        var stand = rows.Max(x => x.PublishedOn)?.ToString("yyyy-MM-dd");
        return Results.Json(new { stand, jobs, ads = Array.Empty<object>() });
    });

    app.MapGet("/api/testjobs", async (AppDbContext db, HttpRequest req, string? lang) =>
    {
        var en = IsEnglish(req, lang);
        var rows = await db.Jobs.Where(x => x.Publisher == TestJobsCatalog.CompanyName && x.SourceName == TestJobsCatalog.SourceName && x.Status == CatalogStatus.Published).ToListAsync();
        var jobs = rows.Where(TestJobsCatalog.IsTestJob).Select(j => CatalogJson.JobRow(j, en));
        return Results.Json(new { company = TestJobsCatalog.CompanyName, jobs });
    });

    app.MapPost("/api/jobs/{id}/apply", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db, FieldEncryptor enc, OpsNotify ops) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.UserToken(req), "user");
        if (user is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        if (!user.EmailVerified) return Results.Json(new { error = "Bitte zuerst die E-Mail-Adresse bestätigen." }, statusCode: 403);
        var job = await db.Jobs.FirstOrDefaultAsync(x => x.Id == id);
        if (job is null || !TestJobsCatalog.IsTestJob(job) || job.Status != CatalogStatus.Published)
            return Results.Json(new { error = "Bewerbungen sind nur intern für TESTJOBS möglich." }, statusCode: 403);
        var recruiter = await db.Users.FirstOrDefaultAsync(x => x.Email == TestJobsCatalog.RecruiterEmail && x.Status != AccountStatus.Deleted && x.Status != AccountStatus.Locked);
        if (recruiter is null) return Results.Json(new { error = "TESTJOBS ist nicht bereit." }, statusCode: 503);
        if (recruiter.Id == user.Id) return Results.Json(new { error = "Auf die eigene Stelle kann nicht beworben werden." }, statusCode: 400);
        var body = await Read(req);
        var text = (Get(body, "body") ?? "").Trim();
        if (text.Length < 20) return Results.Json(new { error = "Bitte eine interne Bewerbung mit mindestens 20 Zeichen schreiben." }, statusCode: 400);
        var subject = "Bewerbung TESTJOBS: " + job.Title;
        var conv = new Conversation { Subject = subject };
        db.Conversations.Add(conv);
        db.ConversationParticipants.Add(new ConversationParticipant { ConversationId = conv.Id, UserId = user.Id });
        db.ConversationParticipants.Add(new ConversationParticipant { ConversationId = conv.Id, UserId = recruiter.Id });
        var message = $"TESTBEWERBUNG\nStelle: {job.Title}\nFirma: TESTJOBS\n\n{text}";
        db.Messages.Add(new PrivateMessage { ConversationId = conv.Id, SenderId = user.Id, BodyEncrypted = enc.Encrypt(message) });
        await db.SaveChangesAsync();
        await req.HttpContext.RequestServices.GetRequiredService<ActivityLogService>()
            .RecordAsync(user.Id, "test_application", new { jobId = job.Id, conversationId = conv.Id, length = text.Length });
        await ops.EventAsync("TESTJOBS-Bewerbung", $"Von: {user.Email}\nStelle: {job.Title}\nFirma: TESTJOBS\nGespräch: {conv.Id}\nLänge: {text.Length}");
        return Results.Json(new { ok = true, conversationId = conv.Id, company = TestJobsCatalog.CompanyName });
    });

    app.MapGet("/api/sponsored", () => Results.Json(new { listing = Array.Empty<object>(), event_ = Array.Empty<object>(), whitepaper = Array.Empty<object>() }));

    app.MapGet("/api/dir", async (AppDbContext db) =>
    {
        var counts = new Dictionary<string, int>
        {
            ["jobs"] = await VisibleCount(db.Jobs),
            ["trainings"] = await VisibleCount(db.Trainings),
            ["software"] = await VisibleCount(db.Software),
            ["ai"] = await VisibleCount(db.AiTools),
            ["providers"] = await VisibleCount(db.ServiceProviders),
            ["news"] = await VisibleCount(db.News),
            ["events"] = await VisibleCount(db.Events)
        };
        var stand = await db.Jobs.MaxAsync(x => x.PublishedOn);
        return Results.Json(new { stand = stand?.ToString("yyyy-MM-dd"), counts });
    });

    app.MapGet("/api/dir/{kind}", async (string kind, AppDbContext db, HttpRequest req, string? lang) =>
    {
        var en = IsEnglish(req, lang);
        object rows = kind switch
        {
            "jobs" => await Dir(db.Jobs, en),
            "trainings" => await Dir(db.Trainings, en),
            "software" => await Dir(db.Software, en),
            "ai" => await Dir(db.AiTools, en),
            "providers" => await Dir(db.ServiceProviders, en),
            "news" => await Dir(db.News, en),
            "events" => await Dir(db.Events, en),
            _ => Array.Empty<object>()
        };
        return Results.Json(rows);
    });

    app.MapPost("/api/lead", async (HttpRequest req, AppDbContext db) =>
    {
        var body = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(req.Body) ?? [];
        var email = Clip(Get(body, "email"), 200);
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return Results.Json(new { error = "Bitte eine gültige E-Mail-Adresse angeben." }, statusCode: 400);
        var clipped = new Dictionary<string, object?>();
        foreach (var pair in body)
        {
            var key = Clip(pair.Key, 40) ?? "";
            clipped[key] = pair.Value.ValueKind == JsonValueKind.String
                ? Clip(pair.Value.GetString(), 2000)
                : JsonSerializer.Deserialize<object>(pair.Value.GetRawText());
        }
        var payload = JsonSerializer.Serialize(clipped);
        db.Leads.Add(new Lead
        {
            Kind = Clip(Get(body, "kind"), 40) ?? "kontakt",
            Name = Clip(Get(body, "name"), 160) ?? "",
            Company = Clip(Get(body, "company"), 160) ?? "",
            Email = email,
            PayloadJson = payload.Length > 16_000 ? payload[..16_000] : payload
        });
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/report", async (HttpRequest req, AppDbContext db) =>
    {
        var body = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(req.Body) ?? [];
        db.Reports.Add(new ContentReport { Target = Clip(Get(body, "target"), 300) ?? "", Reason = Clip(Get(body, "reason") ?? Get(body, "text"), 2000) ?? "" });
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/newsletter", async (HttpRequest req, AppDbContext db, TokenHasher tokens, MailOutbox mail, AppOptions opt, OpsNotify ops) =>
    {
        var body = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(req.Body) ?? [];
        var email = (Get(body, "email") ?? "").Trim().ToLowerInvariant();
        if (!email.Contains('@')) return Results.Json(new { error = "Bitte eine gültige E-Mail-Adresse angeben." }, statusCode: 400);
        var raw = tokens.NewToken(16);
        var confirmUrl = $"{opt.PublicBaseUrl.TrimEnd('/')}/newsletter.html?bestaetigen={raw}";
        var confirmHtml = MailTemplate.Html(opt, "Newsletter bestätigen",
            "Bitte bestätigen Sie Ihre Newsletter-Anmeldung. Erst danach sind Sie angemeldet.",
            new MailAction("Newsletter bestätigen", confirmUrl));
        var sent = await mail.SendAsync(email, "ITAIHR Newsletter bestätigen", confirmUrl, confirmHtml);
        if (opt.MailEnabled && !sent)
            return Results.Json(new { error = "Die Bestätigungsmail konnte nicht gesendet werden. Bitte später erneut versuchen." }, statusCode: 503);
        var existing = await db.Subscribers.FirstOrDefaultAsync(x => x.Email == email);
        if (existing is null)
            db.Subscribers.Add(new NewsletterSubscriber { Email = email, TokenHash = tokens.Hash(raw) });
        else
            existing.TokenHash = tokens.Hash(raw);
        await db.SaveChangesAsync();
        await ops.EventAsync("Newsletter-Anmeldung", $"E-Mail: {email}\nBestätigungsmail gesendet: {sent}");
        return Results.Json(new { ok = true, mail = sent });
    });

    app.MapGet("/api/newsletter/confirm", async (string token, AppDbContext db, TokenHasher tokens) =>
    {
        var hash = tokens.Hash(token);
        var row = await db.Subscribers.FirstOrDefaultAsync(x => x.TokenHash == hash);
        if (row is null) return Results.Json(new { error = "Link ungültig" }, statusCode: 404);
        row.Status = "bestätigt";
        row.ConfirmedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapGet("/api/newsletter/unsubscribe", async (string token, AppDbContext db, TokenHasher tokens) =>
    {
        var hash = tokens.Hash(token);
        var row = await db.Subscribers.FirstOrDefaultAsync(x => x.TokenHash == hash);
        if (row is null) return Results.Json(new { error = "Link ungültig" }, statusCode: 404);
        db.Subscribers.Remove(row);
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/track", async (HttpRequest req, AppDbContext db) =>
    {
        var body = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(req.Body) ?? [];
        var section = Clip(Get(body, "section") ?? Get(body, "s") ?? Get(body, "page") ?? Get(body, "p") ?? "seite", 80) ?? "seite";
        var day = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var row = await db.PageStats.FindAsync(day, section);
        if (row is null) db.PageStats.Add(new PageStat { Day = day, Section = section, Count = 1 });
        else row.Count++;
        await db.SaveChangesAsync();
        return Results.NoContent();
    });

    app.MapPost("/api/click", async (HttpRequest req, AppDbContext db) =>
    {
        var body = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(req.Body) ?? [];
        var target = (Get(body, "target") ?? Get(body, "t") ?? "") ;
        if (target.Length > 200) target = target[..200];
        var day = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var row = await db.ClickStats.FindAsync(day, target);
        if (row is null) db.ClickStats.Add(new ClickStat { Day = day, Target = target, Count = 1 });
        else row.Count++;
        await db.SaveChangesAsync();
        return Results.NoContent();
    });

    app.MapPost("/api/assistant/log", async (HttpRequest req, AppDbContext db) =>
    {
        var body = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(req.Body) ?? [];
        var q = Get(body, "q") ?? "";
        var hits = 0;
        if (body.TryGetValue("hits", out var h) && h.TryGetInt32(out var hv)) hits = hv;
        else if (body.TryGetValue("n", out var n) && n.TryGetInt32(out var nv)) hits = nv;
        db.AssistantLogs.Add(new AssistantLog { Day = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"), Query = q.Length > 300 ? q[..300] : q, Hits = hits });
        await db.SaveChangesAsync();
        return Results.NoContent();
    });

    app.MapGet("/api/stats/public", async (AppDbContext db) =>
    {
        var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)).ToString("yyyy-MM-dd");
        var pv = await db.PageStats.Where(x => string.Compare(x.Day, since) >= 0).SumAsync(x => x.Count);
        var subs = await db.Subscribers.CountAsync(x => x.Status == "bestätigt");
        return Results.Json(new { pageviews_30d = pv, subscribers = subs });
    });

    app.MapPost("/api/auth/register", async (HttpRequest req, AuthService auth) =>
    {
        var body = await Read(req);
        var role = Get(body, "role") ?? RoleNames.User;
        var (ok, error, user) = await auth.RegisterAsync(Get(body, "email") ?? "", Get(body, "password") ?? "", Get(body, "name") ?? Get(body, "displayName") ?? "", role);
        if (ok) return Results.Json(new { ok = true, status = user!.Status.ToString() });
        var mailFail = error?.Contains("Bestätigungsmail", StringComparison.Ordinal) == true;
        return Results.Json(new { error }, statusCode: mailFail ? 503 : 400);
    });

    app.MapPost("/api/auth/login", async (HttpRequest req, AuthService auth, AppOptions opt) =>
    {
        var body = await Read(req);
        var (ok, error, token, user, mfa) = await auth.LoginAsync(Get(body, "email") ?? "", Get(body, "password") ?? "", Get(body, "totp"), admin: false, req.HttpContext.Connection.RemoteIpAddress?.ToString());
        if (!ok) return Results.Json(new { error, mfaRequired = mfa }, statusCode: 401);
        SessionAuth.SetSession(req.HttpContext.Response, req, SessionAuth.UserCookie, token!, opt.SessionTtlHours);
        return Results.Json(new { token, user = PublicUser(user!) });
    });

    app.MapGet("/api/auth/me", async (HttpRequest req, AuthService auth) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.UserToken(req), "user");
        return user is null ? Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401) : Results.Json(PublicUser(user));
    });

    app.MapPost("/api/auth/logout", async (HttpRequest req, AuthService auth) =>
    {
        await auth.LogoutAsync(SessionAuth.UserToken(req));
        SessionAuth.ClearSessions(req.HttpContext.Response, req);
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/activity", async (HttpRequest req, AuthService auth, ActivityLogService activity) =>
    {
        JsonDocument doc;
        try { doc = await JsonDocument.ParseAsync(req.Body); }
        catch (JsonException) { return Results.Json(new { accepted = 0 }); }
        using (doc)
        {
            var user = await auth.ResolveAsync(SessionAuth.UserToken(req), "user")
                       ?? await auth.ResolveAsync(SessionAuth.AdminToken(req), "admin");
            var n = await activity.IngestFeAsync(user?.Id, doc.RootElement);
            return Results.Json(new { accepted = n });
        }
    });

    app.MapPost("/api/admin/logout", async (HttpRequest req, AuthService auth) =>
    {
        await auth.LogoutAsync(SessionAuth.AdminToken(req));
        SessionAuth.ClearSessions(req.HttpContext.Response, req);
        return Results.Json(new { ok = true });
    });

    app.MapGet("/api/auth/verify-email", async (string token, AuthService auth, HttpRequest req) =>
    {
        var ok = await auth.VerifyEmailByTokenAsync(token);
        var page = IsEnglish(req, req.Query["lang"]) ? "/en/account.html" : "/konto.html";
        if (req.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase)
            && !req.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase))
            return ok ? Results.Json(new { ok = true }) : Results.Json(new { error = "Link ungültig" }, statusCode: 400);
        return Results.Redirect(ok ? $"{page}?verified=1" : $"{page}?verified=0");
    });

    app.MapPost("/api/auth/password", async (HttpRequest req, AuthService auth, AuditService audit) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.UserToken(req), "user");
        if (user is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var body = await Read(req);
        var (ok, error) = await auth.ChangePasswordAsync(user, Get(body, "old") ?? Get(body, "current"), Get(body, "new") ?? Get(body, "password") ?? "", requireCurrent: true);
        if (ok) await audit.WriteAsync(user.Id, "user.password", user.Email, "Passwort geändert");
        return ok ? Results.Json(new { ok = true }) : Results.Json(new { error }, statusCode: 400);
    });

    app.MapPost("/api/auth/forgot", async (HttpRequest req, AuthService auth) =>
    {
        var body = await Read(req);
        await auth.RequestPasswordResetAsync(Get(body, "email") ?? "");
        return Results.Json(new { ok = true });
    });

    app.MapGet("/api/auth/export", async (HttpRequest req, AuthService auth, AppDbContext db, FieldEncryptor enc) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.UserToken(req), "user");
        if (user is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id);
        var convIds = await db.ConversationParticipants.Where(x => x.UserId == user.Id).Select(x => x.ConversationId).ToListAsync();
        var conversations = await db.Conversations.Where(x => convIds.Contains(x.Id)).ToListAsync();
        var messages = await db.Messages.Where(x => convIds.Contains(x.ConversationId)).ToListAsync();
        var payload = new
        {
            exportedAt = DateTimeOffset.UtcNow,
            user = PublicUser(user),
            provider = profile is null ? null : new { profile.CompanyName, profile.ContactName, profile.Website, profile.ImprintUrl, profile.Country, profile.VatId, profile.Category, status = profile.Status.ToString() },
            conversations = conversations.Select(c => new
            {
                c.Id,
                c.Subject,
                c.CreatedAt,
                messages = messages.Where(m => m.ConversationId == c.Id).OrderBy(m => m.CreatedAt).Select(m => new { m.Id, m.SenderId, body = enc.Decrypt(m.BodyEncrypted), m.CreatedAt })
            })
        };
        return Results.Json(payload);
    });

    app.MapPost("/api/auth/delete", async (HttpRequest req, AuthService auth, AppDbContext db, PasswordHasher passwords, AuditService audit) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.UserToken(req), "user");
        if (user is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var body = await Read(req);
        var password = Get(body, "password") ?? "";
        if (!passwords.Verify(password, user.PasswordHash))
            return Results.Json(new { error = "Das aktuelle Passwort ist falsch." }, statusCode: 400);
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id);
        if (profile is not null)
        {
            var orderIds = await db.Orders.Where(x => x.ProviderProfileId == profile.Id).Select(x => x.Id).ToListAsync();
            if (await db.Invoices.AnyAsync(x => orderIds.Contains(x.OrderId)))
                return Results.Json(new { error = "Dieses Konto hat Rechnungen. Die Löschung bleibt gesperrt, bis die Aufbewahrung festgelegt ist." }, statusCode: 409);
        }
        var convIds = await db.ConversationParticipants.Where(x => x.UserId == user.Id).Select(x => x.ConversationId).ToListAsync();
        var ownMessages = await db.Messages.Where(x => x.SenderId == user.Id).ToListAsync();
        db.Messages.RemoveRange(ownMessages);
        var parts = await db.ConversationParticipants.Where(x => x.UserId == user.Id).ToListAsync();
        db.ConversationParticipants.RemoveRange(parts);
        await db.SaveChangesAsync();
        foreach (var convId in convIds)
        {
            if (!await db.ConversationParticipants.AnyAsync(x => x.ConversationId == convId)
                && !await db.Messages.AnyAsync(x => x.ConversationId == convId))
            {
                var conv = await db.Conversations.FindAsync(convId);
                if (conv is not null) db.Conversations.Remove(conv);
            }
        }
        var tokensRows = await db.EmailTokens.Where(x => x.UserId == user.Id).ToListAsync();
        db.EmailTokens.RemoveRange(tokensRows);
        var sessions = await db.Sessions.Where(x => x.UserId == user.Id && x.RevokedAt == null).ToListAsync();
        foreach (var session in sessions) session.RevokedAt = DateTimeOffset.UtcNow;
        user.Status = AccountStatus.Deleted;
        user.Email = $"deleted-{user.Id:N}@invalid.local";
        user.DisplayName = "";
        user.PasswordHash = passwords.Hash(Guid.NewGuid().ToString("N") + "DeletedAccount");
        user.EmailVerified = false;
        user.MfaEnabled = false;
        user.MfaSecretEncrypted = null;
        user.PhoneEncrypted = null;
        await db.SaveChangesAsync();
        await audit.WriteAsync(user.Id, "account.delete", user.Id.ToString(), "Konto gelöscht");
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/auth/reset", async (HttpRequest req, AuthService auth) =>
    {
        var body = await Read(req);
        var (ok, error) = await auth.ResetPasswordAsync(Get(body, "token") ?? "", Get(body, "password") ?? "");
        return ok ? Results.Json(new { ok = true }) : Results.Json(new { error }, statusCode: 400);
    });

    app.MapPost("/api/provider/register", async (HttpRequest req, AuthService auth, AppDbContext db, OpsNotify ops) =>
    {
        var body = await Read(req);
        if (!string.IsNullOrWhiteSpace(Get(body, "website_hp"))) return Results.Json(new { ok = true });
        var email = Get(body, "email") ?? "";
        var password = Get(body, "password") ?? "";
        if (password.Length < 12) return Results.Json(new { error = "Das Passwort muss mindestens 12 Zeichen haben." }, statusCode: 400);
        var (ok, error, user) = await auth.RegisterAsync(email, password, Get(body, "contact") ?? "", RoleNames.Provider);
        if (!ok || user is null)
        {
            var mailFail = error?.Contains("Bestätigungsmail", StringComparison.Ordinal) == true;
            return Results.Json(new { error }, statusCode: mailFail ? 503 : 400);
        }
        var flags = new List<string>();
        var domain = email.Split('@').Last();
        if (new[] { "gmail.com", "web.de", "gmx.de", "gmx.net", "yahoo.com", "outlook.com", "hotmail.com", "t-online.de" }.Contains(domain))
            flags.Add("Freemail-Adresse statt Firmendomain");
        db.ProviderProfiles.Add(new ProviderProfile
        {
            UserId = user.Id,
            CompanyName = Get(body, "company") ?? "",
            ContactName = Get(body, "contact") ?? "",
            Website = Get(body, "website"),
            ImprintUrl = Get(body, "imprint"),
            Country = Get(body, "country") ?? "DE",
            VatId = Get(body, "vat"),
            Category = Get(body, "category"),
            Status = AccountStatus.EmailOpen,
            RiskScore = flags.Count * 2,
            FlagsJson = JsonSerializer.Serialize(flags)
        });
        await db.SaveChangesAsync();
        await ops.EventAsync("Neue Anbieter-Registrierung", $"E-Mail: {user.Email}\nFirma: {Get(body, "company")}\nKontakt: {Get(body, "contact")}\nLand: {Get(body, "country") ?? "DE"}");
        return Results.Json(new { ok = true, mail = true, status = "email_offen" });
    });

    app.MapPost("/api/provider/login", async (HttpRequest req, AuthService auth, AppOptions opt) =>
    {
        var body = await Read(req);
        var (ok, error, token, _, _) = await auth.LoginAsync(Get(body, "email") ?? "", Get(body, "password") ?? "", Get(body, "totp"), false, req.HttpContext.Connection.RemoteIpAddress?.ToString());
        if (!ok) return Results.Json(new { error }, statusCode: 401);
        SessionAuth.SetSession(req.HttpContext.Response, req, SessionAuth.ProviderCookie, token!, opt.SessionTtlHours);
        return Results.Json(new { token });
    });

    app.MapPost("/api/provider/logout", async (HttpRequest req, AuthService auth) =>
    {
        await auth.LogoutAsync(SessionAuth.ProviderToken(req));
        SessionAuth.ClearSessions(req.HttpContext.Response, req);
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/provider/verify-email", async (HttpRequest req, AuthService auth) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.ProviderToken(req), "user");
        if (user is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var body = await Read(req);
        var ok = await auth.VerifyEmailAsync(user, Get(body, "code") ?? "");
        return ok ? Results.Json(new { ok = true }) : Results.Json(new { error = "Der Code ist nicht korrekt." }, statusCode: 400);
    });

    app.MapGet("/api/provider/me", async (HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.ProviderToken(req), "user");
        if (user is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id);
        if (profile is null) return Results.Json(new { error = "Kein Anbieterkonto" }, statusCode: 404);
        var orders = (await db.Orders.Where(x => x.ProviderProfileId == profile.Id).ToListAsync()).OrderByDescending(x => x.CreatedAt).ToList();
        return Results.Json(new
        {
            provider = new
            {
                id = profile.Id,
                email = user.Email,
                company = profile.CompanyName,
                contact = profile.ContactName,
                status = ToLegacyStatus(profile.Status, user.EmailVerified),
                note = profile.Note,
                country = profile.Country,
                vat = profile.VatId
            },
            orders = orders.Select(o => new { id = o.Id, created = o.CreatedAt, package = o.PackageId, status = o.Status.ToString(), gross = o.Gross, listing = JsonSerializer.Deserialize<object>(o.ListingJson) })
        });
    });

    app.MapPost("/api/order", async (HttpRequest req, AuthService auth, AppDbContext db, OpsNotify ops) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.ProviderToken(req), "user");
        if (user is null) return Results.Json(new { error = "Bitte melden Sie sich mit Ihrem Anbieter-Konto an." }, statusCode: 401);
        if (!user.EmailVerified || user.Status is AccountStatus.Locked or AccountStatus.Rejected)
            return Results.Json(new { error = "Ihr Konto ist noch nicht freigeschaltet." }, statusCode: 403);
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id);
        if (profile is null || profile.Status != AccountStatus.Verified)
            return Results.Json(new { error = "Ihr Konto ist noch nicht verifiziert." }, statusCode: 403);
        var body = await Read(req);
        var packageId = Get(body, "package") ?? "";
        if (!Pricing.Packages.TryGetValue(packageId, out var pkg))
            return Results.Json(new { error = "Unbekanntes Paket" }, statusCode: 400);
        var months = 1;
        if (body.TryGetValue("months", out var monthsEl))
        {
            if (monthsEl.ValueKind == JsonValueKind.Number && monthsEl.TryGetInt32(out var parsedMonths)) months = parsedMonths;
            else if (monthsEl.ValueKind == JsonValueKind.String && int.TryParse(monthsEl.GetString(), out parsedMonths)) months = parsedMonths;
        }
        if (pkg.Kind == "premium") months = Math.Max(Pricing.MinMonths, months);
        var method = Get(body, "payment_method") ?? "invoice";
        decimal net = 0, vat = 0, gross = 0;
        if (pkg.Kind == "premium")
        {
            if (pkg.Price is null) return Results.Json(new { error = "Paketpreis fehlt" }, statusCode: 400);
            net = Pricing.Money(pkg.Price.Value * months);
            var vatInfo = Pricing.VatFor(profile.Country, profile.VatId);
            vat = Pricing.Money(net * vatInfo.Rate);
            gross = net + vat;
            var paypalReady = app.Services.GetRequiredService<PayPalCheckoutService>().Enabled;
            var stripeReady = app.Services.GetRequiredService<StripeCheckoutService>().Enabled;
            var allowed = (method == "paypal" && paypalReady) || (method == "stripe" && stripeReady);
            if (!allowed)
                return Results.Json(new { error = "Diese Zahlungsart ist derzeit nicht freigeschaltet. Live-Zahlungen bleiben gesperrt." }, statusCode: 503);
        }
        var order = new Order
        {
            ProviderProfileId = profile.Id,
            PackageId = packageId,
            Months = months,
            UnitPrice = pkg.Price ?? 0,
            Net = net,
            Vat = vat,
            Gross = gross,
            ListingJson = body.TryGetValue("listing", out var listing) ? listing.GetRawText() : "{}",
            Status = pkg.Kind == "request" ? OrderStatus.Request : OrderStatus.New,
            Lang = req.Headers["X-Lang"].ToString().StartsWith("en") ? "en" : "de"
        };
        db.Orders.Add(order);
        object? paymentDto = null;
        if (pkg.Kind == "premium")
        {
            var tokens = req.HttpContext.RequestServices.GetRequiredService<TokenHasher>();
            var paypal = req.HttpContext.RequestServices.GetRequiredService<PayPalCheckoutService>();
            var stripe = req.HttpContext.RequestServices.GetRequiredService<StripeCheckoutService>();
            var raw = tokens.NewToken(16);
            var payment = new Payment
            {
                OrderId = order.Id,
                Method = method,
                Provider = method,
                Mode = method == "stripe" ? stripe.Mode : "sandbox",
                Amount = gross,
                Status = PaymentStatus.Pending,
                Reference = $"ITAIHR-{DateTime.UtcNow:yyyyMMdd}-{order.Id.ToString("N")[..8]}",
                TokenHash = tokens.Hash(raw)
            };
            db.Payments.Add(payment);
            await db.SaveChangesAsync();
            var returnUrl = Get(body, "return_url") ?? $"{req.Scheme}://{req.Host}/anbieter.html";
            if (!returnUrl.Contains('?')) returnUrl += $"?zahlung={payment.Id}&t={Uri.EscapeDataString(raw)}";
            var cancelUrl = returnUrl + (returnUrl.Contains('?') ? "&" : "?") + "abbruch=1";
            try
            {
                if (method == "stripe")
                {
                    var created = await stripe.CreateCheckoutAsync(payment.Id, payment.Reference, $"ITAIHR {pkg.De}", gross, net, order.Lang, user.Email, returnUrl, cancelUrl);
                    payment.ExternalId = created.SessionId;
                    payment.CheckoutUrl = created.CheckoutUrl;
                }
                else
                {
                    var created = await paypal.CreateOrderAsync(payment.Id, payment.Reference, $"ITAIHR {pkg.De}", gross, order.Lang, returnUrl);
                    payment.ExternalId = created.OrderId;
                    payment.CheckoutUrl = created.ApproveUrl;
                }
                await db.SaveChangesAsync();
            }
            catch (Exception)
            {
                payment.Status = PaymentStatus.Failed;
                await db.SaveChangesAsync();
                return Results.Json(new { error = method == "stripe" ? "Stripe-Checkout konnte nicht angelegt werden." : "PayPal-Bestellung konnte nicht angelegt werden." }, statusCode: 502);
            }
            paymentDto = await PaymentDtoAsync(db, payment, raw);
        }
        else await db.SaveChangesAsync();
        var orderText = $"Bestellung: {order.Id}\nAnbieter: {user.Email}\nFirma: {profile.CompanyName}\nPaket: {pkg.De}\nMonate: {months}\nNetto: {net:0.00} EUR\nBrutto: {gross:0.00} EUR\nZahlungsart: {method}\nStatus: {order.Status}";
        await ops.CustomerAsync(user.Email, "ITAIHR: Bestellung eingegangen", "Ihre Bestellung ist eingegangen.\n\n" + orderText);
        await ops.EventAsync(pkg.Kind == "premium" ? "Kauf gestartet" : "Bestellung", orderText);
        return Results.Json(new { id = order.Id, status = order.Status.ToString(), net, vat, gross, payment = paymentDto });
    });

    app.MapGet("/api/payments/methods", (PayPalCheckoutService paypal, StripeCheckoutService stripe, HttpRequest req) =>
    {
        var en = req.Headers["X-Lang"].ToString().StartsWith("en");
        var methods = new List<object>();
        if (stripe.Enabled)
            methods.Add(new { id = "stripe", name = en ? "Card and other online methods" : "Karte und weitere Online-Zahlarten", desc = en ? "Pay on the Stripe checkout page" : "Zahlung auf der Stripe-Checkout-Seite", provider = "stripe", mode = stripe.Mode == "live" ? "live" : "test" });
        if (paypal.Enabled)
            methods.Add(new { id = "paypal", name = "PayPal", desc = en ? "Pay with your PayPal account" : "Bezahlen mit Ihrem PayPal-Konto", provider = "paypal", mode = "test" });
        return Results.Json(new
        {
            methods,
            bank_sample = false,
            vat_rate = Pricing.VatRate,
            due_days = 14,
            payments_enabled = paypal.Enabled || stripe.Enabled,
            paypal_mode = paypal.Enabled ? "sandbox" : "disabled",
            stripe_mode = stripe.Mode
        });
    });

    app.MapGet("/api/payments/{id}", async (Guid id, string t, AppDbContext db, TokenHasher tokens, PayPalCheckoutService paypal, StripeCheckoutService stripe, OpsNotify ops) =>
    {
        var payment = await db.Payments.FindAsync(id);
        if (payment is null || payment.TokenHash != tokens.Hash(t))
            return Results.Json(new { error = "Zahlung nicht gefunden" }, statusCode: 404);
        var wasPaid = payment.Status == PaymentStatus.Paid;
        if (payment.Status == PaymentStatus.Pending && !string.IsNullOrWhiteSpace(payment.ExternalId))
        {
            try
            {
                if (payment.Provider == "stripe" && stripe.Enabled) await FulfillStripeIfPaid(db, stripe, payment);
                else if (paypal.Enabled) await CaptureIfPaid(db, paypal, payment);
            }
            catch (Exception) { }
        }
        if (!wasPaid && payment.Status == PaymentStatus.Paid)
            await NotifyPaidAsync(db, ops, payment);
        return Results.Json(await PaymentDtoAsync(db, payment, t));
    });

    app.MapGet("/api/invoices/{id}.pdf", async (Guid id, string t, AppDbContext db, TokenHasher tokens) =>
    {
        var payment = await db.Payments.FindAsync(id);
        if (payment is null || payment.TokenHash != tokens.Hash(t))
            return Results.Json(new { error = "Rechnung nicht gefunden" }, statusCode: 404);
        var invoice = await db.Invoices.FirstOrDefaultAsync(x => x.PaymentId == payment.Id);
        var order = await db.Orders.FindAsync(payment.OrderId);
        if (invoice is null || order is null) return Results.Json(new { error = "Rechnung nicht gefunden" }, statusCode: 404);
        var profile = await db.ProviderProfiles.FindAsync(order.ProviderProfileId);
        var user = profile is null ? null : await db.Users.FindAsync(profile.UserId);
        if (profile is null || user is null) return Results.Json(new { error = "Rechnung nicht gefunden" }, statusCode: 404);
        var pdf = InvoicePdf.Render(invoice, order, payment, profile, user, order.Lang == "en");
        return Results.File(pdf, "application/pdf", $"{invoice.Number}.pdf");
    });

    app.MapPost("/api/payments/{id}/retry", async (Guid id, HttpRequest req, AppDbContext db, TokenHasher tokens, PayPalCheckoutService paypal, StripeCheckoutService stripe) =>
    {
        var body = await Read(req);
        var t = Get(body, "t") ?? "";
        var payment = await db.Payments.FindAsync(id);
        if (payment is null || payment.TokenHash != tokens.Hash(t))
            return Results.Json(new { error = "Zahlung nicht gefunden" }, statusCode: 404);
        var order = await db.Orders.FindAsync(payment.OrderId);
        var returnUrl = $"{req.Scheme}://{req.Host}/anbieter.html?zahlung={payment.Id}&t={Uri.EscapeDataString(t)}";
        if (payment.Provider == "stripe")
        {
            if (!stripe.Enabled) return Results.Json(new { error = "Stripe ist nicht freigeschaltet." }, statusCode: 503);
            var profile = order is null ? null : await db.ProviderProfiles.FindAsync(order.ProviderProfileId);
            var user = profile is null ? null : await db.Users.FindAsync(profile.UserId);
            var created = await stripe.CreateCheckoutAsync(payment.Id, payment.Reference, "ITAIHR", payment.Amount, order?.Net ?? payment.Amount, order?.Lang ?? "de", user?.Email ?? "", returnUrl, returnUrl + "&abbruch=1");
            payment.ExternalId = created.SessionId;
            payment.CheckoutUrl = created.CheckoutUrl;
        }
        else
        {
            if (!paypal.Enabled) return Results.Json(new { error = "PayPal ist nicht freigeschaltet." }, statusCode: 503);
            var created = await paypal.CreateOrderAsync(payment.Id, payment.Reference, "ITAIHR", payment.Amount, order?.Lang ?? "de", returnUrl);
            payment.ExternalId = created.OrderId;
            payment.CheckoutUrl = created.ApproveUrl;
        }
        payment.Status = PaymentStatus.Pending;
        await db.SaveChangesAsync();
        return Results.Json(await PaymentDtoAsync(db, payment, t));
    });

    app.MapPost("/api/webhooks/paypal", async (HttpRequest req, AppDbContext db, PayPalCheckoutService paypal, OpsNotify ops) =>
    {
        using var doc = await JsonDocument.ParseAsync(req.Body);
        var headers = req.Headers.ToDictionary(x => x.Key, x => x.Value.ToString(), StringComparer.OrdinalIgnoreCase);
        if (!await paypal.VerifyWebhookAsync(headers, doc.RootElement))
            return Results.Json(new { error = "Signatur ungültig" }, statusCode: 400);
        var eventId = doc.RootElement.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
        if (string.IsNullOrWhiteSpace(eventId)) return Results.Json(new { error = "Ereignis ohne ID" }, statusCode: 400);
        if (await db.WebhookReceipts.AnyAsync(x => x.EventId == eventId))
            return Results.Json(new { ok = true, duplicate = true });
        db.WebhookReceipts.Add(new WebhookReceipt { Source = "paypal", EventId = eventId, Type = doc.RootElement.TryGetProperty("event_type", out var typeEl) ? typeEl.GetString() ?? "" : "", Ok = true });
        var customId = FindPayPalCustomId(doc.RootElement);
        if (Guid.TryParse(customId, out var paymentId))
        {
            var payment = await db.Payments.FindAsync(paymentId);
            if (payment is not null && !string.IsNullOrWhiteSpace(payment.ExternalId))
            {
                var wasPaid = payment.Status == PaymentStatus.Paid;
                await CaptureIfPaid(db, paypal, payment);
                if (!wasPaid && payment.Status == PaymentStatus.Paid)
                    await NotifyPaidAsync(db, ops, payment);
            }
        }
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/webhooks/stripe", async (HttpRequest req, AppDbContext db, StripeCheckoutService stripe, OpsNotify ops) =>
    {
        if (!stripe.WebhookReady)
            return Results.Json(new { error = "Stripe-Webhook ist nicht konfiguriert." }, statusCode: 503);
        using var reader = new StreamReader(req.Body);
        var json = await reader.ReadToEndAsync();
        Stripe.Event stripeEvent;
        try { stripeEvent = stripe.ConstructEvent(json, req.Headers["Stripe-Signature"].ToString()); }
        catch (Exception) { return Results.Json(new { error = "Signatur ungültig" }, statusCode: 400); }
        if (await db.WebhookReceipts.AnyAsync(x => x.EventId == stripeEvent.Id))
            return Results.Json(new { ok = true, duplicate = true });
        db.WebhookReceipts.Add(new WebhookReceipt { Source = "stripe", EventId = stripeEvent.Id, Type = stripeEvent.Type, Ok = true });
        if (stripeEvent.Data?.Object is Stripe.Checkout.Session session)
        {
            var payment = await FindStripePayment(db, session);
            if (payment is not null)
            {
                if (stripeEvent.Type is "checkout.session.completed" or "checkout.session.async_payment_succeeded")
                {
                    var wasPaid = payment.Status == PaymentStatus.Paid;
                    await FulfillStripeIfPaid(db, stripe, payment, session);
                    if (!wasPaid && payment.Status == PaymentStatus.Paid)
                        await NotifyPaidAsync(db, ops, payment);
                }
                else if (stripeEvent.Type is "checkout.session.async_payment_failed")
                    payment.Status = PaymentStatus.Failed;
                else if (stripeEvent.Type is "checkout.session.expired" && payment.Status == PaymentStatus.Pending)
                    payment.Status = PaymentStatus.Cancelled;
            }
        }
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/payments/{id}/simulate", () => Results.Json(new { error = "Zahlungssimulation ist deaktiviert." }, statusCode: 404));

    app.MapPost("/api/admin/login", async (HttpRequest req, AuthService auth, AppDbContext db, AppOptions opt) =>
    {
        var body = await Read(req);
        var email = Get(body, "email");
        if (string.IsNullOrWhiteSpace(email))
        {
            var admin = await db.Users.Include(x => x.Roles).FirstOrDefaultAsync(x => x.Roles.Any(r => r.Role == RoleNames.Administrator));
            email = admin?.Email;
        }
        var (ok, error, token, user, mfa) = await auth.LoginAsync(email ?? "", Get(body, "password") ?? "", Get(body, "totp"), true, req.HttpContext.Connection.RemoteIpAddress?.ToString());
        if (!ok) return Results.Json(new { error, mfaRequired = mfa, mfaSetupRequired = user is { MfaEnabled: false } }, statusCode: 401);
        SessionAuth.SetSession(req.HttpContext.Response, req, SessionAuth.AdminCookie, token!, opt.AdminSessionTtlHours);
        return Results.Json(new { token });
    });

    app.MapPost("/api/admin/mfa/begin", async (HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        var body = await Read(req);
        var email = Get(body, "email") ?? (await db.Users.Include(x => x.Roles).FirstOrDefaultAsync(x => x.Roles.Any(r => r.Role == RoleNames.Administrator)))?.Email;
        var user = await db.Users.FirstOrDefaultAsync(x => x.Email == email);
        var passwords = req.HttpContext.RequestServices.GetRequiredService<PasswordHasher>();
        if (user is null || !passwords.Verify(Get(body, "password") ?? "", user.PasswordHash))
            return Results.Json(new { error = "Anmeldung erforderlich" }, statusCode: 401);
        var (secret, uri) = await auth.BeginMfaAsync(user);
        return Results.Json(new { secret, uri });
    });

    app.MapPost("/api/admin/mfa/confirm", async (HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        var body = await Read(req);
        var email = Get(body, "email") ?? (await db.Users.Include(x => x.Roles).FirstOrDefaultAsync(x => x.Roles.Any(r => r.Role == RoleNames.Administrator)))?.Email;
        var user = await db.Users.FirstOrDefaultAsync(x => x.Email == email);
        var passwords = req.HttpContext.RequestServices.GetRequiredService<PasswordHasher>();
        if (user is null || (Get(body, "password") is { Length: > 0 } pw && !passwords.Verify(pw, user.PasswordHash)))
            return Results.Json(new { error = "Anmeldung erforderlich" }, statusCode: 401);
        if (user is null) return Results.Json(new { error = "Unbekannt" }, statusCode: 404);
        var ok = await auth.ConfirmMfaAsync(user, Get(body, "code") ?? "");
        return ok ? Results.Json(new { ok = true }) : Results.Json(new { error = "MFA-Code ungültig" }, statusCode: 400);
    });

    app.MapPost("/api/admin/password", async (HttpRequest req, AuthService auth, AuditService audit) =>
    {
        var admin = await RequireAdmin(req, auth);
        if (admin is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var body = await Read(req);
        var (ok, error) = await auth.ChangePasswordAsync(admin, Get(body, "old") ?? Get(body, "current"), Get(body, "new") ?? "", requireCurrent: true);
        if (ok) await audit.WriteAsync(admin.Id, "admin.password", admin.Email, "Passwort geändert");
        return ok ? Results.Json(new { ok = true }) : Results.Json(new { error }, statusCode: 400);
    });

    app.MapPost("/api/admin/jobs/refresh", async (HttpRequest req, AuthService auth, CatalogImportService importer, ImportReviewService review) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var run = await importer.ImportExistingCatalogAsync();
        await review.ReviewPendingAsync();
        return Results.Json(new { started = true, created = run.Created, updated = run.Updated });
    });

    app.MapGet("/api/admin/summary", async (HttpRequest req, AuthService auth, AppDbContext db, AppOptions opt) =>
    {
        var admin = await RequireAdmin(req, auth);
        if (admin is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)).ToString("yyyy-MM-dd");
        var daily = await db.PageStats.Where(x => string.Compare(x.Day, since) >= 0)
            .GroupBy(x => x.Day).Select(g => new { day = g.Key, n = g.Sum(x => x.Count) }).OrderBy(x => x.day).ToListAsync();
        var sections = await db.PageStats.Where(x => string.Compare(x.Day, since) >= 0)
            .GroupBy(x => x.Section).Select(g => new { section = g.Key, n = g.Sum(x => x.Count) }).OrderByDescending(x => x.n).Take(10).ToListAsync();
        var clicks = await db.ClickStats.Where(x => string.Compare(x.Day, since) >= 0)
            .GroupBy(x => x.Target).Select(g => new { target = g.Key, n = g.Sum(x => x.Count) }).OrderByDescending(x => x.n).Take(10).ToListAsync();
        var stand = await db.Jobs.MaxAsync(x => x.PublishedOn);
        return Results.Json(new
        {
            counts = new
            {
                providers_pruefung = await db.ProviderProfiles.CountAsync(x => x.Status == AccountStatus.InReview),
                providers_verifiziert = await db.ProviderProfiles.CountAsync(x => x.Status == AccountStatus.Verified),
                reports_neu = await db.Reports.CountAsync(x => x.Status == "neu"),
                orders_aktiv = await db.Orders.CountAsync(x => x.Status == OrderStatus.Active),
                leads_neu = await db.Leads.CountAsync(x => x.Status == "neu"),
                subs_bestaetigt = await db.Subscribers.CountAsync(x => x.Status == "bestätigt"),
                subs_ausstehend = await db.Subscribers.CountAsync(x => x.Status == "ausstehend"),
                jobs = await db.Jobs.CountAsync(),
                news = await db.News.CountAsync()
            },
            revenue = 0,
            pipeline = 0,
            mail = opt.MailEnabled,
            jobs = new { count = await db.Jobs.CountAsync(), stand = stand?.ToString("yyyy-MM-dd"), running = false },
            daily,
            sections,
            clicks
        });
    });

    app.MapGet("/api/admin/list/{tab}", async (string tab, HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        return Results.Json(await AdminList(db, tab));
    });

    app.MapGet("/api/admin/export/{tab}", async (string tab, HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var rows = await AdminList(db, tab);
        var csv = ToCsv(rows);
        return Results.Text("\ufeff" + csv, "text/csv; charset=utf-8");
    });

    app.MapPatch("/api/admin/orders/{id}", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var order = await db.Orders.FindAsync(id);
        if (order is null) return Results.Json(new { error = "nicht gefunden" }, statusCode: 404);
        var status = Get(await Read(req), "status");
        order.Status = ParseOrderStatus(status);
        if (order.Status == OrderStatus.Active && order.ActiveFrom is null)
        {
            order.ActiveFrom = DateOnly.FromDateTime(DateTime.UtcNow);
            order.ActiveUntil = order.ActiveFrom.Value.AddDays(30 * Math.Max(1, order.Months));
        }
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPatch("/api/admin/providers/{id}", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db, AuditService audit) =>
    {
        var admin = await RequireAdmin(req, auth);
        if (admin is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var profile = await db.ProviderProfiles.FindAsync(id);
        if (profile is null) return Results.Json(new { error = "nicht gefunden" }, statusCode: 404);
        var body = await Read(req);
        profile.Status = ParseProviderStatus(Get(body, "status"));
        profile.Note = Get(body, "note") ?? profile.Note;
        if (profile.Status == AccountStatus.Verified) profile.VerifiedAt ??= DateTimeOffset.UtcNow;
        if (profile.Status is AccountStatus.Rejected or AccountStatus.Locked)
        {
            var orders = await db.Orders.Where(x => x.ProviderProfileId == profile.Id && x.Status != OrderStatus.Cancelled).ToListAsync();
            foreach (var order in orders) order.Status = OrderStatus.Cancelled;
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync(admin.Id, "admin.provider", profile.Id.ToString(), profile.Status.ToString());
        return Results.Json(new { ok = true });
    });

    app.MapPatch("/api/admin/reports/{id}", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var row = await db.Reports.FindAsync(id);
        if (row is null) return Results.Json(new { error = "nicht gefunden" }, statusCode: 404);
        row.Status = Get(await Read(req), "status") ?? row.Status;
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPatch("/api/admin/leads/{id}", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var row = await db.Leads.FindAsync(id);
        if (row is null) return Results.Json(new { error = "nicht gefunden" }, statusCode: 404);
        row.Status = Get(await Read(req), "status") ?? row.Status;
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapDelete("/api/admin/subscribers/{id}", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var row = await db.Subscribers.FindAsync(id);
        if (row is not null) db.Subscribers.Remove(row);
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPatch("/api/admin/payments/{id}", async (HttpRequest req, AuthService auth) =>
        await RequireAdmin(req, auth) is null
            ? Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401)
            : Results.Json(new { error = "Zahlungen sind noch nicht freigeschaltet." }, statusCode: 503));
    app.MapPost("/api/admin/payments/{id}/refund", async (HttpRequest req, AuthService auth) =>
        await RequireAdmin(req, auth) is null
            ? Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401)
            : Results.Json(new { error = "Zahlungen sind noch nicht freigeschaltet." }, statusCode: 503));
    app.MapGet("/api/admin/payments/sepa-export", async (HttpRequest req, AuthService auth) =>
        await RequireAdmin(req, auth) is null
            ? Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401)
            : Results.Json(new { error = "SEPA ist noch nicht freigeschaltet." }, statusCode: 503));
    app.MapPost("/api/admin/payments/camt", async (HttpRequest req, AuthService auth) =>
        await RequireAdmin(req, auth) is null
            ? Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401)
            : Results.Json(new { error = "CAMT-Import ist noch nicht freigeschaltet." }, statusCode: 503));
    app.MapGet("/api/admin/invoices/{id}.pdf", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var payment = await db.Payments.FindAsync(id);
        if (payment is null) return Results.Json(new { error = "nicht gefunden" }, statusCode: 404);
        var invoice = await db.Invoices.FirstOrDefaultAsync(x => x.PaymentId == payment.Id);
        var order = await db.Orders.FindAsync(payment.OrderId);
        if (invoice is null || order is null) return Results.Json(new { error = "Rechnung nicht gefunden" }, statusCode: 404);
        var profile = await db.ProviderProfiles.FindAsync(order.ProviderProfileId);
        var user = profile is null ? null : await db.Users.FindAsync(profile.UserId);
        if (profile is null || user is null) return Results.Json(new { error = "Rechnung nicht gefunden" }, statusCode: 404);
        var pdf = InvoicePdf.Render(invoice, order, payment, profile, user, order.Lang == "en");
        return Results.File(pdf, "application/pdf", $"{invoice.Number}.pdf");
    });

    app.MapPatch("/api/admin/users/{id}", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db, AuditService audit) =>
    {
        var admin = await RequireAdmin(req, auth);
        if (admin is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        if (admin.Id == id) return Results.Json(new { error = "Das eigene Konto kann hier nicht geändert werden." }, statusCode: 400);
        var user = await db.Users.Include(x => x.Roles).FirstOrDefaultAsync(x => x.Id == id);
        if (user is null || user.Status == AccountStatus.Deleted) return Results.Json(new { error = "nicht gefunden" }, statusCode: 404);
        var body = await Read(req);
        var action = (Get(body, "status") ?? "").Trim().ToLowerInvariant();
        if (action is "gesperrt" or "locked")
        {
            if (user.Roles.Any(r => r.Role == RoleNames.Administrator))
            {
                var otherAdmins = await db.Users.Include(x => x.Roles)
                    .CountAsync(x => x.Id != user.Id && x.Status != AccountStatus.Deleted && x.Status != AccountStatus.Locked && x.Roles.Any(r => r.Role == RoleNames.Administrator));
                if (otherAdmins == 0) return Results.Json(new { error = "Der letzte Administrator kann nicht gesperrt werden." }, statusCode: 400);
            }
            user.Status = AccountStatus.Locked;
            var sessions = await db.Sessions.Where(x => x.UserId == user.Id && x.RevokedAt == null).ToListAsync();
            foreach (var session in sessions) session.RevokedAt = DateTimeOffset.UtcNow;
        }
        else if (action is "entsperrt" or "unlocked")
        {
            user.Status = user.EmailVerified ? AccountStatus.InReview : AccountStatus.EmailOpen;
            user.LockoutUntil = null;
            user.FailedLogins = 0;
        }
        else return Results.Json(new { error = "Unbekannte Aktion" }, statusCode: 400);
        await db.SaveChangesAsync();
        await audit.WriteAsync(admin.Id, "admin.user", user.Id.ToString(), user.Status.ToString());
        return Results.Json(new { ok = true, status = user.Status.ToString() });
    });

    app.MapGet("/api/admin/activity", async (HttpRequest req, AuthService auth, ActivityLogService activity, AuditUnlockStore unlock) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        Guid? userId = Guid.TryParse(req.Query["userId"], out var uid) ? uid : null;
        var open = string.Equals(req.Query["open"], "true", StringComparison.OrdinalIgnoreCase);
        var take = int.TryParse(req.Query["take"], out var n) ? n : 150;
        var unlocked = unlock.IsUnlocked(req.Headers["X-Audit-Token"]);
        return Results.Json(await activity.ListAsync(req.Query["kind"], userId, req.Query["source"], req.Query["route"], open, unlocked, take));
    });

    app.MapGet("/api/admin/audit/status", async (HttpRequest req, AuthService auth, IAdminDataSeal seal, AuditUnlockStore unlock) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        return Results.Json(new { canOpenSeals = seal.CanOpen, auditUnlocked = unlock.IsUnlocked(req.Headers["X-Audit-Token"]) });
    });

    app.MapPost("/api/admin/audit/unlock", async (HttpRequest req, AuthService auth, IAdminDataSeal seal, AuditUnlockStore unlock, ActivityLogService activity) =>
    {
        var admin = await RequireAdmin(req, auth);
        if (admin is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        if (!seal.CanOpen) return Results.Json(new { error = "Audit-Schlüssel fehlt." }, statusCode: 503);
        var issued = unlock.Issue();
        await activity.RecordAsync(admin.Id, "audit_unlock", "admin", "/api/admin/audit/unlock", new { minutes = issued.Minutes, at = DateTimeOffset.UtcNow });
        return Results.Json(new { ok = true, token = issued.Token, minutes = issued.Minutes, auditUnlocked = true });
    });

    app.MapPost("/api/admin/audit/lock", async (HttpRequest req, AuthService auth, AuditUnlockStore unlock, ActivityLogService activity) =>
    {
        var admin = await RequireAdmin(req, auth);
        if (admin is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        unlock.Revoke(req.Headers["X-Audit-Token"]);
        await activity.RecordAsync(admin.Id, "audit_lock", "admin", "/api/admin/audit/lock", new { at = DateTimeOffset.UtcNow });
        return Results.Json(new { ok = true, auditUnlocked = false });
    });

    app.MapGet("/api/admin/queue", async (HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var rows = (await db.JobQueue.ToListAsync()).OrderByDescending(x => x.CreatedAt).Take(100).ToList();
        return Results.Json(rows.Select(x => new { x.Id, x.Kind, x.Status, x.Attempts, x.CreatedAt, x.FinishedAt, x.Error }));
    });

    app.MapGet("/api/admin/ingest/summary", async (HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var review = await CountStatus(db, CatalogStatus.ImportedUnverified) + await CountStatus(db, CatalogStatus.InReview);
        return Results.Json(new
        {
            by = new[] { new { status = "published", n = await CountStatus(db, CatalogStatus.Published) } },
            review,
            sources = await db.ImportSources.CountAsync(x => x.Enabled),
            failing = await db.ImportSources.CountAsync(x => x.LastError != null),
            running = Array.Empty<object>(),
            items = await CatalogCounts(db),
            questions_open = await db.AgentQuestions.CountAsync(x => x.Status == "offen"),
            runs = (await db.ImportRuns.ToListAsync()).OrderByDescending(x => x.StartedAt).Take(20).Select(x => new
            {
                started_at = x.StartedAt,
                name = "catalog",
                status = x.Status,
                fetched = x.Fetched,
                created = x.Created,
                updated = x.Updated,
                duplicates = x.Duplicates,
                skipped = 0,
                to_review = x.Created,
                published = 0,
                expired = 0,
                message = x.Message
            }).ToList()
        });
    });

    app.MapGet("/api/admin/ingest/sources", async (HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var rows = await db.ImportSources.OrderBy(x => x.Name).ToListAsync();
        return Results.Json(rows.Select(x => new
        {
            id = x.Id,
            name = x.Name,
            url = x.Url,
            connector = x.SourceType,
            types = new[] { x.Category },
            legal_basis = x.UsageAllowed ? "vorhandener Katalog, ungeprüft" : "Nutzung nicht bestätigt",
            last_run_at = x.LastSuccessAt,
            items_total = 0,
            fail_count = x.LastError is null ? 0 : 1,
            last_error = x.LastError,
            trusted = x.TrustLevel > 0,
            enabled = x.Enabled,
            region = x.Region,
            reliability = x.ReliabilityScore,
            check_mode = x.CheckMode,
            sample_percent = x.SamplePercent,
            reliability_detail = x.ReliabilityJson,
            jobs_seen = x.JobsSeen,
            jobs_checked = x.JobsChecked,
            auto_publish = false
        }));
    });

    app.MapPatch("/api/admin/ingest/sources/{id}", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var row = await db.ImportSources.FindAsync(id);
        if (row is null) return Results.Json(new { error = "nicht gefunden" }, statusCode: 404);
        var body = await Read(req);
        if (body.TryGetValue("enabled", out var enabled)) row.Enabled = enabled.ToString() is "1" or "true" or "True";
        if (body.TryGetValue("trusted", out var trusted)) row.TrustLevel = trusted.ToString() is "1" or "true" or "True" ? 1 : 0;
        row.AutoPublish = false;
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapGet("/api/admin/ingest/items", async (HttpRequest req, AuthService auth, AppDbContext db, string? status, string? type, string? q, int? limit) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var take = Math.Clamp(limit ?? 200, 1, 500);
        var items = await LoadIngestItems(db, status, type, q, take);
        return Results.Json(items);
    });

    app.MapPatch("/api/admin/ingest/items/{id}", async (Guid id, HttpRequest req, AuthService auth, AppDbContext db, JobReviewAgent review) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var body = await Read(req);
        var action = Get(body, "action");
        var entry = await FindCatalog(db, id);
        if (entry is null) return Results.Json(new { error = "nicht gefunden" }, statusCode: 404);
        if (action == "approve")
        {
            entry.Status = CatalogStatus.Published;
            entry.Verified = true;
        }
        else if (action is "reject" or "remove")
        {
            entry.Status = action == "remove" ? CatalogStatus.Archived : CatalogStatus.Rejected;
            if (action == "remove") entry.ArchiveReason = "Von Hand archiviert";
            entry.Verified = false;
        }
        if (entry is JobPosting job)
            await review.RecordDecisionAsync(job, action == "approve");
        entry.LastCheckedAt = DateTimeOffset.UtcNow;
        var approval = await db.Approvals.FirstOrDefaultAsync(x => x.TargetId == id && x.Status == "offen");
        if (approval is not null)
        {
            approval.Status = action == "approve" ? "freigegeben" : "abgelehnt";
            approval.Reason = Get(body, "note") ?? approval.Reason;
        }
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/admin/ingest/run", async (HttpRequest req, AuthService auth, AppDbContext db, CatalogImportService importer, ImportReviewService review, JobReviewAgent jobs, JobSearchAgent search, CatalogCleanupAgent cleanup) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var body = await Read(req);
        var agent = Get(body, "agent");
        if (agent is "search-dach" or "search-europe" or "review-jobs" or "cleanup")
        {
            // Läuft direkt hier. Nicht zusätzlich einreihen, sonst startet der Worker denselben Agenten noch einmal.
            var since = DateTimeOffset.UtcNow.AddMinutes(-15);
            var active = (await db.AgentRuns.Where(x => x.Agent == agent && x.Status == "running").ToListAsync()).Any(x => x.StartedAt > since);
            if (active) return Results.Json(new { error = "Dieser Agent läuft bereits." }, statusCode: 409);
            var result = agent switch
            {
                "search-dach" => await search.RunDachAsync(),
                "search-europe" => await search.RunEuropeAsync(),
                "cleanup" => await cleanup.RunAsync(manual: true),
                _ => await jobs.ReviewAsync()
            };
            return Results.Json(new { started = result.Status != "skipped", agent, status = result.Status, created = result.Created, flagged = result.Flagged, reviewed = result.Reviewed, cost = result.EstimatedCostEur, message = result.Message });
        }
        var run = await importer.ImportExistingCatalogAsync();
        await search.SeedKnownSourcesAsync();
        var flagged = await review.ReviewPendingAsync();
        var jobReview = await jobs.ReviewAsync();
        return Results.Json(new { started = true, created = run.Created, flagged = flagged + jobReview.Flagged });
    });

    app.MapGet("/api/admin/agents", async (HttpRequest req, AuthService auth, AppDbContext db, AppOptions opt) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        await AgentProfiles.EnsureAllAsync(db);
        var usages = await db.LlmUsages.ToListAsync();
        var runs = (await db.AgentRuns.ToListAsync()).OrderByDescending(x => x.StartedAt).Take(30).ToList();
        var skills = await db.AgentSkills.ToListAsync();
        var questions = (await db.AgentQuestions.ToListAsync()).OrderByDescending(x => x.CreatedAt).Take(50).ToList();
        string[] agents = AgentProfiles.Keys;
        return Results.Json(new
        {
            llm_enabled = opt.LlmEnabled,
            model = opt.LlmModel,
            agents = agents.Select(agent =>
            {
                var skill = skills.FirstOrDefault(x => x.Key == agent);
                return new
                {
                    key = agent,
                    name = AgentProfiles.Name(agent),
                    enabled = skill?.Enabled ?? true,
                    instructions = skill?.Instructions ?? AgentProfiles.DefaultInstructions(agent),
                    config = skill?.ConfigJson ?? AgentProfiles.DefaultConfig(agent),
                    updated_at = skill?.UpdatedAt,
                    calls = usages.Count(x => x.Agent == agent),
                    estimated_cost_eur = usages.Where(x => x.Agent == agent).Sum(x => x.EstimatedCostEur)
                };
            }),
            costs = agents.Select(agent => new
            {
                agent,
                calls = usages.Count(x => x.Agent == agent),
                input_tokens = usages.Where(x => x.Agent == agent).Sum(x => x.InputTokens),
                output_tokens = usages.Where(x => x.Agent == agent).Sum(x => x.OutputTokens),
                estimated_cost_eur = usages.Where(x => x.Agent == agent).Sum(x => x.EstimatedCostEur)
            }),
            runs = runs.Select(x => new { x.StartedAt, x.Agent, x.Status, x.Fetched, x.Created, x.Reviewed, x.Flagged, cost = x.EstimatedCostEur, x.Message }),
            skill = skills.FirstOrDefault(x => x.Key == JobReviewAgent.SkillKey)?.Instructions ?? JobReviewAgent.DefaultSkill,
            questions = questions.Select(x => new { x.Id, x.CreatedAt, x.Agent, x.Status, x.Question, x.Answer, x.ContextJson })
        });
    });

    app.MapGet("/api/admin/agents/{key}", async (string key, HttpRequest req, AuthService auth, AppDbContext db, AppOptions opt) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        if (!AgentProfiles.Keys.Contains(key)) return Results.Json(new { error = "Unbekannter Agent." }, statusCode: 404);
        await AgentProfiles.EnsureAllAsync(db);
        var skill = await db.AgentSkills.FindAsync(key);
        var usages = await db.LlmUsages.Where(x => x.Agent == key).ToListAsync();
        var runs = (await db.AgentRuns.Where(x => x.Agent == key).ToListAsync()).OrderByDescending(x => x.StartedAt).Take(10).ToList();
        return Results.Json(new
        {
            key,
            name = AgentProfiles.Name(key),
            enabled = skill?.Enabled ?? true,
            instructions = skill?.Instructions ?? AgentProfiles.DefaultInstructions(key),
            config = skill?.ConfigJson ?? AgentProfiles.DefaultConfig(key),
            updated_at = skill?.UpdatedAt,
            llm_enabled = opt.LlmEnabled,
            model = opt.LlmModel,
            calls = usages.Count,
            estimated_cost_eur = usages.Sum(x => x.EstimatedCostEur),
            runs = runs.Select(x => new { x.StartedAt, x.Status, x.Fetched, x.Created, x.Reviewed, x.Flagged, cost = x.EstimatedCostEur, x.Message })
        });
    });

    app.MapPost("/api/admin/agents/{key}", async (string key, HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        if (!AgentProfiles.Keys.Contains(key)) return Results.Json(new { error = "Unbekannter Agent." }, statusCode: 404);
        await AgentProfiles.EnsureAllAsync(db);
        var body = await Read(req);
        var skill = await db.AgentSkills.FindAsync(key) ?? new AgentSkill { Key = key };
        if (body.TryGetValue("instructions", out var instructions))
        {
            var text = instructions.ValueKind == JsonValueKind.String ? instructions.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(text)) return Results.Json(new { error = "Skill-Text fehlt." }, statusCode: 400);
            skill.Instructions = text;
        }
        if (body.TryGetValue("enabled", out var enabled))
            skill.Enabled = enabled.ValueKind == JsonValueKind.True || enabled.ToString() is "1" or "true" or "True";
        if (body.TryGetValue("config", out var config))
            skill.ConfigJson = config.ValueKind == JsonValueKind.String ? config.GetString() ?? "{}" : config.GetRawText();
        skill.UpdatedAt = DateTimeOffset.UtcNow;
        if (db.Entry(skill).State == EntityState.Detached) db.AgentSkills.Add(skill);
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/admin/agents/skill", async (HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var body = await Read(req);
        var text = Get(body, "instructions") ?? "";
        if (string.IsNullOrWhiteSpace(text)) return Results.Json(new { error = "Skill-Text fehlt." }, statusCode: 400);
        var skill = await db.AgentSkills.FindAsync(JobReviewAgent.SkillKey) ?? new AgentSkill { Key = JobReviewAgent.SkillKey };
        skill.Instructions = text;
        skill.UpdatedAt = DateTimeOffset.UtcNow;
        if (db.Entry(skill).State == EntityState.Detached) db.AgentSkills.Add(skill);
        await db.SaveChangesAsync();
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/admin/agents/questions/{id}", async (Guid id, HttpRequest req, AuthService auth, JobReviewAgent review) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var body = await Read(req);
        var answer = Get(body, "answer") ?? "";
        if (string.IsNullOrWhiteSpace(answer)) return Results.Json(new { error = "Antwort fehlt." }, statusCode: 400);
        var updateSkill = Get(body, "update_skill") is "1" or "true" or "True";
        await review.AnswerAsync(id, answer, updateSkill);
        return Results.Json(new { ok = true });
    });

    app.MapPost("/api/admin/ingest/export", async (HttpRequest req, AuthService auth, AppDbContext db) =>
    {
        if (await RequireAdmin(req, auth) is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        return Results.Json(new
        {
            jobs = await db.Jobs.CountAsync(),
            news = await db.News.CountAsync(),
            trainings = await db.Trainings.CountAsync()
        });
    });

    app.MapGet("/api/messages/inbox", async (HttpRequest req, AuthService auth, AppDbContext db, FieldEncryptor enc) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.UserToken(req), "user");
        if (user is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        var convIds = await db.ConversationParticipants.Where(x => x.UserId == user.Id).Select(x => x.ConversationId).ToListAsync();
        var conversations = await db.Conversations.Where(x => convIds.Contains(x.Id)).ToListAsync();
        var participants = await db.ConversationParticipants.Where(x => convIds.Contains(x.ConversationId)).ToListAsync();
        var otherIds = participants.Where(x => x.UserId != user.Id).Select(x => x.UserId).Distinct().ToList();
        var others = await db.Users.Where(x => otherIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var messages = await db.Messages.Where(x => convIds.Contains(x.ConversationId)).ToListAsync();
        var rows = conversations
            .Select(c =>
            {
                var otherId = participants.FirstOrDefault(p => p.ConversationId == c.Id && p.UserId != user.Id)?.UserId;
                var thread = messages.Where(m => m.ConversationId == c.Id).OrderBy(m => m.CreatedAt).ToList();
                var last = thread.LastOrDefault();
                return new
                {
                    id = c.Id,
                    subject = c.Subject,
                    otherEmail = otherId is { } oid && others.TryGetValue(oid, out var other) && other.Status != AccountStatus.Deleted ? other.Email : "",
                    lastAt = last?.CreatedAt ?? c.CreatedAt,
                    messages = thread.Select(m => new { m.Id, m.SenderId, mine = m.SenderId == user.Id, body = enc.Decrypt(m.BodyEncrypted), m.CreatedAt })
                };
            })
            .OrderByDescending(x => x.lastAt)
            .Take(100)
            .ToList();
        return Results.Json(rows);
    });

    app.MapPost("/api/messages", async (HttpRequest req, AuthService auth, AppDbContext db, FieldEncryptor enc, OpsNotify ops) =>
    {
        var user = await auth.ResolveAsync(SessionAuth.UserToken(req), "user");
        if (user is null) return Results.Json(new { error = "Nicht angemeldet" }, statusCode: 401);
        if (!user.EmailVerified) return Results.Json(new { error = "Bitte zuerst die E-Mail-Adresse bestätigen." }, statusCode: 403);
        var body = await Read(req);
        var text = Get(body, "body") ?? "";
        if (string.IsNullOrWhiteSpace(text)) return Results.Json(new { error = "Nachricht fehlt" }, statusCode: 400);
        if (Guid.TryParse(Get(body, "conversationId"), out var conversationId))
        {
            var participant = await db.ConversationParticipants.FirstOrDefaultAsync(x => x.ConversationId == conversationId && x.UserId == user.Id);
            if (participant is null) return Results.Json(new { error = "Gespräch nicht gefunden" }, statusCode: 404);
            db.Messages.Add(new PrivateMessage { ConversationId = conversationId, SenderId = user.Id, BodyEncrypted = enc.Encrypt(text) });
            await db.SaveChangesAsync();
            await req.HttpContext.RequestServices.GetRequiredService<ActivityLogService>()
                .RecordAsync(user.Id, "message_sent", new { conversationId, length = text.Trim().Length });
            await ops.EventAsync("Nachricht", $"Von: {user.Email}\nGespräch: {conversationId}\nLänge: {text.Trim().Length}\nInhalt wird nicht per E-Mail weitergegeben.");
            return Results.Json(new { id = conversationId });
        }
        Guid recipientId;
        var recipientEmail = (Get(body, "recipientEmail") ?? "").Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(recipientEmail))
        {
            var recipient = await db.Users.FirstOrDefaultAsync(x => x.Email == recipientEmail && x.Status != AccountStatus.Deleted && x.Status != AccountStatus.Locked);
            if (recipient is null) return Results.Json(new { error = "Empfänger nicht gefunden" }, statusCode: 400);
            recipientId = recipient.Id;
        }
        else if (!Guid.TryParse(Get(body, "recipientId"), out recipientId))
            return Results.Json(new { error = "Empfänger fehlt" }, statusCode: 400);
        if (recipientId == user.Id) return Results.Json(new { error = "Nachricht an sich selbst ist nicht möglich" }, statusCode: 400);
        if (!await db.Users.AnyAsync(x => x.Id == recipientId && x.Status != AccountStatus.Deleted && x.Status != AccountStatus.Locked))
            return Results.Json(new { error = "Empfänger nicht gefunden" }, statusCode: 400);
        var conv = new Conversation { Subject = Get(body, "subject") ?? "" };
        db.Conversations.Add(conv);
        db.ConversationParticipants.Add(new ConversationParticipant { ConversationId = conv.Id, UserId = user.Id });
        db.ConversationParticipants.Add(new ConversationParticipant { ConversationId = conv.Id, UserId = recipientId });
        db.Messages.Add(new PrivateMessage { ConversationId = conv.Id, SenderId = user.Id, BodyEncrypted = enc.Encrypt(text) });
        await db.SaveChangesAsync();
        await req.HttpContext.RequestServices.GetRequiredService<ActivityLogService>()
            .RecordAsync(user.Id, "message_sent", new { conversationId = conv.Id, length = text.Trim().Length });
        var other = await db.Users.FindAsync(recipientId);
        await ops.EventAsync("Nachricht", $"Von: {user.Email}\nAn: {other?.Email}\nBetreff: {conv.Subject}\nGespräch: {conv.Id}\nLänge: {text.Trim().Length}\nInhalt wird nicht per E-Mail weitergegeben.");
        return Results.Json(new { id = conv.Id });
    });
}

static bool IsEnglish(HttpRequest req, string? lang)
    => string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase)
       || req.Headers["X-Lang"].ToString().StartsWith("en", StringComparison.OrdinalIgnoreCase);

static Task<int> VisibleCount<T>(IQueryable<T> query) where T : CatalogEntry
    => query.CountAsync(x => x.Status != CatalogStatus.Rejected && x.Status != CatalogStatus.Archived && x.Status != CatalogStatus.Expired && x.Status != CatalogStatus.InReview);

static async Task<List<Dictionary<string, object?>>> Dir<T>(IQueryable<T> query, bool en) where T : CatalogEntry
{
    var rows = await query.Where(x => x.Status != CatalogStatus.Rejected && x.Status != CatalogStatus.Archived && x.Status != CatalogStatus.Expired && x.Status != CatalogStatus.InReview).ToListAsync();
    return rows.Select(x => CatalogJson.DirRow(x, en)).ToList();
}

static async Task<int> CountStatus(AppDbContext db, CatalogStatus status)
    => await db.Jobs.CountAsync(x => x.Status == status)
       + await db.Trainings.CountAsync(x => x.Status == status)
       + await db.Software.CountAsync(x => x.Status == status)
       + await db.AiTools.CountAsync(x => x.Status == status)
       + await db.ServiceProviders.CountAsync(x => x.Status == status)
       + await db.News.CountAsync(x => x.Status == status)
       + await db.Events.CountAsync(x => x.Status == status);

static async Task<Dictionary<string, object>> CatalogCounts(AppDbContext db)
{
    var result = new Dictionary<string, object>();
    async Task Add<T>(IQueryable<T> set, string type) where T : CatalogEntry
    {
        var by = await set.GroupBy(x => x.Status).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        result[type] = new
        {
            uncertain = by.GetValueOrDefault(CatalogStatus.InReview),
            unverified = by.GetValueOrDefault(CatalogStatus.ImportedUnverified),
            published = by.GetValueOrDefault(CatalogStatus.Published),
            rejected = by.GetValueOrDefault(CatalogStatus.Rejected),
            archived = by.GetValueOrDefault(CatalogStatus.Archived),
            expired = by.GetValueOrDefault(CatalogStatus.Expired)
        };
    }
    await Add(db.Jobs, "job");
    await Add(db.Trainings, "training");
    await Add(db.Software, "software");
    await Add(db.AiTools, "ai_tool");
    await Add(db.ServiceProviders, "service_provider");
    await Add(db.News, "news");
    await Add(db.Events, "community_event");
    return result;
}

static async Task<List<Dictionary<string, object?>>> AdminList(AppDbContext db, string tab)
{
    if (tab == "providers")
    {
        var rows = (await db.ProviderProfiles.ToListAsync()).OrderByDescending(x => x.CreatedAt).ToList();
        var users = await db.Users.Where(x => rows.Select(r => r.UserId).Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        return rows.Select(r => new Dictionary<string, object?>
        {
            ["id"] = r.Id,
            ["created"] = r.CreatedAt,
            ["email"] = users.GetValueOrDefault(r.UserId)?.Email,
            ["company"] = r.CompanyName,
            ["contact"] = r.ContactName,
            ["phone"] = "",
            ["website"] = r.Website,
            ["imprint"] = r.ImprintUrl,
            ["country"] = r.Country,
            ["register"] = "",
            ["vat"] = r.VatId,
            ["category"] = r.Category,
            ["status"] = ToLegacyStatus(r.Status, users.GetValueOrDefault(r.UserId)?.EmailVerified ?? false),
            ["note"] = r.Note,
            ["risk"] = r.RiskScore,
            ["flags"] = r.FlagsJson,
            ["email_ok"] = users.GetValueOrDefault(r.UserId)?.EmailVerified ?? false,
            ["verified"] = r.VerifiedAt
        }).ToList();
    }
    if (tab == "orders")
    {
        var rows = (await db.Orders.ToListAsync()).OrderByDescending(x => x.CreatedAt).ToList();
        var profiles = await db.ProviderProfiles.Where(x => rows.Select(r => r.ProviderProfileId).Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var users = await db.Users.Where(x => profiles.Values.Select(p => p.UserId).Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        return rows.Select(r =>
        {
            profiles.TryGetValue(r.ProviderProfileId, out var profile);
            var user = profile is null ? null : users.GetValueOrDefault(profile.UserId);
            return new Dictionary<string, object?>
            {
                ["id"] = r.Id,
                ["created"] = r.CreatedAt,
                ["package"] = r.PackageId,
                ["months"] = r.Months,
                ["price"] = r.Gross,
                ["company"] = profile?.CompanyName,
                ["contact"] = profile?.ContactName,
                ["email"] = user?.Email,
                ["address"] = "",
                ["vat"] = profile?.VatId,
                ["note"] = "",
                ["listing"] = r.ListingJson,
                ["active_from"] = r.ActiveFrom,
                ["active_until"] = r.ActiveUntil,
                ["clicks"] = 0,
                ["status"] = r.Status.ToString().ToLowerInvariant()
            };
        }).ToList();
    }
    if (tab == "payments")
    {
        var rows = (await db.Payments.ToListAsync()).OrderByDescending(x => x.CreatedAt).ToList();
        var orders = await db.Orders.Where(x => rows.Select(r => r.OrderId).Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var profiles = await db.ProviderProfiles.Where(x => orders.Values.Select(o => o.ProviderProfileId).Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var users = await db.Users.Where(x => profiles.Values.Select(p => p.UserId).Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var invoices = await db.Invoices.Where(x => rows.Select(r => r.Id).Contains(x.PaymentId)).ToDictionaryAsync(x => x.PaymentId);
        return rows.Select(r =>
        {
            orders.TryGetValue(r.OrderId, out var order);
            var profile = order is null ? null : profiles.GetValueOrDefault(order.ProviderProfileId);
            var user = profile is null ? null : users.GetValueOrDefault(profile.UserId);
            invoices.TryGetValue(r.Id, out var invoice);
            return new Dictionary<string, object?>
            {
                ["id"] = r.Id,
                ["created"] = r.CreatedAt,
                ["paid_at"] = r.PaidAt,
                ["order_id"] = r.OrderId,
                ["package"] = order?.PackageId,
                ["company"] = profile?.CompanyName,
                ["email"] = user?.Email,
                ["method"] = r.Method,
                ["method_name"] = r.Method,
                ["provider"] = r.Provider,
                ["mode"] = r.Mode,
                ["amount"] = r.Amount,
                ["reference"] = r.Reference,
                ["invoice_no"] = invoice?.Number,
                ["due"] = invoice?.Due,
                ["status"] = r.Status switch
                {
                    PaymentStatus.Paid => "bezahlt",
                    PaymentStatus.Pending => "ausstehend",
                    PaymentStatus.Cancelled => "abgebrochen",
                    PaymentStatus.Failed => "fehlgeschlagen",
                    PaymentStatus.Refunded => "erstattet",
                    _ => "offen"
                }
            };
        }).ToList();
    }
    if (tab == "reports")
        return (await db.Reports.ToListAsync()).OrderByDescending(x => x.CreatedAt).Select(r => new Dictionary<string, object?>
        {
            ["id"] = r.Id, ["created"] = r.CreatedAt, ["target"] = r.Target, ["reason"] = r.Reason, ["status"] = r.Status
        }).ToList();
    if (tab == "leads")
        return (await db.Leads.ToListAsync()).OrderByDescending(x => x.CreatedAt).Select(r => new Dictionary<string, object?>
        {
            ["id"] = r.Id, ["created"] = r.CreatedAt, ["kind"] = r.Kind, ["name"] = r.Name, ["company"] = r.Company,
            ["email"] = r.Email, ["payload"] = r.PayloadJson, ["status"] = r.Status
        }).ToList();
    if (tab == "subscribers")
        return (await db.Subscribers.ToListAsync()).OrderByDescending(x => x.CreatedAt).Select(r => new Dictionary<string, object?>
        {
            ["id"] = r.Id, ["email"] = r.Email, ["status"] = r.Status, ["created"] = r.CreatedAt, ["confirmed"] = r.ConfirmedAt
        }).ToList();
    if (tab == "assistant")
        return (await db.AssistantLogs.OrderByDescending(x => x.Day).Take(500).ToListAsync()).Select(r => new Dictionary<string, object?>
        {
            ["day"] = r.Day, ["q"] = r.Query, ["hits"] = r.Hits
        }).ToList();
    if (tab == "users")
        return (await db.Users.Include(x => x.Roles).ToListAsync()).OrderByDescending(x => x.CreatedAt).Take(500).Select(r => new Dictionary<string, object?>
        {
            ["id"] = r.Id, ["created"] = r.CreatedAt, ["email"] = r.Email, ["name"] = r.DisplayName,
            ["status"] = r.Status.ToString(), ["email_ok"] = r.EmailVerified, ["mfa"] = r.MfaEnabled,
            ["roles"] = string.Join(", ", r.Roles.Select(x => x.Role)), ["last_login"] = r.LastLoginAt
        }).ToList();
    if (tab == "audit")
        return (await db.AuditLogs.ToListAsync()).OrderByDescending(x => x.CreatedAt).Take(500).Select(r => new Dictionary<string, object?>
        {
            ["id"] = r.Id, ["created"] = r.CreatedAt, ["actor"] = r.ActorUserId, ["action"] = r.Action, ["target"] = r.Target, ["detail"] = r.Detail
        }).ToList();
    if (tab == "queue")
        return (await db.JobQueue.ToListAsync()).OrderByDescending(x => x.CreatedAt).Take(200).Select(r => new Dictionary<string, object?>
        {
            ["id"] = r.Id, ["created"] = r.CreatedAt, ["kind"] = r.Kind, ["status"] = r.Status, ["attempts"] = r.Attempts, ["error"] = r.Error
        }).ToList();
    return [];
}

static string ToCsv(List<Dictionary<string, object?>> rows)
{
    if (rows.Count == 0) return "";
    var headers = rows[0].Keys.ToList();
    var lines = new List<string> { string.Join(';', headers) };
    foreach (var row in rows)
        lines.Add(string.Join(';', headers.Select(h => Csv(row.GetValueOrDefault(h)))));
    return string.Join('\n', lines);
}

static string Csv(object? value)
{
    var text = value?.ToString() ?? "";
    return text.Contains(';') || text.Contains('"') || text.Contains('\n') ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
}

static OrderStatus ParseOrderStatus(string? status) => status switch
{
    "bestätigt" => OrderStatus.Confirmed,
    "bezahlt" => OrderStatus.Paid,
    "aktiv" => OrderStatus.Active,
    "storniert" => OrderStatus.Cancelled,
    "abgelaufen" => OrderStatus.Cancelled,
    _ => OrderStatus.New
};

static AccountStatus ParseProviderStatus(string? status) => status switch
{
    "email_offen" => AccountStatus.EmailOpen,
    "in_pruefung" => AccountStatus.InReview,
    "rueckfrage" => AccountStatus.Question,
    "verifiziert" => AccountStatus.Verified,
    "abgelehnt" => AccountStatus.Rejected,
    "gesperrt" => AccountStatus.Locked,
    _ => AccountStatus.InReview
};

static async Task<List<object>> LoadIngestItems(AppDbContext db, string? status, string? type, string? q, int take)
{
    var items = new List<object>();
    async Task Add<T>(IQueryable<T> set, string itemType) where T : CatalogEntry
    {
        if (!string.IsNullOrWhiteSpace(type) && type != itemType) return;
        var query = status?.ToLowerInvariant() switch
        {
            "published" => set.Where(x => x.Status == CatalogStatus.Published),
            "uncertain" => set.Where(x => x.Status == CatalogStatus.InReview),
            "unverified" => set.Where(x => x.Status == CatalogStatus.ImportedUnverified),
            "rejected" => set.Where(x => x.Status == CatalogStatus.Rejected),
            "archived" => set.Where(x => x.Status == CatalogStatus.Archived),
            "expired" => set.Where(x => x.Status == CatalogStatus.Expired),
            _ => set.Where(x => x.Status == CatalogStatus.ImportedUnverified || x.Status == CatalogStatus.InReview)
        };
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(x => x.Title.Contains(q) || x.Publisher.Contains(q));
        var rows = (await query.ToListAsync()).OrderByDescending(x => x.ImportedAt).Take(take).ToList();
        var ids = rows.Select(x => x.Id).ToList();
        var approvals = await db.Approvals.Where(x => ids.Contains(x.TargetId)).ToListAsync();
        foreach (var row in rows)
        {
            var approval = approvals.FirstOrDefault(x => x.TargetId == row.Id);
            items.Add(new
            {
                id = row.Id,
                type = itemType,
                title = row.Title,
                description = row.DescriptionDe,
                publisher = row.Publisher,
                location = row.Location,
                country = row.Country,
                published_at = row.PublishedOn?.ToString("yyyy-MM-dd"),
                valid_until = row.ValidUntil?.ToString("yyyy-MM-dd"),
                archive_reason = row.ArchiveReason,
                link_failures = row.LinkFailures,
                last_checked_at = row.LastCheckedAt,
                original_available = true,
                source_url = row.SourceUrl,
                source_name = row.SourceName,
                review_reasons = string.IsNullOrWhiteSpace(approval?.Reason) ? Array.Empty<string>() : approval!.Reason!.Split("; "),
                approval = row.Verified ? "manual" : approval is null ? null : "offen",
                featured = false
            });
        }
    }

    await Add(db.Jobs, "job");
    await Add(db.Trainings, "training");
    await Add(db.Software, "software");
    await Add(db.AiTools, "ai_tool");
    await Add(db.ServiceProviders, "service_provider");
    await Add(db.News, "news");
    await Add(db.Events, "community_event");
    return items.Take(take).ToList();
}

static async Task<CatalogEntry?> FindCatalog(AppDbContext db, Guid id)
    => (CatalogEntry?)await db.Jobs.FindAsync(id)
       ?? (CatalogEntry?)await db.Trainings.FindAsync(id)
       ?? (CatalogEntry?)await db.Software.FindAsync(id)
       ?? (CatalogEntry?)await db.AiTools.FindAsync(id)
       ?? (CatalogEntry?)await db.ServiceProviders.FindAsync(id)
       ?? (CatalogEntry?)await db.News.FindAsync(id)
       ?? await db.Events.FindAsync(id);

static async Task<object> PaymentDtoAsync(AppDbContext db, Payment payment, string token)
{
    var invoice = await db.Invoices.FirstOrDefaultAsync(x => x.PaymentId == payment.Id);
    return new
    {
        id = payment.Id,
        order_id = payment.OrderId,
        token,
        method = payment.Method,
        provider = payment.Provider,
        mode = payment.Mode,
        amount = payment.Amount,
        status = payment.Status switch
        {
            PaymentStatus.Paid => "bezahlt",
            PaymentStatus.Pending => "ausstehend",
            PaymentStatus.Cancelled => "abgebrochen",
            PaymentStatus.Failed => "fehlgeschlagen",
            PaymentStatus.Refunded => "erstattet",
            _ => "offen"
        },
        reference = payment.Reference,
        checkout_url = payment.CheckoutUrl,
        invoice = invoice is null ? null : new
        {
            number = invoice.Number,
            due = invoice.Due.ToString("yyyy-MM-dd"),
            url = $"/api/invoices/{payment.Id}.pdf?t={Uri.EscapeDataString(token)}"
        }
    };
}

static async Task<Payment?> FindStripePayment(AppDbContext db, Stripe.Checkout.Session session)
{
    if (Guid.TryParse(session.ClientReferenceId, out var paymentId))
        return await db.Payments.FindAsync(paymentId);
    if (!string.IsNullOrWhiteSpace(session.Id))
        return await db.Payments.FirstOrDefaultAsync(x => x.ExternalId == session.Id);
    return null;
}

static async Task FulfillStripeIfPaid(AppDbContext db, StripeCheckoutService stripe, Payment payment, Stripe.Checkout.Session? session = null)
{
    session ??= await stripe.GetSessionAsync(payment.ExternalId!);
    if (!string.Equals(session.PaymentStatus, "paid", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(session.PaymentStatus, "no_payment_required", StringComparison.OrdinalIgnoreCase))
        return;
    if (session.AmountTotal is { } cents)
    {
        var paid = Pricing.Money(cents / 100m);
        if (paid != Pricing.Money(payment.Amount) && session.AutomaticTax?.Enabled != true) return;
        if (session.AutomaticTax?.Enabled == true)
        {
            payment.Amount = paid;
            var orderForTax = await db.Orders.FindAsync(payment.OrderId);
            if (orderForTax is not null)
            {
                orderForTax.Gross = paid;
                orderForTax.Vat = Pricing.Money(paid - orderForTax.Net);
            }
        }
    }
    if (!string.IsNullOrWhiteSpace(session.Currency) && !session.Currency.Equals("eur", StringComparison.OrdinalIgnoreCase)) return;
    payment.Status = PaymentStatus.Paid;
    payment.PaidAt = DateTimeOffset.UtcNow;
    payment.ExternalCapture = session.PaymentIntentId ?? session.Id;
    var order = await db.Orders.FindAsync(payment.OrderId);
    if (order is not null) order.Status = OrderStatus.Paid;
    if (!await db.Invoices.AnyAsync(x => x.PaymentId == payment.Id) && order is not null)
    {
        var count = await db.Invoices.CountAsync() + 1;
        db.Invoices.Add(new Invoice
        {
            Number = $"ITAIHR-{DateTime.UtcNow:yyyy}-{count:D5}",
            OrderId = order.Id,
            PaymentId = payment.Id,
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            Due = DateOnly.FromDateTime(DateTime.UtcNow),
            Net = order.Net,
            VatRate = order.Net == 0 ? 0 : Pricing.Money(order.Vat / order.Net),
            Vat = order.Vat,
            Gross = order.Gross,
            ExternalId = session.InvoiceId
        });
    }
    await db.SaveChangesAsync();
}

static async Task CaptureIfPaid(AppDbContext db, PayPalCheckoutService paypal, Payment payment)
{
    var result = await paypal.GetAndCaptureAsync(payment.ExternalId!);
    if (!result.Paid) return;
    if (result.Amount is { } amount && Pricing.Money(amount) != Pricing.Money(payment.Amount)) return;
    if (!string.IsNullOrWhiteSpace(result.Currency) && !result.Currency.Equals("EUR", StringComparison.OrdinalIgnoreCase)) return;
    payment.Status = PaymentStatus.Paid;
    payment.PaidAt = DateTimeOffset.UtcNow;
    payment.ExternalCapture = result.CaptureId;
    var order = await db.Orders.FindAsync(payment.OrderId);
    if (order is not null) order.Status = OrderStatus.Paid;
    if (!await db.Invoices.AnyAsync(x => x.PaymentId == payment.Id) && order is not null)
    {
        var count = await db.Invoices.CountAsync() + 1;
        db.Invoices.Add(new Invoice
        {
            Number = $"ITAIHR-{DateTime.UtcNow:yyyy}-{count:D5}",
            OrderId = order.Id,
            PaymentId = payment.Id,
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            Due = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)),
            Net = order.Net,
            VatRate = order.Net == 0 ? 0 : Pricing.Money(order.Vat / order.Net),
            Vat = order.Vat,
            Gross = order.Gross
        });
    }
    await db.SaveChangesAsync();
}

static async Task NotifyPaidAsync(AppDbContext db, OpsNotify ops, Payment payment)
{
    var order = await db.Orders.FindAsync(payment.OrderId);
    var profile = order is null ? null : await db.ProviderProfiles.FindAsync(order.ProviderProfileId);
    var user = profile is null ? null : await db.Users.FindAsync(profile.UserId);
    var text = $"Zahlung: {payment.Id}\nBestellung: {payment.OrderId}\nAnbieter: {user?.Email}\nFirma: {profile?.CompanyName}\nBetrag: {payment.Amount:0.00} EUR\nZahlungsart: {payment.Method}\nStatus: bezahlt";
    if (!string.IsNullOrWhiteSpace(user?.Email))
        await ops.CustomerAsync(user.Email, "ITAIHR: Zahlung eingegangen", "Ihre Zahlung ist eingegangen.\n\n" + text);
    await ops.EventAsync("Kauf bezahlt", text);
}

static string? FindPayPalCustomId(JsonElement root)
{
    if (root.TryGetProperty("resource", out var resource))
    {
        if (resource.TryGetProperty("custom_id", out var custom)) return custom.GetString();
        if (resource.TryGetProperty("purchase_units", out var units) && units.GetArrayLength() > 0
            && units[0].TryGetProperty("custom_id", out var unitCustom))
            return unitCustom.GetString();
    }
    return null;
}

static async Task<AppUser?> RequireAdmin(HttpRequest req, AuthService auth)
    => await auth.ResolveAsync(SessionAuth.AdminToken(req), "admin");

static bool IsPublicWrite(string path)
    => path.Equals("/api/activity", StringComparison.OrdinalIgnoreCase)
       || path.Equals("/api/assistant/log", StringComparison.OrdinalIgnoreCase)
       || path.Equals("/api/lead", StringComparison.OrdinalIgnoreCase)
       || path.Equals("/api/report", StringComparison.OrdinalIgnoreCase)
       || path.Equals("/api/track", StringComparison.OrdinalIgnoreCase)
       || path.Equals("/api/click", StringComparison.OrdinalIgnoreCase)
       || path.Equals("/api/newsletter", StringComparison.OrdinalIgnoreCase);

static string? Clip(string? value, int max)
{
    if (string.IsNullOrEmpty(value)) return value;
    return value.Length <= max ? value : value[..max];
}

static object PublicUser(AppUser user) => new
{
    id = user.Id,
    email = user.Email,
    name = user.DisplayName,
    status = user.Status.ToString(),
    emailVerified = user.EmailVerified,
    roles = user.Roles.Select(r => r.Role)
};

static string ToLegacyStatus(AccountStatus status, bool emailVerified) => status switch
{
    AccountStatus.EmailOpen => "email_offen",
    AccountStatus.InReview => emailVerified ? "in_pruefung" : "email_offen",
    AccountStatus.Verified => "verifiziert",
    AccountStatus.Question => "rueckfrage",
    AccountStatus.Rejected => "abgelehnt",
    AccountStatus.Locked => "gesperrt",
    _ => "in_pruefung"
};

static async Task<Dictionary<string, JsonElement>> Read(HttpRequest req)
    => await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(req.Body) ?? [];

static string? Get(Dictionary<string, JsonElement> body, string key)
    => body.TryGetValue(key, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString() : null;

static async Task SeedPackagesAsync(AppDbContext db)
{
    if (await db.Packages.AnyAsync()) return;
    foreach (var (id, p) in Pricing.Packages)
        db.Packages.Add(new AdPackage { Id = id, NameDe = p.De, NameEn = p.En, PriceNet = p.Price, Areas = p.Areas, Kind = p.Kind });
    await db.SaveChangesAsync();
}

static async Task SeedAdminAsync(IServiceProvider sp)
{
    var db = sp.GetRequiredService<AppDbContext>();
    var passwords = sp.GetRequiredService<PasswordHasher>();
    var email = Environment.GetEnvironmentVariable("ADMIN_EMAIL");
    var password = Environment.GetEnvironmentVariable("ADMIN_PASSWORD");
    var development = string.Equals(Environment.GetEnvironmentVariable("APP_ENV"), "development", StringComparison.OrdinalIgnoreCase);
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || (!development && password.Length < 12))
        throw new InvalidOperationException("ADMIN_EMAIL und ADMIN_PASSWORD mit mindestens 12 Zeichen setzen.");
    if (await db.Users.AnyAsync(x => x.Email == email.ToLower()))
    {
        Console.WriteLine("Admin existiert bereits.");
        return;
    }
    var user = new AppUser
    {
        Email = email.Trim().ToLowerInvariant(),
        PasswordHash = passwords.Hash(password),
        DisplayName = "Administrator",
        Status = AccountStatus.Verified,
        EmailVerified = true
    };
    user.Roles.Add(new UserRole { Role = RoleNames.Administrator, User = user });
    user.Roles.Add(new UserRole { Role = RoleNames.User, User = user });
    db.Users.Add(user);
    await db.SaveChangesAsync();
    Console.WriteLine("Administrator angelegt. MFA muss vor dem ersten Login eingerichtet werden.");
}

static AppOptions BuildOptions(string contentRoot)
{
    var repo = FindRepoRoot(contentRoot);
    var env = Environment.GetEnvironmentVariable("APP_ENV") ?? "development";
    var provider = Environment.GetEnvironmentVariable("DATABASE_PROVIDER")
                   ?? (env.Equals("development", StringComparison.OrdinalIgnoreCase) ? "sqlite" : "npgsql");
    var sqlitePath = Environment.GetEnvironmentVariable("SQLITE_PATH") ?? Path.Combine(repo, "var", "dev", "itaihr.db");
    Directory.CreateDirectory(Path.GetDirectoryName(sqlitePath)!);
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
        PayPalClientId = Environment.GetEnvironmentVariable("PAYPAL_CLIENT_ID"),
        PayPalSecret = Environment.GetEnvironmentVariable("PAYPAL_SECRET"),
        PayPalEnv = Environment.GetEnvironmentVariable("PAYPAL_ENV") ?? "sandbox",
        PayPalWebhookId = Environment.GetEnvironmentVariable("PAYPAL_WEBHOOK_ID"),
        StripeSecretKey = Environment.GetEnvironmentVariable("STRIPE_SECRET_KEY"),
        StripePublishableKey = Environment.GetEnvironmentVariable("STRIPE_PUBLISHABLE_KEY"),
        StripeWebhookSecret = Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SECRET"),
        StripeTaxCode = Environment.GetEnvironmentVariable("STRIPE_TAX_CODE"),
        PaymentsLiveApproved = string.Equals(Environment.GetEnvironmentVariable("PAYMENTS_LIVE"), "approved", StringComparison.OrdinalIgnoreCase),
        LlmProvider = Environment.GetEnvironmentVariable("LLM_PROVIDER") ?? "none",
        LlmBaseUrl = Environment.GetEnvironmentVariable("LLM_BASE_URL"),
        LlmApiKey = Environment.GetEnvironmentVariable("LLM_API_KEY"),
        LlmModel = Environment.GetEnvironmentVariable("LLM_MODEL"),
        LlmMonthlyBudgetEur = decimal.TryParse(Environment.GetEnvironmentVariable("LLM_MONTHLY_BUDGET_EUR"), out var budget) ? budget : 0,
        LlmTimeoutSeconds = int.TryParse(Environment.GetEnvironmentVariable("LLM_TIMEOUT_SECONDS"), out var timeout) ? timeout : 20,
        FrontendRoot = Path.Combine(repo, "_src", "frontend"),
        CatalogRoot = Path.Combine(repo, "_src", "frontend"),
        MailDropPath = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MAIL_DROP_PATH"))
            ? Path.Combine(repo, "var", "dev", "mail")
            : Environment.GetEnvironmentVariable("MAIL_DROP_PATH")!,
        AuditKeyDirectory = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUDIT_KEY_DIR"))
            ? Path.Combine(repo, "var", "audit")
            : Environment.GetEnvironmentVariable("AUDIT_KEY_DIR")!,
        AuditUnlockMinutes = int.TryParse(Environment.GetEnvironmentVariable("AUDIT_UNLOCK_MINUTES"), out var auditMin) && auditMin > 0 ? auditMin : 15,
        LoginRateLimit = ReadLimit("LOGIN_RATE_LIMIT", 10),
        RequestRateLimit = ReadLimit("REQUEST_RATE_LIMIT", 120),
        PublicWriteRateLimit = ReadLimit("PUBLIC_WRITE_RATE_LIMIT", 30),
        PublicWriteBodyLimit = ReadLimit("PUBLIC_WRITE_BODY_LIMIT", 32_768)
    };
}

static int ReadLimit(string name, int fallback)
    => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) && value > 0 ? value : fallback;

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

static bool OriginAllowed(string origin, HttpRequest request, string publicBaseUrl)
{
    if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri)) return false;
    if (originUri.Scheme is not ("http" or "https")) return false;
    var originHost = originUri.Host;
    if (originHost.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || originHost.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
        || originHost.Equals("[::1]", StringComparison.OrdinalIgnoreCase)
        || originHost.Equals("::1", StringComparison.OrdinalIgnoreCase))
        return true;
    if (originHost.Equals(request.Host.Host, StringComparison.OrdinalIgnoreCase))
        return true;
    return Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var publicUri)
           && originHost.Equals(publicUri.Host, StringComparison.OrdinalIgnoreCase);
}

static string NormalizeKey(string value)
{
    try { Convert.FromBase64String(value); return value; }
    catch
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
        return Convert.ToBase64String(bytes);
    }
}

static void LoadDotEnv()
{
    var candidates = new[]
    {
        Path.Combine(Directory.GetCurrentDirectory(), ".env"),
        Path.Combine(FindRepoRoot(Directory.GetCurrentDirectory()), ".env")
    };
    foreach (var file in candidates.Distinct())
    {
        if (!File.Exists(file)) continue;
        foreach (var line in File.ReadAllLines(file))
        {
            var trim = line.Trim();
            if (trim.Length == 0 || trim.StartsWith('#') || !trim.Contains('=')) continue;
            var i = trim.IndexOf('=');
            var k = trim[..i].Trim();
            var val = trim[(i + 1)..].Trim();
            if (Environment.GetEnvironmentVariable(k) is null)
                Environment.SetEnvironmentVariable(k, val);
        }
    }
}

public partial class Program;
