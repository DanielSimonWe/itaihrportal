namespace Itaihr.Core.Domain;

public static class RoleNames
{
    public const string Administrator = "Administrator";
    public const string Moderator = "Moderator";
    public const string Editor = "Editor";
    public const string User = "User";
    public const string JobSeeker = "JobSeeker";
    public const string Freelancer = "Freelancer";
    public const string CompanyRecruiter = "CompanyRecruiter";
    public const string Provider = "Provider";

    public static readonly string[] All =
    [
        Administrator, Moderator, Editor, User, JobSeeker, Freelancer, CompanyRecruiter, Provider
    ];

    public static readonly string[] Staff = [Administrator, Moderator, Editor];
}

public enum AccountStatus
{
    EmailOpen = 0,
    InReview = 1,
    Verified = 2,
    Question = 3,
    Rejected = 4,
    Locked = 5,
    Deleted = 6
}

public enum CatalogStatus
{
    ImportedUnverified = 0,
    InReview = 1,
    Published = 2,
    Rejected = 3,
    Expired = 4,
    Archived = 5
}

public enum CatalogKind
{
    Job = 1,
    Training = 2,
    Software = 3,
    Ai = 4,
    Provider = 5,
    News = 6,
    Event = 7,
    Project = 8
}

public enum PaymentStatus
{
    Open = 0,
    Pending = 1,
    Paid = 2,
    Cancelled = 3,
    Failed = 4,
    Refunded = 5
}

public enum OrderStatus
{
    New = 0,
    Request = 1,
    Confirmed = 2,
    Paid = 3,
    Active = 4,
    Cancelled = 5
}
