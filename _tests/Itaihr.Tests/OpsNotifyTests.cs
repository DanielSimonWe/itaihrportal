using System.Net.Http.Json;

namespace Itaihr.Tests;

[Collection("api")]
public class OpsNotifyTests
{
    private readonly ApiFactory _factory;
    public OpsNotifyTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Registration_writes_a_user_mail_and_an_ops_notice_without_the_confirm_token()
    {
        var client = _factory.CreateClient();
        var email = $"ops-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "CorrectHorseBattery", name = "Hinweis", role = "JobSeeker" })).EnsureSuccessStatusCode();

        var userMail = _factory.ReadMailTo(email);
        Assert.Contains("token=", userMail);
        Assert.Contains("--- html ---", userMail);
        Assert.Contains("E-Mail bestätigen", userMail);
        Assert.Contains("ITAIHR", userMail);
        Assert.Contains("itaihr-logo-mail.png", userMail);
        Assert.Contains("#8e3531", userMail);
        Assert.Contains("#c2a766", userMail);
        Assert.Contains("#faf9f6", userMail);
        Assert.DoesNotContain("itaihr-logo-mail-negativ.png", userMail);
        Assert.DoesNotContain("#100e0d", userMail);

        var opsMail = _factory.ReadMailTo("ops@example.com");
        Assert.Contains("Neue Registrierung", opsMail);
        Assert.Contains(email, opsMail);
        Assert.DoesNotContain("token=", opsMail);
        Assert.DoesNotContain("CorrectHorseBattery", opsMail);
    }
}
