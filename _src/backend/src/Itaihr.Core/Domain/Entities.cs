namespace Itaihr.Core.Domain;

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public AccountStatus Status { get; set; } = AccountStatus.EmailOpen;
    public bool EmailVerified { get; set; }
    public bool MfaEnabled { get; set; }
    public string? MfaSecretEncrypted { get; set; }
    public int FailedLogins { get; set; }
    public DateTimeOffset? LockoutUntil { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public string? PhoneEncrypted { get; set; }
    public List<UserRole> Roles { get; set; } = [];
}

public class UserRole
{
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string Role { get; set; } = RoleNames.User;
}

public class UserSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = "";
    public string Kind { get; set; } = "user";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? IpHash { get; set; }
}

public class EmailToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Purpose { get; set; } = "verify";
    public string TokenHash { get; set; } = "";
    public string? CodeHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

public class Company
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string? Website { get; set; }
    public string? Country { get; set; }
    public string? VatId { get; set; }
    public string? Register { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class ProviderProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid? CompanyId { get; set; }
    public string CompanyName { get; set; } = "";
    public string ContactName { get; set; } = "";
    public string? Website { get; set; }
    public string? ImprintUrl { get; set; }
    public string Country { get; set; } = "DE";
    public string? VatId { get; set; }
    public string? Category { get; set; }
    public AccountStatus Status { get; set; } = AccountStatus.InReview;
    public string? Note { get; set; }
    public int RiskScore { get; set; }
    public string FlagsJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? VerifiedAt { get; set; }
}

public abstract class CatalogEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string SourceUrl { get; set; } = "";
    public string Title { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string? DescriptionDe { get; set; }
    public string? DescriptionEn { get; set; }
    public string? Location { get; set; }
    public string? Country { get; set; }
    public DateOnly? PublishedOn { get; set; }
    public CatalogStatus Status { get; set; } = CatalogStatus.ImportedUnverified;
    public bool Verified { get; set; }
    public string? SourceName { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTimeOffset ImportedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastCheckedAt { get; set; }
    /// <summary>Letzter Tag, an dem der Eintrag gilt. Danach archiviert der Aufräum-Agent.</summary>
    public DateOnly? ValidUntil { get; set; }
    public DateTimeOffset? LinkCheckedAt { get; set; }
    public int LinkFailures { get; set; }
    public string? ArchiveReason { get; set; }
}

public class JobPosting : CatalogEntry
{
    public string? WorkMode { get; set; }
    public string? Category { get; set; }
    public bool EntryLevel { get; set; }
    public string TagsJson { get; set; } = "[]";
    public Guid? ImportSourceId { get; set; }
    public string? Region { get; set; }
    public string ReviewJson { get; set; } = "{}";
}

public class TrainingOffer : CatalogEntry
{
    public string? Format { get; set; }
    public string? PriceText { get; set; }
}

public class SoftwareProduct : CatalogEntry
{
    public string? License { get; set; }
    public bool OpenSource { get; set; }
}

public class AiToolEntry : CatalogEntry
{
    public string? Subtype { get; set; }
    public string? License { get; set; }
}

public class ServiceProviderListing : CatalogEntry;

public class NewsItem : CatalogEntry;

public class EventListing : CatalogEntry
{
    public DateOnly? EndsOn { get; set; }
}

public class FreelanceProject : CatalogEntry;

public class Lead
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Kind { get; set; } = "kontakt";
    public string Name { get; set; } = "";
    public string Company { get; set; } = "";
    public string Email { get; set; } = "";
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "neu";
}

public class ContentReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Target { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "neu";
}

public class NewsletterSubscriber
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Email { get; set; } = "";
    public string Status { get; set; } = "ausstehend";
    public string TokenHash { get; set; } = "";
    public DateTimeOffset? ConfirmedAt { get; set; }
}

public class AdPackage
{
    public string Id { get; set; } = "";
    public string NameDe { get; set; } = "";
    public string NameEn { get; set; } = "";
    public decimal? PriceNet { get; set; }
    public int Areas { get; set; }
    public string Kind { get; set; } = "premium";
}

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Guid ProviderProfileId { get; set; }
    public string PackageId { get; set; } = "";
    public int Months { get; set; }
    public string AreasJson { get; set; } = "[]";
    public decimal UnitPrice { get; set; }
    public decimal Net { get; set; }
    public decimal Vat { get; set; }
    public decimal Gross { get; set; }
    public string ListingJson { get; set; } = "{}";
    public OrderStatus Status { get; set; } = OrderStatus.New;
    public DateOnly? ActiveFrom { get; set; }
    public DateOnly? ActiveUntil { get; set; }
    public string Lang { get; set; } = "de";
}

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public string Method { get; set; } = "";
    public string Provider { get; set; } = "own";
    public string Mode { get; set; } = "disabled";
    public decimal Amount { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Open;
    public string Reference { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public string? ExternalId { get; set; }
    public string? ExternalCapture { get; set; }
    public string? CheckoutUrl { get; set; }
    public string? IbanEncrypted { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? PaidAt { get; set; }
}

public class Invoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Number { get; set; } = "";
    public Guid OrderId { get; set; }
    public Guid PaymentId { get; set; }
    public DateOnly Date { get; set; }
    public DateOnly Due { get; set; }
    public decimal Net { get; set; }
    public decimal VatRate { get; set; }
    public decimal Vat { get; set; }
    public decimal Gross { get; set; }
    public string? ExternalId { get; set; }
}

public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Subject { get; set; } = "";
}

