using Itaihr.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itaihr.Core.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<EmailToken> EmailTokens => Set<EmailToken>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<ProviderProfile> ProviderProfiles => Set<ProviderProfile>();
    public DbSet<JobPosting> Jobs => Set<JobPosting>();
    public DbSet<TrainingOffer> Trainings => Set<TrainingOffer>();
    public DbSet<SoftwareProduct> Software => Set<SoftwareProduct>();
    public DbSet<AiToolEntry> AiTools => Set<AiToolEntry>();
    public DbSet<ServiceProviderListing> ServiceProviders => Set<ServiceProviderListing>();
    public DbSet<NewsItem> News => Set<NewsItem>();
    public DbSet<EventListing> Events => Set<EventListing>();
    public DbSet<FreelanceProject> Projects => Set<FreelanceProject>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<ContentReport> Reports => Set<ContentReport>();
    public DbSet<NewsletterSubscriber> Subscribers => Set<NewsletterSubscriber>();
    public DbSet<AdPackage> Packages => Set<AdPackage>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationParticipant> ConversationParticipants => Set<ConversationParticipant>();
    public DbSet<PrivateMessage> Messages => Set<PrivateMessage>();
    public DbSet<ImportSource> ImportSources => Set<ImportSource>();
    public DbSet<ImportRun> ImportRuns => Set<ImportRun>();
    public DbSet<AutomationWorkflow> Workflows => Set<AutomationWorkflow>();
    public DbSet<WorkflowExecution> WorkflowExecutions => Set<WorkflowExecution>();
    public DbSet<Approval> Approvals => Set<Approval>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ActivityEvent> ActivityEvents => Set<ActivityEvent>();
    public DbSet<SystemSetting> Settings => Set<SystemSetting>();
    public DbSet<WebhookReceipt> WebhookReceipts => Set<WebhookReceipt>();
    public DbSet<PageStat> PageStats => Set<PageStat>();
    public DbSet<ClickStat> ClickStats => Set<ClickStat>();
    public DbSet<AssistantLog> AssistantLogs => Set<AssistantLog>();
    public DbSet<JobQueueItem> JobQueue => Set<JobQueueItem>();
    public DbSet<AgentSkill> AgentSkills => Set<AgentSkill>();
    public DbSet<AgentQuestion> AgentQuestions => Set<AgentQuestion>();
    public DbSet<LlmUsage> LlmUsages => Set<LlmUsage>();
    public DbSet<AgentRun> AgentRuns => Set<AgentRun>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<AppUser>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(320);
        });
        model.Entity<UserRole>().HasKey(x => new { x.UserId, x.Role });
        model.Entity<UserSession>().HasIndex(x => x.TokenHash).IsUnique();
        model.Entity<EmailToken>().HasIndex(x => x.TokenHash);
        model.Entity<ProviderProfile>().HasIndex(x => x.UserId).IsUnique();
        model.Entity<JobPosting>().HasIndex(x => x.SourceUrl).IsUnique();
        model.Entity<TrainingOffer>().HasIndex(x => x.SourceUrl).IsUnique();
        model.Entity<SoftwareProduct>().HasIndex(x => x.SourceUrl).IsUnique();
        model.Entity<AiToolEntry>().HasIndex(x => x.SourceUrl).IsUnique();
        model.Entity<ServiceProviderListing>().HasIndex(x => x.SourceUrl).IsUnique();
        model.Entity<NewsItem>().HasIndex(x => x.SourceUrl).IsUnique();
        model.Entity<EventListing>().HasIndex(x => x.SourceUrl).IsUnique();
        model.Entity<FreelanceProject>().HasIndex(x => x.SourceUrl).IsUnique();
        model.Entity<NewsletterSubscriber>().HasIndex(x => x.Email).IsUnique();
        model.Entity<AdPackage>().HasKey(x => x.Id);
        model.Entity<Invoice>().HasIndex(x => x.Number).IsUnique();
        model.Entity<ConversationParticipant>().HasKey(x => new { x.ConversationId, x.UserId });
        model.Entity<SystemSetting>().HasKey(x => x.Key);
        model.Entity<WebhookReceipt>().HasIndex(x => x.EventId).IsUnique();
        model.Entity<PageStat>().HasKey(x => new { x.Day, x.Section });
        model.Entity<ClickStat>().HasKey(x => new { x.Day, x.Target });
        model.Entity<JobQueueItem>().HasIndex(x => new { x.Status, x.AvailableAt });
        model.Entity<AuditLog>().HasIndex(x => x.CreatedAt);
        model.Entity<ActivityEvent>(e =>
        {
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
            e.HasIndex(x => x.Kind);
            e.HasIndex(x => x.Source);
            e.Property(x => x.Kind).HasMaxLength(40);
            e.Property(x => x.Source).HasMaxLength(12);
            e.Property(x => x.Route).HasMaxLength(200);
        });
        model.Entity<AgentSkill>().HasKey(x => x.Key);
        model.Entity<AgentQuestion>().HasIndex(x => x.Status);
        model.Entity<LlmUsage>().HasIndex(x => new { x.Agent, x.CreatedAt });
        model.Entity<LlmUsage>().Property(x => x.EstimatedCostEur).HasPrecision(12, 6);
        model.Entity<AgentRun>().HasIndex(x => x.StartedAt);
        model.Entity<AgentRun>().Property(x => x.EstimatedCostEur).HasPrecision(12, 6);
        model.Entity<ImportSource>().HasIndex(x => x.Url);
        model.Entity<Order>().Property(x => x.UnitPrice).HasPrecision(12, 2);
        model.Entity<Order>().Property(x => x.Net).HasPrecision(12, 2);
        model.Entity<Order>().Property(x => x.Vat).HasPrecision(12, 2);
        model.Entity<Order>().Property(x => x.Gross).HasPrecision(12, 2);
        model.Entity<Payment>().Property(x => x.Amount).HasPrecision(12, 2);
        model.Entity<Invoice>().Property(x => x.Net).HasPrecision(12, 2);
        model.Entity<Invoice>().Property(x => x.Vat).HasPrecision(12, 2);
        model.Entity<Invoice>().Property(x => x.Gross).HasPrecision(12, 2);
        model.Entity<Invoice>().Property(x => x.VatRate).HasPrecision(5, 4);
        model.Entity<AdPackage>().Property(x => x.PriceNet).HasPrecision(12, 2);
    }
}
