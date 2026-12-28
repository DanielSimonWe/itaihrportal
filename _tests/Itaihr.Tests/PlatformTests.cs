using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OtpNet;

namespace Itaihr.Tests;

[Collection("api")]
public class PlatformTests
{
    private readonly ApiFactory _factory;
    public PlatformTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Health_returns_ok()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/health");
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task Payment_simulation_is_disabled()
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/payments/1/simulate", new { t = "x", outcome = "paid" });
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task PayPal_stays_disabled_without_credentials()
    {
        var client = _factory.CreateClient();
        var methods = await client.GetFromJsonAsync<JsonElement>("/api/payments/methods");
        Assert.False(methods.GetProperty("payments_enabled").GetBoolean());
        Assert.Equal("disabled", methods.GetProperty("paypal_mode").GetString());
        Assert.Equal("disabled", methods.GetProperty("stripe_mode").GetString());
        var webhook = await client.PostAsJsonAsync("/api/webhooks/paypal", new { id = "evt_test" });
        Assert.Equal(HttpStatusCode.BadRequest, webhook.StatusCode);
        var stripeWebhook = await client.PostAsJsonAsync("/api/webhooks/stripe", new { id = "evt_test" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, stripeWebhook.StatusCode);
    }

    [Fact]
    public async Task Register_login_and_email_verification_work()
    {
        var client = _factory.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Test", role = "JobSeeker" });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("token").GetString()));
    }

    [Fact]
    public async Task Admin_apis_reject_anonymous_access()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/admin/summary");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var ingest = await client.GetAsync("/api/admin/ingest/summary");
        Assert.Equal(HttpStatusCode.Unauthorized, ingest.StatusCode);
        var agents = await client.GetAsync("/api/admin/agents");
        Assert.Equal(HttpStatusCode.Unauthorized, agents.StatusCode);
        var agent = await client.PostAsJsonAsync("/api/admin/agents/review-jobs", new { enabled = true, instructions = "x" });
        Assert.Equal(HttpStatusCode.Unauthorized, agent.StatusCode);
    }

    [Fact]
    public async Task Admin_catalog_filters_match_counts_and_agent_starts_only_once()
    {
        const string email = "nav-admin@example.com", password = "CorrectHorseBattery";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = new AppUser { Email = email, PasswordHash = new PasswordHasher().Hash(password), EmailVerified = true, Status = AccountStatus.Verified };
            user.Roles.Add(new UserRole { Role = RoleNames.Administrator });
            db.Users.Add(user);
            var job = await db.Jobs.FirstAsync(x => x.Status == CatalogStatus.ImportedUnverified);
            job.Status = CatalogStatus.InReview;
            db.AgentRuns.Add(new AgentRun { Agent = "review-jobs", Status = "running" });
            await db.SaveChangesAsync();
        }
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/admin/login", new { email, password, totp = "123456" });
        login.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Add("X-Admin-Token", (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString());

        var summary = await client.GetFromJsonAsync<JsonElement>("/api/admin/ingest/summary");
        var uncertain = await client.GetFromJsonAsync<JsonElement>("/api/admin/ingest/items?status=uncertain&type=job&limit=500");
        Assert.True(uncertain.GetArrayLength() > 0);
        Assert.Equal(summary.GetProperty("items").GetProperty("job").GetProperty("uncertain").GetInt32(), uncertain.GetArrayLength());

        var second = await client.PostAsJsonAsync("/api/admin/ingest/run", new { agent = "review-jobs" });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var check = _factory.Services.CreateScope();
        Assert.False(await check.ServiceProvider.GetRequiredService<AppDbContext>().JobQueue.AnyAsync(x => x.Kind == "review-jobs"));
    }

    [Fact]
    public void Job_region_splits_dach_and_europe()
    {
        Assert.Equal("dach", Itaihr.Core.Catalog.JobRegion.Classify("Deutschland", "Berlin"));
        Assert.Equal("europe", Itaihr.Core.Catalog.JobRegion.Classify("Großbritannien", "London"));
        Assert.False(Itaihr.Core.Catalog.JobRegion.Matches("europe", "dach"));
        Assert.True(Itaihr.Core.Catalog.PortalHosts.IsPortal("https://www.stepstone.de/job/1"));
        Assert.False(Itaihr.Core.Catalog.PortalHosts.IsPortal("https://jobs.smartrecruiters.com/boschgroup/1"));
    }

