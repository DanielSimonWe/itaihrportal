using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Itaihr.Tests;

[Collection("api")]
public class AccountTests
{
    private readonly ApiFactory _factory;
    public AccountTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Short_password_and_wrong_login_are_rejected()
    {
        var client = _factory.CreateClient();
        var shortPw = await client.PostAsJsonAsync("/api/auth/register", new { email = $"short-{Guid.NewGuid():N}@example.com", password = "kurz", name = "Kurz", role = "User" });
        Assert.Equal(HttpStatusCode.BadRequest, shortPw.StatusCode);

        var email = $"wrong-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Test", role = "User" })).EnsureSuccessStatusCode();
        var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "FalschesPasswort1" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
    }

    [Fact]
    public async Task Registration_cannot_create_an_administrator()
    {
        var client = _factory.CreateClient();
        var email = $"role-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Rolle", role = "Administrator" })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Add("X-User-Token", token);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.DoesNotContain("Administrator", me.GetProperty("roles").EnumerateArray().Select(x => x.GetString()));
        var admin = await client.GetAsync("/api/admin/summary");
        Assert.Equal(HttpStatusCode.Unauthorized, admin.StatusCode);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var client = _factory.CreateClient();
        var email = $"out-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Raus", role = "User" })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Add("X-User-Token", token);
        (await client.GetAsync("/api/auth/me")).EnsureSuccessStatusCode();
        (await client.PostAsync("/api/auth/logout", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Email_verification_uses_the_local_mail_token()
    {
        var client = _factory.CreateClient();
        var email = $"verify-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Verify", role = "JobSeeker" })).EnsureSuccessStatusCode();
        var mail = _factory.ReadMailTo(email);
        Assert.False(string.IsNullOrWhiteSpace(mail));
        var token = System.Text.RegularExpressions.Regex.Match(mail!, @"token=([A-Za-z0-9_\-]+)").Groups[1].Value;
        Assert.False(string.IsNullOrWhiteSpace(token));
        var verify = new HttpRequestMessage(HttpMethod.Get, "/api/auth/verify-email?token=" + Uri.EscapeDataString(token));
        verify.Headers.Accept.ParseAdd("application/json");
        (await client.SendAsync(verify)).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Add("X-User-Token", (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString());
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.True(me.GetProperty("emailVerified").GetBoolean());
        Assert.Contains("JobSeeker", me.GetProperty("roles").EnumerateArray().Select(x => x.GetString()));
    }

    [Fact]
    public async Task Duplicate_registration_and_bad_reset_token_are_rejected()
    {
        var client = _factory.CreateClient();
        var email = $"dup-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Dup", role = "User" })).EnsureSuccessStatusCode();
        var again = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Dup", role = "User" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        var reset = await client.PostAsJsonAsync("/api/auth/reset", new { token = "ungueltig", password = "AnotherHorseBattery" });
        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Password_reset_from_local_mail_changes_the_login()
    {
        var client = _factory.CreateClient();
        var email = $"reset-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Reset", role = "User" })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/auth/forgot", new { email })).EnsureSuccessStatusCode();
        var mail = _factory.ReadMailTo(email);
        Assert.Contains("reset=", mail);
        var token = System.Text.RegularExpressions.Regex.Match(mail!, @"reset=([^&\s]+)").Groups[1].Value;
        token = Uri.UnescapeDataString(token);
        (await client.PostAsJsonAsync("/api/auth/reset", new { token, password = "AnotherHorseBattery" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = "CorrectHorseBattery" })).StatusCode);
        (await client.PostAsJsonAsync("/api/auth/login", new { email, password = "AnotherHorseBattery" })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Provider_can_log_in_and_cannot_open_the_admin_area()
    {
        var client = _factory.CreateClient();
        var email = $"anbieter-{Guid.NewGuid():N}@firma.example";
        (await client.PostAsJsonAsync("/api/provider/register", new { email, password = "CorrectHorseBattery", company = "Firma", contact = "Alex", country = "DE" })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/provider/login", new { email, password = "CorrectHorseBattery" });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Add("X-Provider-Token", token);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/provider/me");
        Assert.Equal(email, me.GetProperty("provider").GetProperty("email").GetString());
        Assert.Equal("email_offen", me.GetProperty("provider").GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/summary")).StatusCode);
        var order = await client.PostAsJsonAsync("/api/order", new { package = "premium_1", months = 3, payment_method = "stripe" });
        Assert.Equal(HttpStatusCode.Forbidden, order.StatusCode);
    }

    [Fact]
    public async Task Admin_login_requires_the_local_code_and_a_staff_account()
    {
        var client = _factory.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Normal", role = "User" })).EnsureSuccessStatusCode();
        var asUser = await client.PostAsJsonAsync("/api/admin/login", new { email, password = "CorrectHorseBattery", totp = "123456" });
        Assert.Equal(HttpStatusCode.Unauthorized, asUser.StatusCode);

        var noCode = await client.PostAsJsonAsync("/api/admin/login", new { email = "suite-admin@example.com", password = "CorrectHorseBattery", totp = "000000" });
        Assert.Equal(HttpStatusCode.Unauthorized, noCode.StatusCode);
        var ok = await _factory.AdminClientAsync();
        (await ok.GetAsync("/api/admin/summary")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Provider_registration_rejects_short_passwords_and_ignores_the_honeypot()
    {
        var client = _factory.CreateClient();
        var shortPw = await client.PostAsJsonAsync("/api/provider/register", new { email = $"p-{Guid.NewGuid():N}@firma.example", password = "kurz", company = "Firma", contact = "A" });
        Assert.Equal(HttpStatusCode.BadRequest, shortPw.StatusCode);
        var trap = await client.PostAsJsonAsync("/api/provider/register", new { email = $"bot-{Guid.NewGuid():N}@firma.example", password = "CorrectHorseBattery", website_hp = "http://spam.example" });
        trap.EnsureSuccessStatusCode();
        var created = await client.PostAsJsonAsync("/api/provider/register", new { email = $"anbieter-{Guid.NewGuid():N}@firma.example", password = "CorrectHorseBattery", company = "Firma", contact = "Alex", country = "DE" });
        created.EnsureSuccessStatusCode();
    }
}