public class ConversationParticipant
{
    public Guid ConversationId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset? LastReadAt { get; set; }
    public bool Blocked { get; set; }
}

public class PrivateMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public Guid SenderId { get; set; }
    public string BodyEncrypted { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class ImportSource
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string SourceType { get; set; } = "catalog";
    public string Category { get; set; } = "";
    public string Language { get; set; } = "de";
    public int IntervalMinutes { get; set; } = 1440;
    public int Priority { get; set; } = 100;
    public int TrustLevel { get; set; } = 0;
    public bool UsageAllowed { get; set; }
    public bool AutoPublish { get; set; }
    public bool Enabled { get; set; } = true;
    public DateTimeOffset? LastSuccessAt { get; set; }
    public string? LastError { get; set; }
    public string Region { get; set; } = "both";
    public string? EmployerName { get; set; }
    public string? BoardToken { get; set; }
    public int ReliabilityScore { get; set; }
    public string ReliabilityJson { get; set; } = "{}";
    public string CheckMode { get; set; } = "full";
    public int SamplePercent { get; set; } = 100;
    public int JobsSeen { get; set; }
    public int JobsChecked { get; set; }
    public int JobsAccepted { get; set; }
    public int JobsRejected { get; set; }
    public string? DiscoveredVia { get; set; }
}

public class ImportRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? SourceId { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FinishedAt { get; set; }
    public string Status { get; set; } = "running";
    public int Fetched { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Duplicates { get; set; }
    public string? Message { get; set; }
}

public class AutomationWorkflow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public bool Enabled { get; set; }
    public string DefinitionJson { get; set; } = "{}";
}

public class WorkflowExecution
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkflowId { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Status { get; set; } = "queued";
    public string? Error { get; set; }
}

public class Approval
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string TargetType { get; set; } = "";
    public Guid TargetId { get; set; }
    public string Status { get; set; } = "offen";
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
    public string Detail { get; set; } = "";
}

/// <summary>User- und Admin-Aktivität. Indexfelder sind filterbar, Details sind versiegelt.</summary>
public class ActivityEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public string Kind { get; set; } = "";
    public string Source { get; set; } = "api";
    public string? Route { get; set; }
    public string SealCiphertext { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class SystemSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

public class WebhookReceipt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Source { get; set; } = "";
    public string EventId { get; set; } = "";
    public string Type { get; set; } = "";
    public bool Ok { get; set; }
}

public class PageStat
{
    public string Day { get; set; } = "";
    public string Section { get; set; } = "";
    public int Count { get; set; }
}

public class ClickStat
{
    public string Day { get; set; } = "";
    public string Target { get; set; } = "";
    public int Count { get; set; }
}

public class AssistantLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Day { get; set; } = "";
    public string Query { get; set; } = "";
    public int Hits { get; set; }
}

public class JobQueueItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Kind { get; set; } = "";
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "queued";
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTimeOffset AvailableAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LockedUntil { get; set; }
    public string? LockOwner { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public string? Error { get; set; }
}

public class AgentSkill
{
    public string Key { get; set; } = "";
    public string Instructions { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public string ConfigJson { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class AgentQuestion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Agent { get; set; } = "review-jobs";
    public string Status { get; set; } = "offen";
    public string Question { get; set; } = "";
    public string ContextJson { get; set; } = "{}";
    public string? Answer { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
}

public class LlmUsage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Agent { get; set; } = "";
    public string Model { get; set; } = "";
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal EstimatedCostEur { get; set; }
    public bool Ok { get; set; }
    public string? Error { get; set; }
}

public class AgentRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FinishedAt { get; set; }
    public string Agent { get; set; } = "";
    public string Status { get; set; } = "running";
    public int Fetched { get; set; }
    public int Created { get; set; }
    public int Reviewed { get; set; }
    public int Flagged { get; set; }
    public decimal EstimatedCostEur { get; set; }
    public string? Message { get; set; }
}
