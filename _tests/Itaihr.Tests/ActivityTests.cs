using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Itaihr.Core.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Itaihr.Tests;

[Collection("api")]
public class ActivityTests
{
    private readonly ApiFactory _factory;
    public ActivityTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Login_is_listed_and_details_stay_sealed_until_unlock()
    {
        var (user, email, _) = await _factory.UserClientAsync("Aktiv");
        var admin = await _factory.AdminClientAsync();

        var closed = await admin.GetFromJsonAsync<JsonElement>("/api/admin/activity?kind=login&take=50");
        Assert.False(closed.GetProperty("auditUnlocked").GetBoolean());
        var login = closed.GetProperty("events").EnumerateArray()
            .FirstOrDefault(e => e.GetProperty("kind").GetString() == "login");
        Assert.Equal(JsonValueKind.Object, login.ValueKind);
        Assert.True(login.GetProperty("sealedDetails").GetBoolean());
        Assert.Equal(JsonValueKind.Null, login.GetProperty("details").ValueKind);
        Assert.Equal(JsonValueKind.Null, login.GetProperty("email").ValueKind);

        var unlock = await admin.PostAsJsonAsync("/api/admin/audit/unlock", new { });
        unlock.EnsureSuccessStatusCode();
        var token = (await unlock.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        admin.DefaultRequestHeaders.Remove("X-Audit-Token");
        admin.DefaultRequestHeaders.Add("X-Audit-Token", token);

        var open = await admin.GetFromJsonAsync<JsonElement>("/api/admin/activity?kind=login&open=true&take=50");
        Assert.True(open.GetProperty("auditUnlocked").GetBoolean());
        var opened = open.GetProperty("events").EnumerateArray()
            .First(e => e.GetProperty("kind").GetString() == "login" && e.GetProperty("email").GetString() == email);
        Assert.Equal(JsonValueKind.Object, opened.GetProperty("details").ValueKind);
        Assert.False(opened.GetProperty("sealedDetails").GetBoolean());

        await admin.PostAsJsonAsync("/api/admin/audit/lock", new { });
        _ = user;
    }

    [Fact]
    public async Task Frontend_events_do_not_keep_passwords_or_message_text()
    {
        var client = _factory.CreateClient();
        var ingest = await client.PostAsJsonAsync("/api/activity", new
        {
            events = new object[]
            {
                new { kind = "submit", route = "/konto.html", password = "CorrectHorseBattery", body = "geheimer Text", target = new { tag = "button", text = "Anmelden" } }
            }
        });
        ingest.EnsureSuccessStatusCode();
        Assert.True((await ingest.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accepted").GetInt32() >= 1);

        var admin = await _factory.AdminClientAsync();
        var unlock = await admin.PostAsJsonAsync("/api/admin/audit/unlock", new { });
        var token = (await unlock.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        admin.DefaultRequestHeaders.Add("X-Audit-Token", token);
        var open = await admin.GetFromJsonAsync<JsonElement>("/api/admin/activity?kind=submit&source=fe&open=true&take=20");
        var row = open.GetProperty("events").EnumerateArray().First();
        var details = row.GetProperty("details");
        Assert.False(details.TryGetProperty("password", out _));
        Assert.False(details.TryGetProperty("body", out _));
        var raw = details.GetRawText();
        Assert.DoesNotContain("CorrectHorseBattery", raw);
        Assert.DoesNotContain("geheimer Text", raw);
    }

    [Fact]
    public async Task Activity_admin_list_requires_login()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/admin/activity");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Failed_login_is_recorded_without_the_password()
    {
        var client = _factory.CreateClient();
        var email = $"fail-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Fail", role = "User" })).EnsureSuccessStatusCode();
        var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "FalschesPasswort1" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(x => x.Email == email);
        var rows = await db.ActivityEvents.Where(x => x.UserId == user.Id && x.Kind == "login_failed").ToListAsync();
        Assert.NotEmpty(rows);
        Assert.All(rows, r => Assert.DoesNotContain("FalschesPasswort1", r.SealCiphertext));
    }
}