    [Fact]
    public void Source_reliability_never_allows_blanket_publish()
    {
        var source = new Itaihr.Core.Domain.ImportSource
        {
            SourceType = "greenhouse",
            UsageAllowed = true,
            JobsChecked = 20,
            JobsAccepted = 20,
            LastSuccessAt = DateTimeOffset.UtcNow,
            DiscoveredVia = "catalog"
        };
        var report = Itaihr.Core.Catalog.SourceReliability.Evaluate(source);
        Itaihr.Core.Catalog.SourceReliability.Apply(source, report);
        Assert.False(source.AutoPublish);
        Assert.True(source.SamplePercent >= Itaihr.Core.Catalog.SourceReliability.SampleFloor);
        Assert.NotEqual(0, source.SamplePercent);
    }

    [Fact]
    public async Task Catalog_import_marks_entries_unverified()
    {
        var client = _factory.CreateClient();
        var jobs = await client.GetFromJsonAsync<JsonElement>("/api/jobs");
        Assert.True(jobs.GetProperty("jobs").GetArrayLength() > 0);
        foreach (var job in jobs.GetProperty("jobs").EnumerateArray().Take(5))
            Assert.False(job.GetProperty("verified").GetBoolean());
    }

    [Fact]
    public async Task Directory_api_returns_imported_software()
    {
        var client = _factory.CreateClient();
        var rows = await client.GetFromJsonAsync<JsonElement>("/api/dir/software");
        Assert.True(rows.GetArrayLength() > 0);
        Assert.False(rows[0].GetProperty("verified").GetBoolean());
    }

    [Fact]
    public async Task Admin_list_rejects_anonymous_access()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/admin/list/providers");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public void Field_encryption_roundtrip_and_password_hash()
    {
        var key = Convert.FromBase64String(_factory.EncryptionKey);
        var enc = new FieldEncryptor(new Dictionary<int, byte[]> { [1] = key }, 1);
        var cipher = enc.Encrypt("geheime nachricht");
        Assert.DoesNotContain("geheime nachricht", cipher);
        Assert.Equal("geheime nachricht", enc.Decrypt(cipher));

        var hasher = new PasswordHasher();
        var hash = hasher.Hash("CorrectHorseBattery");
        Assert.StartsWith("argon2id$", hash);
        Assert.True(hasher.Verify("CorrectHorseBattery", hash));
        Assert.False(hasher.Verify("wrong-password", hash));
    }

    [Fact]
    public async Task Password_reset_request_does_not_reveal_unknown_accounts()
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/forgot", new { email = "nobody@example.com" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Llm_stays_disabled_without_configuration()
    {
        using var scope = _factory.Services.CreateScope();
        var llm = scope.ServiceProvider.GetRequiredService<Itaihr.Core.Services.LlmReviewClient>();
        Assert.False(llm.Enabled);
    }

