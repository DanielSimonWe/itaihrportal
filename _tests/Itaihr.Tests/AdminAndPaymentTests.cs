using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Itaihr.Tests;

[Collection("api")]
public class AdminAndPaymentTests
{
    private readonly ApiFactory _factory;
    public AdminAndPaymentTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Admin_can_open_the_lists_used_by_the_menu()
    {
        var client = await _factory.AdminClientAsync();
        foreach (var tab in new[] { "providers", "orders", "payments", "leads", "reports", "users", "subscribers", "audit", "assistant" })
        {
            var res = await client.GetAsync("/api/admin/list/" + tab);
            Assert.True(res.IsSuccessStatusCode, tab + " -> " + (int)res.StatusCode);
            var rows = await res.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(JsonValueKind.Array, rows.ValueKind);
        }
        (await client.GetAsync("/api/admin/queue")).EnsureSuccessStatusCode();
        (await client.GetAsync("/api/admin/ingest/sources")).EnsureSuccessStatusCode();
        var csv = await client.GetAsync("/api/admin/export/leads");
        csv.EnsureSuccessStatusCode();
        Assert.Contains("text/csv", csv.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Admin_agents_include_cleanup_and_can_be_saved()
    {
        var client = await _factory.AdminClientAsync();
        var agents = await client.GetFromJsonAsync<JsonElement>("/api/admin/agents");
        var keys = agents.GetProperty("agents").EnumerateArray().Select(x => x.GetProperty("key").GetString()).ToArray();
        Assert.Contains("search-dach", keys);
        Assert.Contains("search-europe", keys);
        Assert.Contains("review-jobs", keys);
        Assert.Contains("cleanup", keys);

        var save = await client.PostAsJsonAsync("/api/admin/agents/cleanup", new { enabled = true, config = new { checkLinks = true, linkBatch = 80, failuresBeforeArchive = 2, jobMaxAgeDays = 45 } });
        save.EnsureSuccessStatusCode();
        var one = await client.GetFromJsonAsync<JsonElement>("/api/admin/agents/cleanup");
        Assert.True(one.GetProperty("enabled").GetBoolean());
        Assert.Contains("linkBatch", one.GetProperty("config").GetString());
    }

    [Fact]
    public async Task Archiving_keeps_the_row_and_hides_it_from_the_public_list()
    {
        var job = new JobPosting
        {
            SourceUrl = "https://example.invalid/archive-" + Guid.NewGuid().ToString("N"),
            Title = "HR Stelle zum Archivieren",
            Publisher = "Test",
            Status = CatalogStatus.ImportedUnverified,
            PublishedOn = DateOnly.FromDateTime(DateTime.UtcNow)
        };
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Jobs.Add(job);
            await db.SaveChangesAsync();
        }

        var admin = await _factory.AdminClientAsync();
        var patch = await admin.PatchAsJsonAsync("/api/admin/ingest/items/" + job.Id, new { action = "remove", note = "Testarchiv" });
        patch.EnsureSuccessStatusCode();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var saved = await db.Jobs.SingleAsync(x => x.Id == job.Id);
            Assert.Equal(CatalogStatus.Archived, saved.Status);
        }

        var archived = await admin.GetFromJsonAsync<JsonElement>("/api/admin/ingest/items?status=archived&type=job&limit=500");
        Assert.Contains(archived.EnumerateArray(), x => x.GetProperty("id").GetGuid() == job.Id);
        var publicJobs = await _factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/jobs");
        Assert.DoesNotContain(job.SourceUrl, publicJobs.GetProperty("jobs").EnumerateArray().Select(x => x.GetProperty("u").GetString()));
    }

    [Fact]
    public async Task Payment_locks_hold_even_for_an_administrator()
    {
        var client = await _factory.AdminClientAsync();
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PatchAsJsonAsync("/api/admin/payments/" + id, new { status = "paid" })).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync($"/api/admin/payments/{id}/refund", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/admin/payments/sepa-export")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync("/api/admin/payments/camt", new { })).StatusCode);
    }

    [Fact]
    public async Task Orders_need_a_verified_provider_and_payments_stay_off()
    {
        var client = _factory.CreateClient();
        var order = await client.PostAsJsonAsync("/api/order", new { package = "premium_1", months = 3 });
        Assert.Equal(HttpStatusCode.Unauthorized, order.StatusCode);
        var methods = await client.GetFromJsonAsync<JsonElement>("/api/payments/methods");
        Assert.False(methods.GetProperty("payments_enabled").GetBoolean());
        Assert.Equal(0, methods.GetProperty("methods").GetArrayLength());
        var simulate = await client.PostAsJsonAsync($"/api/payments/{Guid.NewGuid()}/simulate", new { outcome = "paid" });
        Assert.Equal(HttpStatusCode.NotFound, simulate.StatusCode);
    }

