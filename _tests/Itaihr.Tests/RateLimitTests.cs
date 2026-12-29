using System.Net;
using System.Net.Http.Json;
using Itaihr.Core.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Itaihr.Tests;

[Collection("api")]
public class RateLimitTests
{
    [Fact]
    public async Task Login_is_limited_when_the_default_window_is_exhausted()
    {
        await using var factory = new TightLoginFactory();
        var client = factory.CreateClient();
        HttpResponseMessage? last = null;
        for (var i = 0; i < 4; i++)
            last = await client.PostAsJsonAsync("/api/auth/login", new { email = "niemand@example.com", password = "CorrectHorseBattery" });
        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        Assert.True(last.Headers.Contains("Retry-After"));
        Assert.Equal("60", last.Headers.GetValues("Retry-After").Single());
    }

    private sealed class TightLoginFactory : WebApplicationFactory<Program>
    {
        private readonly string _db = Path.Combine(Path.GetTempPath(), $"itaihr-limit-{Guid.NewGuid():N}.db");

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
            Environment.SetEnvironmentVariable("LOGIN_RATE_LIMIT", "3");
            Environment.SetEnvironmentVariable("REQUEST_RATE_LIMIT", "10000");
            Environment.SetEnvironmentVariable("PUBLIC_WRITE_RATE_LIMIT", "10000");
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
            Environment.SetEnvironmentVariable("LOGIN_RATE_LIMIT", "1000");
            Environment.SetEnvironmentVariable("REQUEST_RATE_LIMIT", "10000");
            await base.DisposeAsync();
        }
    }
}