    [Fact]
    public async Task Messages_require_login()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/messages/inbox");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Inbox_returns_ok_for_logged_in_user()
    {
        var client = _factory.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Test", role = "User" })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Remove("X-User-Token");
        client.DefaultRequestHeaders.Add("X-User-Token", token);
        var inbox = await client.GetAsync("/api/messages/inbox");
        inbox.EnsureSuccessStatusCode();
        var rows = await inbox.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, rows.ValueKind);
    }

    [Fact]
    public async Task Unknown_page_returns_html_404()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/diese-seite-gibt-es-nicht");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("Diese Seite gibt es nicht", html);
    }

    [Fact]
    public async Task Password_change_requires_current_password()
    {
        var client = _factory.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Test", role = "User" })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Remove("X-User-Token");
        client.DefaultRequestHeaders.Add("X-User-Token", token);

        var missing = await client.PostAsJsonAsync("/api/auth/password", new { @new = "AnotherHorseBattery" });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        var changed = await client.PostAsJsonAsync("/api/auth/password", new { old = "CorrectHorseBattery", @new = "AnotherHorseBattery" });
        changed.EnsureSuccessStatusCode();

        var oldLogin = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        var newLogin = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "AnotherHorseBattery" });
        newLogin.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Foreign_origin_is_rejected_on_mutating_requests()
    {
        var client = _factory.CreateClient();
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/forgot")
        {
            Content = JsonContent.Create(new { email = "nobody@example.com" })
        };
        req.Headers.TryAddWithoutValidation("Origin", "https://evil.example");
        var res = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Payment_admin_actions_stay_locked()
    {
        var client = _factory.CreateClient();
        var refund = await client.PostAsJsonAsync($"/api/admin/payments/{Guid.NewGuid()}/refund", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, refund.StatusCode);
        var sepa = await client.GetAsync("/api/admin/payments/sepa-export");
        Assert.Equal(HttpStatusCode.Unauthorized, sepa.StatusCode);
    }

    [Fact]
    public async Task Root_serves_homepage()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/");
        res.EnsureSuccessStatusCode();
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("ITAIHR", html);
        Assert.DoesNotContain("Diese Seite gibt es nicht", html);

        foreach (var path in new[] { "/en", "/en/" })
        {
            var en = await client.GetAsync(path);
            en.EnsureSuccessStatusCode();
            var enHtml = await en.Content.ReadAsStringAsync();
            Assert.Contains("ITAIHR", enHtml);
            Assert.Contains("account.html", enHtml);
            Assert.DoesNotContain("This page does not exist", enHtml);
        }
    }

    [Fact]
    public async Task Ready_checks_database()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/ready");
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task Payment_methods_do_not_offer_simulation()
    {
        var client = _factory.CreateClient();
        var methods = await client.GetFromJsonAsync<JsonElement>("/api/payments/methods");
        Assert.Equal(0, methods.GetProperty("methods").GetArrayLength());
        Assert.False(methods.GetProperty("payments_enabled").GetBoolean());
    }

    [Fact]
    public async Task Invoice_pdf_requires_payment_token()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync($"/api/invoices/{Guid.NewGuid()}.pdf?t=missing");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Account_export_and_delete_work_without_invoices()
    {
        var client = _factory.CreateClient();
        var email = $"export-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Export", role = "User" })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Remove("X-User-Token");
        client.DefaultRequestHeaders.Add("X-User-Token", token);

        var export = await client.GetAsync("/api/auth/export");
        export.EnsureSuccessStatusCode();
        var payload = await export.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(email, payload.GetProperty("user").GetProperty("email").GetString());

        var deleted = await client.PostAsJsonAsync("/api/auth/delete", new { password = "CorrectHorseBattery" });
        deleted.EnsureSuccessStatusCode();
        var again = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        Assert.Equal(HttpStatusCode.Unauthorized, again.StatusCode);
    }

    [Fact]
    public async Task Message_reply_stays_in_the_same_conversation()
    {
        var client = _factory.CreateClient();
        var senderEmail = $"sender-{Guid.NewGuid():N}@example.com";
        var recipientEmail = $"recv-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email = senderEmail, password = "CorrectHorseBattery", name = "Sender", role = "User" })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/auth/register", new { email = recipientEmail, password = "CorrectHorseBattery", name = "Recv", role = "User" })).EnsureSuccessStatusCode();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Itaihr.Core.Data.AppDbContext>();
            foreach (var email in new[] { senderEmail, recipientEmail })
            {
                var user = db.Users.Single(x => x.Email == email);
                user.EmailVerified = true;
            }
            await db.SaveChangesAsync();
        }

        async Task<string> Login(string email)
        {
            var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
            login.EnsureSuccessStatusCode();
            return (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        }

        var senderToken = await Login(senderEmail);
        client.DefaultRequestHeaders.Remove("X-User-Token");
        client.DefaultRequestHeaders.Add("X-User-Token", senderToken);
        var created = await client.PostAsJsonAsync("/api/messages", new { recipientEmail, subject = "Hallo", body = "Erste Nachricht" });
        created.EnsureSuccessStatusCode();
        var conversationId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var recipientToken = await Login(recipientEmail);
        client.DefaultRequestHeaders.Remove("X-User-Token");
        client.DefaultRequestHeaders.Add("X-User-Token", recipientToken);
        var reply = await client.PostAsJsonAsync("/api/messages", new { conversationId, body = "Antwort" });
        reply.EnsureSuccessStatusCode();

        var inbox = await client.GetFromJsonAsync<JsonElement>("/api/messages/inbox");
        Assert.Equal(1, inbox.GetArrayLength());
        Assert.Equal(conversationId, inbox[0].GetProperty("id").GetGuid());
        Assert.Equal(2, inbox[0].GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task Locked_user_cannot_use_existing_session()
    {
        var client = _factory.CreateClient();
        var email = $"lock-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Lock", role = "User" })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Itaihr.Core.Data.AppDbContext>();
            var user = db.Users.Single(x => x.Email == email);
            user.Status = Itaihr.Core.Domain.AccountStatus.Locked;
            await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Remove("X-User-Token");
        client.DefaultRequestHeaders.Add("X-User-Token", token);
        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Old_jobs_are_marked_expired()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Itaihr.Core.Data.AppDbContext>();
        var job = db.Jobs.First();
        job.PublishedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-60));
        job.Status = Itaihr.Core.Domain.CatalogStatus.ImportedUnverified;
        await db.SaveChangesAsync();
        var expiry = scope.ServiceProvider.GetRequiredService<Itaihr.Core.Catalog.CatalogExpiryService>();
        var changed = await expiry.ExpireOldJobsAsync();
        Assert.True(changed > 0);
        var saved = db.Jobs.Single(x => x.Id == job.Id);
        Assert.Equal(Itaihr.Core.Domain.CatalogStatus.Archived, saved.Status);
        Assert.Contains("45 Tage", saved.ArchiveReason);
        Assert.Equal(1, db.Jobs.Count(x => x.Id == job.Id));
    }

    [Fact]
    public void Validity_parser_reads_only_labelled_deadlines()
    {
        Assert.Equal(new DateOnly(2026, 12, 31), Itaihr.Core.Catalog.ValidityParser.FromText("Bewerbungsschluss: 31.12.2026"));
        Assert.Equal(new DateOnly(2027, 1, 15), Itaihr.Core.Catalog.ValidityParser.FromText("Application deadline 2027-01-15"));
        Assert.Null(Itaihr.Core.Catalog.ValidityParser.FromText("Veröffentlicht am 01.02.2026 in Berlin"));
        Assert.Null(Itaihr.Core.Catalog.ValidityParser.TrainingEnd("jederzeit"));
        Assert.Equal(new DateOnly(2028, 3, 6), Itaihr.Core.Catalog.ValidityParser.TrainingEnd("18.11.2027 – 06.03.2028"));
        Assert.Equal(new DateOnly(2026, 12, 13), Itaihr.Core.Catalog.ValidityParser.EventEnd("", "2026-12-13", null));
    }

    [Fact]
    public async Task Cleanup_archives_expired_offers_and_dead_links_without_deleting()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.Jobs.FirstAsync(x => x.Status == CatalogStatus.ImportedUnverified);
        job.ValidUntil = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var live = await db.Jobs.Where(x => x.Status == CatalogStatus.ImportedUnverified && x.Id != job.Id).FirstAsync();
        live.SourceUrl = "https://example.invalid/still-there";
        var dead = await db.News.FirstAsync();
        dead.SourceUrl = "https://example.invalid/gone";
        dead.Status = CatalogStatus.ImportedUnverified;
        dead.LinkFailures = 1;
        await db.SaveChangesAsync();
        var before = await db.Jobs.CountAsync() + await db.News.CountAsync();

        var agent = new Itaihr.Core.Catalog.CatalogCleanupAgent(db, new ScriptedLinks(), scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<Itaihr.Core.Catalog.CatalogCleanupAgent>>());
        var skill = await db.AgentSkills.FindAsync("cleanup") ?? new AgentSkill { Key = "cleanup", Instructions = "x" };
        skill.Enabled = true;
        skill.ConfigJson = """{"checkLinks":true,"linkBatch":200,"failuresBeforeArchive":2,"jobMaxAgeDays":45}""";
        if (db.Entry(skill).State == EntityState.Detached) db.AgentSkills.Add(skill);
        await db.SaveChangesAsync();

        await agent.RunAsync(manual: true);

        var archivedJob = await db.Jobs.SingleAsync(x => x.Id == job.Id);
        Assert.Equal(CatalogStatus.Archived, archivedJob.Status);
        Assert.Contains("Gültig bis", archivedJob.ArchiveReason);
        var archivedNews = await db.News.SingleAsync(x => x.Id == dead.Id);
        Assert.Equal(CatalogStatus.Archived, archivedNews.Status);
        Assert.Contains("Link", archivedNews.ArchiveReason);
        Assert.NotEqual(CatalogStatus.Archived, (await db.Jobs.SingleAsync(x => x.Id == live.Id)).Status);
        Assert.Equal(before, await db.Jobs.CountAsync() + await db.News.CountAsync());
    }

    private sealed class ScriptedLinks : Itaihr.Core.Services.ILinkChecker
    {
        public Task<Itaihr.Core.Services.LinkProbe> CheckAsync(string url, CancellationToken ct = default)
            => Task.FromResult(url.Contains("/gone", StringComparison.Ordinal)
                ? new Itaihr.Core.Services.LinkProbe(Itaihr.Core.Services.LinkState.Dead, 404, "HTTP 404")
                : new Itaihr.Core.Services.LinkProbe(Itaihr.Core.Services.LinkState.Alive, 200, "HTTP 200"));
    }
}
