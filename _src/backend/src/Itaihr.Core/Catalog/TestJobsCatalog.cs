using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace Itaihr.Core.Catalog;

public static class TestJobsCatalog
{
    public const string CompanyName = "TESTJOBS";
    public const string SourceName = "ITAIHR-TEST";
    public const string RecruiterEmail = "recruiter@testjobs.itaihr.local";
    public const string TitlePrefix = "[TEST] ";

    public static bool IsTestJob(JobPosting job)
        => job.Publisher == CompanyName
           && job.SourceName == SourceName
           && job.Title.StartsWith(TitlePrefix, StringComparison.Ordinal);

    public static async Task<int> SeedAsync(AppDbContext db, AppOptions options, PasswordHasher passwords, string loginFile, CancellationToken ct = default)
    {
        if (!options.IsDevelopment && !options.EnvironmentName.Equals("test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("TESTJOBS darf nur in Development oder Test angelegt werden.");

        var company = await db.Companies.FirstOrDefaultAsync(x => x.Name == CompanyName, ct);
        if (company is null)
        {
            company = new Company { Name = CompanyName, Country = "DE", Website = options.PublicBaseUrl.TrimEnd('/') + "/hr-tech-jobs.html?q=TESTJOBS" };
            db.Companies.Add(company);
        }

        var recruiter = await db.Users.Include(x => x.Roles).FirstOrDefaultAsync(x => x.Email == RecruiterEmail, ct);
        if (recruiter is null)
        {
            var password = Environment.GetEnvironmentVariable("TESTJOBS_PASSWORD");
            if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
                password = "TestJobs-" + Guid.NewGuid().ToString("N")[..12];
            recruiter = new AppUser
            {
                Email = RecruiterEmail,
                PasswordHash = passwords.Hash(password),
                DisplayName = "TESTJOBS Recruiting",
                EmailVerified = true,
                Status = AccountStatus.Verified
            };
            recruiter.Roles.Add(new UserRole { Role = RoleNames.User, User = recruiter });
            recruiter.Roles.Add(new UserRole { Role = RoleNames.CompanyRecruiter, User = recruiter });
            db.Users.Add(recruiter);
            Directory.CreateDirectory(Path.GetDirectoryName(loginFile)!);
            await File.WriteAllTextAsync(loginFile, $"email={RecruiterEmail}\npassword={password}\n", ct);
            try { File.SetUnixFileMode(loginFile, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch (PlatformNotSupportedException) { }
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var specs = new (string Title, string Location, string Mode, string Category, string Area, string Text)[]
        {
            ("HR Business Partner", "Berlin", "Hybrid", "HR Business Partnering & Operations", "HR", "TESTAUSSCHREIBUNG. Keine echte Stelle. Nur für interne Plattformtests bei TESTJOBS."),
            ("Recruiter IT & HR", "Hamburg", "Remote", "Recruiting & Talent Acquisition", "HR", "TESTAUSSCHREIBUNG. Keine echte Stelle. Bewerbung nur über das ITAIHR-Nachrichtensystem."),
            ("HRIS Analyst", "München", "Vor Ort", "IT bei HR-Tech-Anbietern", "IT & HR", "TESTAUSSCHREIBUNG. Keine echte Stelle. Nicht an Arbeitgeber außerhalb der Plattform senden."),
            ("People Analytics Specialist", "Köln", "Hybrid", "People Analytics", "IT & HR", "TESTAUSSCHREIBUNG. Keine echte Stelle. Firma TESTJOBS, nur Testumgebung."),
            ("AI Recruiting Coordinator", "Remote", "Remote", "HR & Recruiting bei AI", "AI & HR", "TESTAUSSCHREIBUNG. Keine echte Stelle. Keine Bewerbung über externe Links.")
        };

        var created = 0;
        foreach (var spec in specs)
        {
            var title = TitlePrefix + spec.Title;
            var url = options.PublicBaseUrl.TrimEnd('/') + "/hr-tech-jobs.html?q=" + Uri.EscapeDataString(title);
            var existing = await db.Jobs.FirstOrDefaultAsync(x => x.Publisher == CompanyName && x.SourceName == SourceName && x.Title == title, ct);
            if (existing is not null)
            {
                existing.Status = CatalogStatus.Published;
                existing.Verified = false;
                existing.ArchiveReason = null;
                existing.ValidUntil = today.AddDays(60);
                existing.SourceUrl = url;
                continue;
            }
            db.Jobs.Add(new JobPosting
            {
                SourceUrl = url,
                Title = title,
                Publisher = CompanyName,
                DescriptionDe = spec.Text,
                DescriptionEn = "TEST POSTING. Not a real job. Applications only inside ITAIHR for TESTJOBS.",
                Location = spec.Location.Trim(),
                Country = "Deutschland",
                PublishedOn = today,
                Status = CatalogStatus.Published,
                Verified = false,
                SourceName = SourceName,
                WorkMode = spec.Mode,
                Category = spec.Category,
                Region = "dach",
                ValidUntil = today.AddDays(60),
                PayloadJson = $$"""{"g":"{{spec.Area}}","v":"Festanstellung"}"""
            });
            created++;
        }

        await db.SaveChangesAsync(ct);
        return created;
    }
}
