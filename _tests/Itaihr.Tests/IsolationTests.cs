using System.Net.Http.Json;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Itaihr.Tests;

[Collection("api")]
public class IsolationTests
{
    private readonly ApiFactory _factory;
    public IsolationTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public void Tests_use_their_own_database_and_mail_folder()
    {
        var devDb = Path.Combine(ApiFactory.RepoRoot(), "var", "dev", "itaihr.db");
        Assert.NotEqual(Path.GetFullPath(devDb), Path.GetFullPath(_factory.SqlitePath));
        Assert.True(File.Exists(_factory.SqlitePath));
        Assert.StartsWith(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar), _factory.MailDir);
        Assert.DoesNotContain(Path.Combine("var", "dev"), _factory.MailDir);
    }

    [Fact]
    public async Task Imported_jobs_stay_unverified()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await db.Jobs.AnyAsync());
        Assert.False(await db.Jobs.AnyAsync(x => x.Verified && x.Status == CatalogStatus.ImportedUnverified));
        Assert.Equal(0, await db.Jobs.CountAsync(x => x.Verified));
    }

    [Fact]
    public async Task Private_messages_are_stored_encrypted()
    {
        var (sender, _, _) = await _factory.UserClientAsync("Sender");
        var (_, recipientEmail, _) = await _factory.UserClientAsync("Empfang");
        var created = await sender.PostAsJsonAsync("/api/messages", new { recipientEmail, subject = "Intern", body = "Nur fuer uns beide" });
        created.EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = (await db.Messages.ToListAsync()).OrderByDescending(x => x.CreatedAt).First();
        Assert.DoesNotContain("Nur fuer uns beide", stored.BodyEncrypted);
        Assert.False(string.IsNullOrWhiteSpace(stored.BodyEncrypted));
    }
}
