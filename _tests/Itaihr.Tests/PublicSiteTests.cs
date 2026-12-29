using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Itaihr.Tests;

[Collection("api")]
public class PublicSiteTests
{
    private readonly ApiFactory _factory;
    public PublicSiteTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Every_public_page_is_served()
    {
        var client = _factory.CreateClient();
        var root = Path.Combine(ApiFactory.RepoRoot(), "_src", "frontend");
        var pages = Directory.GetFiles(root, "*.html", SearchOption.AllDirectories);
        Assert.True(pages.Length >= 40);
        foreach (var file in pages)
        {
            var path = "/" + Path.GetRelativePath(root, file).Replace('\\', '/');
            var res = await client.GetAsync(path);
            Assert.True(res.StatusCode == HttpStatusCode.OK, path + " -> " + (int)res.StatusCode);
            var html = await res.Content.ReadAsStringAsync();
            Assert.Contains("<html", html, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Admin_page_is_separate_from_the_public_site()
    {
        var client = _factory.CreateClient();
        var html = await client.GetStringAsync("/admin.html");
        Assert.Contains("admin-pages.js", html);
        Assert.Contains("admin.css", html);
        Assert.DoesNotContain("style.css", html);
        Assert.DoesNotContain("consent.js", html);
    }

    [Fact]
    public async Task Security_headers_are_set()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/health");
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
        var csp = res.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.Contains("script-src 'self'", csp);
        Assert.Contains("base-uri 'self'", csp);
        Assert.Contains("form-action 'self'", csp);
        Assert.DoesNotContain("script-src 'self' 'unsafe-inline'", csp);
        Assert.Equal("noindex, nofollow", res.Headers.GetValues("X-Robots-Tag").Single());
    }

    [Fact]
    public async Task Public_jobs_hide_archived_expired_and_uncertain_entries()
    {
        var hidden = new JobPosting
        {
            SourceUrl = "https://example.invalid/hidden-" + Guid.NewGuid().ToString("N"),
            Title = "HR Teststelle verborgen",
            Publisher = "Test",
            Status = CatalogStatus.Archived,
            PublishedOn = DateOnly.FromDateTime(DateTime.UtcNow)
        };
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Jobs.Add(hidden);
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var jobs = await client.GetFromJsonAsync<JsonElement>("/api/jobs");
        Assert.DoesNotContain(hidden.SourceUrl, jobs.GetProperty("jobs").EnumerateArray().Select(x => x.GetProperty("u").GetString()));
        foreach (var job in jobs.GetProperty("jobs").EnumerateArray().Take(8))
            Assert.False(job.GetProperty("verified").GetBoolean());

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Jobs.Remove(hidden);
            await db.SaveChangesAsync();
        }
    }

    [Theory]
    [InlineData("trainings")]
    [InlineData("software")]
    [InlineData("ai")]
    [InlineData("providers")]
    [InlineData("news")]
    [InlineData("events")]
    public async Task Directory_kinds_return_unverified_rows(string kind)
    {
        var client = _factory.CreateClient();
        var rows = await client.GetFromJsonAsync<JsonElement>("/api/dir/" + kind);
        Assert.Equal(JsonValueKind.Array, rows.ValueKind);
        if (kind != "events") Assert.True(rows.GetArrayLength() > 0);
        if (rows.GetArrayLength() > 0) Assert.False(rows[0].GetProperty("verified").GetBoolean());
    }

    [Fact]
    public async Task English_directory_answers()
    {
        var client = _factory.CreateClient();
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/dir/software?lang=en");
        var res = await client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var rows = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(rows.GetArrayLength() > 0);
    }

    [Fact]
    public async Task Contact_and_report_are_accepted_and_bad_email_is_rejected()
    {
        var client = _factory.CreateClient();
        var bad = await client.PostAsJsonAsync("/api/lead", new { email = "keine-mail", name = "Test" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var lead = await client.PostAsJsonAsync("/api/lead", new { email = $"lead-{Guid.NewGuid():N}@example.com", name = "Test", kind = "kontakt" });
        lead.EnsureSuccessStatusCode();
        var report = await client.PostAsJsonAsync("/api/report", new { target = "stelle", reason = "Link tot" });
        report.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Newsletter_signup_writes_a_local_mail_and_confirm_works()
    {
        var client = _factory.CreateClient();
        var email = $"news-{Guid.NewGuid():N}@example.com";
        var bad = await client.PostAsJsonAsync("/api/newsletter", new { email = "x" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var signup = await client.PostAsJsonAsync("/api/newsletter", new { email });
        signup.EnsureSuccessStatusCode();
        var body = await signup.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("ok").GetBoolean());
        var mail = _factory.ReadMailTo(email);
        Assert.False(string.IsNullOrWhiteSpace(mail));
        var token = System.Text.RegularExpressions.Regex.Match(mail!, @"bestaetigen=([A-Za-z0-9_\-]+)").Groups[1].Value;
        Assert.False(string.IsNullOrWhiteSpace(token));
        (await client.GetAsync("/api/newsletter/confirm?token=" + Uri.EscapeDataString(token))).EnsureSuccessStatusCode();
        (await client.GetAsync("/api/newsletter/unsubscribe?token=" + Uri.EscapeDataString(token))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/newsletter/confirm?token=fehlt")).StatusCode);
    }

    [Fact]
    public async Task Directory_overview_and_unknown_kind_answer()
    {
        var client = _factory.CreateClient();
        var overview = await client.GetFromJsonAsync<JsonElement>("/api/dir");
        Assert.True(overview.GetProperty("counts").GetProperty("jobs").GetInt32() > 0);
        Assert.True(overview.GetProperty("counts").GetProperty("software").GetInt32() > 0);
        var unknown = await client.GetFromJsonAsync<JsonElement>("/api/dir/unbekannt");
        Assert.Equal(0, unknown.GetArrayLength());
        var sponsored = await client.GetFromJsonAsync<JsonElement>("/api/sponsored");
        Assert.Equal(0, sponsored.GetProperty("listing").GetArrayLength());
        var english = await client.GetFromJsonAsync<JsonElement>("/api/jobs?lang=en");
        Assert.True(english.GetProperty("jobs").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Public_assets_and_homepage_headers_are_served()
    {
        var client = _factory.CreateClient();
        foreach (var path in new[] { "/style.css", "/admin.css", "/admin.js", "/admin-pages.js", "/config.js", "/speculation.json", "/data/pricing.js" })
            (await client.GetAsync(path)).EnsureSuccessStatusCode();
        var home = await client.GetAsync("/");
        home.EnsureSuccessStatusCode();
        Assert.Equal("nosniff", home.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("frame-ancestors 'none'", home.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("no-store", string.Join(",", home.Headers.GetValues("Cache-Control")));
    }

    [Fact]
    public async Task Hidden_catalog_states_stay_out_of_public_lists()
    {
        var stamp = Guid.NewGuid().ToString("N");
        var rows = new[]
        {
            HiddenJob("review-" + stamp, CatalogStatus.InReview),
            HiddenJob("reject-" + stamp, CatalogStatus.Rejected),
            HiddenJob("expired-" + stamp, CatalogStatus.Expired)
        };
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Jobs.AddRange(rows);
            await db.SaveChangesAsync();
        }

        var jobs = await _factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/jobs");
        var urls = jobs.GetProperty("jobs").EnumerateArray().Select(x => x.GetProperty("u").GetString()).ToHashSet();
        foreach (var row in rows) Assert.DoesNotContain(row.SourceUrl, urls);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Jobs.RemoveRange(rows);
            await db.SaveChangesAsync();
        }
    }

    private static JobPosting HiddenJob(string key, CatalogStatus status) => new()
    {
        SourceUrl = "https://example.invalid/" + key,
        Title = "HR Teststelle " + key,
        Publisher = "Test",
        Status = status,
        PublishedOn = DateOnly.FromDateTime(DateTime.UtcNow)
    };

    [Fact]
    public async Task Tracking_endpoints_accept_visits()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/track", new { section = "jobs" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/click", new { target = "https://example.com" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/assistant/log", new { q = "hr software", hits = 2 })).StatusCode);
        var stats = await client.GetFromJsonAsync<JsonElement>("/api/stats/public");
        Assert.True(stats.GetProperty("pageviews_30d").GetInt32() >= 1);
    }
}
