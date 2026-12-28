using Itaihr.Core;
using Itaihr.Core.Catalog;
using Itaihr.Core.Services;

namespace Itaihr.Tests;

public class RuleTests
{
    [Theory]
    [InlineData("Deutschland", "Berlin", "dach")]
    [InlineData("Österreich", "Wien", "dach")]
    [InlineData("Schweiz", "Zürich", "dach")]
    [InlineData("Großbritannien", "London", "europe")]
    [InlineData("Frankreich", "Paris", "europe")]
    [InlineData("Tschechien", "Prag", "europe")]
    [InlineData("France", "Lyon", "europe")]
    [InlineData("DE", "Berlin", "dach")]
    [InlineData("CH", "Genf", "dach")]
    public void Region_keeps_dach_apart_from_the_rest_of_europe(string country, string city, string region)
        => Assert.Equal(region, JobRegion.Classify(country, city));

    [Fact]
    public void Europe_agent_does_not_take_dach_jobs()
    {
        Assert.False(JobRegion.Matches("europe", "dach"));
        Assert.False(JobRegion.Matches("dach", "europe"));
        Assert.True(JobRegion.Matches("dach", "dach"));
        Assert.Null(JobRegion.Classify("USA", "New York"));
        Assert.Null(JobRegion.Classify("Liechtenstein", "Vaduz"));
    }

    [Fact]
    public void Job_portals_are_not_employer_sources()
    {
        Assert.True(PortalHosts.IsPortal("https://www.stepstone.de/job/1"));
        Assert.True(PortalHosts.IsPortal("https://www.linkedin.com/jobs/view/1"));
        Assert.False(PortalHosts.IsPortal("https://jobs.smartrecruiters.com/boschgroup/1"));
        Assert.Null(AtsJobClient.FromJobUrl("https://www.stepstone.de/job/1", "Beispiel", null));
        var source = AtsJobClient.FromJobUrl("https://boards.greenhouse.io/example/jobs/1", "Beispiel", "Beispiel");
        Assert.Equal("greenhouse", source?.SourceType);
        Assert.False(source!.AutoPublish);
    }

    [Fact]
    public void Only_hr_jobs_are_relevant()
    {
        Assert.True(JobRelevance.IsRelevant("HR Business Partner", null, null));
        Assert.True(JobRelevance.IsRelevant("Workday Analyst", "HRIS", null));
        Assert.True(JobRelevance.IsRelevant("Recruiter", null, null));
        Assert.True(JobRelevance.IsRelevant("Personalreferentin", null, null));
        Assert.False(JobRelevance.IsRelevant("Backend Engineer", "Java und Kubernetes", null));
        Assert.Equal("AI & HR", JobRelevance.GuessGroup("AI Recruiter", null, null));
        Assert.Equal("IT & HR", JobRelevance.GuessGroup("Workday Analyst", "HRIS", null));
        Assert.Equal("HR", JobRelevance.GuessGroup("Recruiter", null, null));
    }

    [Fact]
    public void Reliability_never_publishes_a_source_blindly()
    {
        var source = new Itaihr.Core.Domain.ImportSource
        {
            SourceType = "greenhouse",
            UsageAllowed = true,
            JobsChecked = 40,
            JobsAccepted = 40,
            LastSuccessAt = DateTimeOffset.UtcNow,
            DiscoveredVia = "catalog"
        };
        var report = SourceReliability.Evaluate(source);
        SourceReliability.Apply(source, report);
        Assert.False(source.AutoPublish);
        Assert.InRange(source.SamplePercent, SourceReliability.SampleFloor, 100);
    }

    [Fact]
    public void Validity_uses_only_explicit_deadlines()
    {
        Assert.Equal(new DateOnly(2026, 12, 31), ValidityParser.FromText("Bewerbungsfrist 31.12.2026"));
        Assert.Equal(new DateOnly(2027, 2, 1), ValidityParser.FromText("gültig bis 2027-02-01"));
        Assert.Null(ValidityParser.FromText("Stand 01.03.2026"));
        Assert.Null(ValidityParser.TrainingEnd("im eigenen Tempo"));
        Assert.False(ValidityParser.ScheduledTraining("Modul"));
        Assert.True(ValidityParser.ScheduledTraining("Präsenz"));
    }

    [Fact]
    public void Prices_and_vat_follow_the_package_table()
    {
        Assert.Equal(99, Pricing.Packages["premium_1"].Price);
        Assert.Equal(179, Pricing.Packages["premium_2"].Price);
        Assert.Equal(0, Pricing.Packages["basis"].Price);
        Assert.Equal(3, Pricing.MinMonths);
        Assert.Equal(0.19m, Pricing.VatFor("DE", null).Rate);
        Assert.Equal(0, Pricing.VatFor("AT", "ATU12345678").Rate);
        Assert.Contains("Reverse Charge", Pricing.VatFor("AT", "ATU12345678").Note);
        Assert.Equal(0.19m, Pricing.VatFor("AT", null).Rate);
        Assert.Equal(0, Pricing.VatFor("US", null).Rate);
        Assert.Equal(18.81m, Pricing.Money(99 * Pricing.VatRate));
        Assert.Equal(117.81m, Pricing.Money(99 * (1 + Pricing.VatRate)));
    }

    [Fact]
    public void Live_payments_stay_off_without_approval()
    {
        var options = new AppOptions
        {
            EnvironmentName = "development",
            StripeSecretKey = "sk_live_example",
            PaymentsLiveApproved = true,
            PayPalClientId = "id",
            PayPalSecret = "secret",
            PayPalEnv = "live"
        };
        Assert.False(options.StripeCheckoutEnabled);
        Assert.False(options.PayPalCheckoutEnabled);
        Assert.False(options.PaymentsEnabled);
    }

    [Fact]
    public async Task Link_check_refuses_local_and_plain_http_addresses()
    {
        Assert.False(await SafeHttpFetcher.IsAllowedAsync("http://example.com"));
        Assert.False(await SafeHttpFetcher.IsAllowedAsync("https://localhost/job"));
        Assert.False(await SafeHttpFetcher.IsAllowedAsync("https://127.0.0.1/job"));
    }

    [Fact]
    public void Agent_defaults_keep_the_sample_floor()
    {
        Assert.Contains("cleanup", AgentProfiles.Keys);
        Assert.Contains("review-jobs", AgentProfiles.Keys);
        Assert.Equal(20, AgentProfiles.Number(AgentProfiles.DefaultConfig("review-jobs"), "sampleFloor", 0));
        Assert.True(AgentProfiles.Flag(AgentProfiles.DefaultConfig("cleanup"), "checkLinks", false));
        Assert.Equal(2, AgentProfiles.Number(AgentProfiles.DefaultConfig("cleanup"), "failuresBeforeArchive", 0));
    }

    [Fact]
    public void Rate_limiter_blocks_after_the_configured_limit()
    {
        var limiter = new RateLimiter();
        for (var i = 0; i < 10; i++)
            Assert.True(limiter.Allow("login", 10, TimeSpan.FromMinutes(1)));
        Assert.False(limiter.Allow("login", 10, TimeSpan.FromMinutes(1)));
        Assert.True(limiter.Allow("other", 10, TimeSpan.FromMinutes(1)));
    }
}
