using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Itaihr.Core;
using Itaihr.Core.Catalog;
using Itaihr.Core.Data;
using Itaihr.Core.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Itaihr.Tests;

[Collection("api")]
public class SecurityHardeningTests
{
    private readonly ApiFactory _factory;
    public SecurityHardeningTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Unverified_account_gets_403_for_messages_and_apply()
    {
        var client = _factory.CreateClient();
        var email = $"open-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Offen", role = "User" })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Add("X-User-Token", (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString());
        var message = await client.PostAsJsonAsync("/api/messages", new { recipientEmail = "x@example.com", subject = "Hi", body = "Hallo" });
        Assert.Equal(HttpStatusCode.Forbidden, message.StatusCode);
        Guid jobId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var options = scope.ServiceProvider.GetRequiredService<AppOptions>();
            await TestJobsCatalog.SeedAsync(db, options, new PasswordHasher(), Path.Combine(Path.GetTempPath(), $"testjobs-{Guid.NewGuid():N}.txt"));
            jobId = await db.Jobs.Where(x => x.Publisher == TestJobsCatalog.CompanyName).Select(x => x.Id).FirstAsync();
        }
        var apply = await client.PostAsJsonAsync($"/api/jobs/{jobId}/apply", new { body = "Das ist eine ausreichend lange Testbewerbung." });
        Assert.Equal(HttpStatusCode.Forbidden, apply.StatusCode);
    }

    [Fact]
    public async Task Cookie_session_works_and_mutating_requests_need_csrf()
    {
        var client = _factory.CreateClient();
        var email = $"cookie-{Guid.NewGuid():N}@example.com";
        var registered = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Cookie", role = "User" });
        registered.EnsureSuccessStatusCode();
        var csrf = CookieValue(registered, "itaihr_csrf");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(x => x.Email == email);
            user.EmailVerified = true;
            await db.SaveChangesAsync();
        }
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        Assert.Contains(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("itaihr_user=", StringComparison.Ordinal) && c.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        (await client.GetAsync("/api/auth/me")).EnsureSuccessStatusCode();

        var blocked = await client.PostAsJsonAsync("/api/auth/logout", new { });
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);

        csrf ??= CookieValue(login, "itaihr_csrf");
        Assert.False(string.IsNullOrWhiteSpace(csrf));
        var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logout.Headers.Add("X-CSRF-Token", csrf);
        (await client.SendAsync(logout)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Public_write_rejects_oversized_bodies()
    {
        var client = _factory.CreateClient();
        var payload = "{\"email\":\"gross@example.com\",\"name\":\"" + new string('a', 40000) + "\"}";
        var res = await client.PostAsync("/api/lead", new StringContent(payload, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, res.StatusCode);
    }

    [Fact]
    public async Task Staging_robots_and_sitemap_do_not_advertise_production()
    {
        var client = _factory.CreateClient();
        var robots = await client.GetStringAsync("/robots.txt");
        Assert.Contains("Disallow: /", robots);
        Assert.DoesNotContain("itaihr.com", robots);
        var sitemap = await client.GetStringAsync("/sitemap.xml");
        Assert.DoesNotContain("itaihr.com", sitemap);
        var home = await client.GetStringAsync("/");
        Assert.DoesNotContain("<script>window.__API_BASE__", home);
        Assert.Contains("config.js", home);
    }

    private static string? CookieValue(HttpResponseMessage response, string name)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var cookies)) return null;
        foreach (var cookie in cookies)
        {
            if (!cookie.StartsWith(name + "=", StringComparison.Ordinal)) continue;
            var part = cookie.Split(';')[0];
            return part[(name.Length + 1)..];
        }
        return null;
    }
}

public class PublicWriteLimitTests
{
    [Fact]
    public async Task Public_writes_are_limited_and_send_retry_after()
    {
        await using var factory = new TightWriteFactory();
        var client = factory.CreateClient();
        HttpResponseMessage? last = null;
        for (var i = 0; i < 4; i++)
            last = await client.PostAsJsonAsync("/api/track", new { section = "jobs" });
        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        Assert.True(last.Headers.Contains("Retry-After"));
    }

    private sealed class TightWriteFactory : WebApplicationFactory<Program>
    {
        private readonly string _db = Path.Combine(Path.GetTempPath(), $"itaihr-write-{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            Environment.SetEnvironmentVariable("APP_ENV", "development");
            Environment.SetEnvironmentVariable("DATABASE_PROVIDER", "sqlite");
            Environment.SetEnvironmentVariable("SQLITE_PATH", _db);
            Environment.SetEnvironmentVariable("SECRET_KEY", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
            Environment.SetEnvironmentVariable("ENCRYPTION_KEY_V1", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
            Environment.SetEnvironmentVariable("SMTP_HOST", "");
            Environment.SetEnvironmentVariable("STRIPE_SECRET_KEY", "");
            Environment.SetEnvironmentVariable("PAYPAL_CLIENT_ID", "");
            Environment.SetEnvironmentVariable("PAYPAL_SECRET", "");
            Environment.SetEnvironmentVariable("LLM_PROVIDER", "none");
            Environment.SetEnvironmentVariable("LLM_API_KEY", "");
            Environment.SetEnvironmentVariable("LOGIN_RATE_LIMIT", "1000");
            Environment.SetEnvironmentVariable("REQUEST_RATE_LIMIT", "10000");
            Environment.SetEnvironmentVariable("PUBLIC_WRITE_RATE_LIMIT", "3");
        }

        protected override Microsoft.Extensions.Hosting.IHost CreateHost(Microsoft.Extensions.Hosting.IHostBuilder builder)
        {
            var host = base.CreateHost(builder);
            using var scope = host.Services.CreateScope();
            DatabaseMigrator.ApplyAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>()).GetAwaiter().GetResult();
            return host;
        }

        public override async ValueTask DisposeAsync()
        {
            Environment.SetEnvironmentVariable("PUBLIC_WRITE_RATE_LIMIT", "10000");
            await base.DisposeAsync();
        }
    }
}