    [Fact]
    public async Task Lead_status_can_be_changed_by_admin()
    {
        var client = _factory.CreateClient();
        var email = $"status-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/lead", new { email, name = "Status", kind = "kontakt" })).EnsureSuccessStatusCode();
        Guid id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            id = (await db.Leads.SingleAsync(x => x.Email == email)).Id;
        }
        var admin = await _factory.AdminClientAsync();
        var patch = await admin.PatchAsJsonAsync("/api/admin/leads/" + id, new { status = "erledigt" });
        patch.EnsureSuccessStatusCode();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal("erledigt", (await db.Leads.SingleAsync(x => x.Id == id)).Status);
        }
    }

    [Fact]
    public async Task Admin_summary_and_catalog_tabs_answer()
    {
        var client = await _factory.AdminClientAsync();
        var summary = await client.GetFromJsonAsync<JsonElement>("/api/admin/summary");
        Assert.True(summary.GetProperty("counts").GetProperty("jobs").GetInt32() > 0);
        Assert.False(summary.GetProperty("mail").GetBoolean());
        foreach (var status in new[] { "uncertain", "unverified", "published", "rejected", "archived" })
        {
            var res = await client.GetAsync("/api/admin/ingest/items?status=" + status + "&type=job&limit=20");
            res.EnsureSuccessStatusCode();
            Assert.Equal(JsonValueKind.Array, (await res.Content.ReadFromJsonAsync<JsonElement>()).ValueKind);
        }
        (await client.GetAsync("/api/admin/agents/search-dach")).EnsureSuccessStatusCode();
        (await client.GetAsync("/api/admin/agents/search-europe")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Rejecting_a_job_keeps_the_row_and_hides_it()
    {
        var job = new JobPosting
        {
            SourceUrl = "https://example.invalid/reject-" + Guid.NewGuid().ToString("N"),
            Title = "HR Stelle zum Ablehnen",
            Publisher = "Test",
            Status = CatalogStatus.ImportedUnverified,
            PublishedOn = DateOnly.FromDateTime(DateTime.UtcNow)
        };
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Jobs.Add(job);
            await db.SaveChangesAsync();
        }

        var admin = await _factory.AdminClientAsync();
        (await admin.PatchAsJsonAsync("/api/admin/ingest/items/" + job.Id, new { action = "reject", note = "Testablehnung" })).EnsureSuccessStatusCode();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(CatalogStatus.Rejected, (await db.Jobs.SingleAsync(x => x.Id == job.Id)).Status);
        }
        var publicJobs = await _factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/jobs");
        Assert.DoesNotContain(job.SourceUrl, publicJobs.GetProperty("jobs").EnumerateArray().Select(x => x.GetProperty("u").GetString()));
    }

    [Fact]
    public async Task Source_patch_cannot_turn_on_automatic_publishing()
    {
        Guid id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var source = await db.ImportSources.FirstOrDefaultAsync();
            if (source is null)
            {
                source = new ImportSource { Name = "Testquelle", SourceType = "greenhouse", AutoPublish = false };
                db.ImportSources.Add(source);
            }
            else source.AutoPublish = false;
            await db.SaveChangesAsync();
            id = source.Id;
        }
        var admin = await _factory.AdminClientAsync();
        (await admin.PatchAsJsonAsync("/api/admin/ingest/sources/" + id, new { enabled = true, trusted = true })).EnsureSuccessStatusCode();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False((await db.ImportSources.SingleAsync(x => x.Id == id)).AutoPublish);
        }
    }

    [Fact]
    public async Task Admin_can_lock_a_user_and_the_session_stops()
    {
        var (userClient, email, _) = await _factory.UserClientAsync("Sperre");
        Guid id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            id = (await db.Users.SingleAsync(x => x.Email == email)).Id;
        }
        var admin = await _factory.AdminClientAsync();
        (await admin.PatchAsJsonAsync("/api/admin/users/" + id, new { status = "gesperrt" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await userClient.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Payment_lookup_without_a_token_stays_closed()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/payments/{Guid.NewGuid()}?t=fehlt")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/payments/{Guid.NewGuid()}/retry", new { t = "fehlt" })).StatusCode);
        var methods = await client.GetFromJsonAsync<JsonElement>("/api/payments/methods");
        Assert.Equal(0.19m, methods.GetProperty("vat_rate").GetDecimal());
        Assert.False(methods.GetProperty("bank_sample").GetBoolean());
    }
}
