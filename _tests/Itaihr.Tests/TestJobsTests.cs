using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Itaihr.Core;
using Itaihr.Core.Catalog;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Itaihr.Tests;

[Collection("api")]
public class TestJobsTests
{
    private readonly ApiFactory _factory;
    public TestJobsTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Applications_are_rejected_for_real_jobs_and_accepted_only_for_testjobs()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var options = scope.ServiceProvider.GetRequiredService<AppOptions>();
            await TestJobsCatalog.SeedAsync(db, options, new PasswordHasher(), Path.Combine(Path.GetTempPath(), $"testjobs-{Guid.NewGuid():N}.txt"));
            if (!await db.Jobs.AnyAsync(x => x.Publisher != TestJobsCatalog.CompanyName))
            {
                db.Jobs.Add(new JobPosting
                {
                    SourceUrl = "https://example.com/real-job-" + Guid.NewGuid().ToString("N"),
                    Title = "Echte Vergleichsstelle",
                    Publisher = "Beispiel AG",
                    Status = CatalogStatus.Published,
                    Verified = false,
                    SourceName = "import"
                });
                await db.SaveChangesAsync();
            }
        }

        var client = _factory.CreateClient();
        var listed = await client.GetFromJsonAsync<JsonElement>("/api/testjobs");
        Assert.Equal("TESTJOBS", listed.GetProperty("company").GetString());
        Assert.True(listed.GetProperty("jobs").GetArrayLength() >= 5);
        var testId = listed.GetProperty("jobs")[0].GetProperty("id").GetGuid();

        Guid realId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            realId = await db.Jobs.Where(x => x.Publisher != TestJobsCatalog.CompanyName).Select(x => x.Id).FirstAsync();
        }

        var (user, _, _) = await _factory.UserClientAsync("Bewerber");
        var blocked = await user.PostAsJsonAsync($"/api/jobs/{realId}/apply", new { body = "Das ist eine ausreichend lange Testbewerbung." });
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);

        var ok = await user.PostAsJsonAsync($"/api/jobs/{testId}/apply", new { body = "Das ist eine ausreichend lange Testbewerbung." });
        ok.EnsureSuccessStatusCode();
        var body = await ok.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("TESTJOBS", body.GetProperty("company").GetString());

        var inbox = await user.GetFromJsonAsync<JsonElement>("/api/messages/inbox");
        Assert.Contains(inbox.EnumerateArray(), row => (row.GetProperty("subject").GetString() ?? "").Contains("TESTJOBS"));
    }
}
