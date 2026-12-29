namespace Itaihr.Core;

public sealed class AppOptions
{
    public string EnvironmentName { get; set; } = "development";
    public string PublicBaseUrl { get; set; } = "http://localhost:8002";
    public string DatabaseProvider { get; set; } = "sqlite";
    public string ConnectionString { get; set; } = "";
    public string SecretKey { get; set; } = "";
    public int SessionTtlHours { get; set; } = 12;
    public int AdminSessionTtlHours { get; set; } = 2;
    public int EncryptionKeyVersion { get; set; } = 1;
    public Dictionary<int, string> EncryptionKeys { get; set; } = [];
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUser { get; set; }
    public string? SmtpPassword { get; set; }
    public string? SmtpFrom { get; set; }
    public string SmtpFromName { get; set; } = "ITAIHR";
    public string SupportEmail { get; set; } = "kontakt@itaihr.com";
    public string? AdminEmail { get; set; }
    public string? OpsNotifyEmail { get; set; }
    public string FrontendRoot { get; set; } = "";
    public string CatalogRoot { get; set; } = "";
    public string MailDropPath { get; set; } = "";
    public string AuditKeyDirectory { get; set; } = "";
    public int AuditUnlockMinutes { get; set; } = 15;
    public int LoginRateLimit { get; set; } = 10;
    public int RequestRateLimit { get; set; } = 120;
    public int PublicWriteRateLimit { get; set; } = 30;
    public int PublicWriteBodyLimit { get; set; } = 32_768;
    public bool IsDevelopment => EnvironmentName.Equals("development", StringComparison.OrdinalIgnoreCase);
    public bool IsProduction => EnvironmentName.Equals("production", StringComparison.OrdinalIgnoreCase);
    public bool MailEnabled => !string.IsNullOrWhiteSpace(SmtpHost) && !string.IsNullOrWhiteSpace(SmtpFrom);
    public string? PayPalClientId { get; set; }
    public string? PayPalSecret { get; set; }
    public string PayPalEnv { get; set; } = "sandbox";
    public string? PayPalWebhookId { get; set; }
    public string? StripeSecretKey { get; set; }
    public string? StripePublishableKey { get; set; }
    public string? StripeWebhookSecret { get; set; }
    public string? StripeTaxCode { get; set; }
    public bool PaymentsLiveApproved { get; set; }
    public bool PayPalConfigured => !string.IsNullOrWhiteSpace(PayPalClientId) && !string.IsNullOrWhiteSpace(PayPalSecret);
    public bool PayPalSandboxReady => PayPalConfigured && !PayPalEnv.Equals("live", StringComparison.OrdinalIgnoreCase);
    public bool PayPalLiveReady => PayPalConfigured && PayPalEnv.Equals("live", StringComparison.OrdinalIgnoreCase) && PaymentsLiveApproved && !IsDevelopment;
    public bool PayPalCheckoutEnabled => PayPalSandboxReady || PayPalLiveReady;
    public string PayPalApiBase => PayPalLiveReady ? "https://api-m.paypal.com" : "https://api-m.sandbox.paypal.com";
    public bool StripeConfigured => !string.IsNullOrWhiteSpace(StripeSecretKey);
    public bool StripeLiveKey => StripeSecretKey?.StartsWith("sk_live_", StringComparison.Ordinal) == true
                                 || StripeSecretKey?.StartsWith("rk_live_", StringComparison.Ordinal) == true;
    public bool StripeTestKey => StripeSecretKey?.StartsWith("sk_test_", StringComparison.Ordinal) == true
                                 || StripeSecretKey?.StartsWith("rk_test_", StringComparison.Ordinal) == true;
    public bool StripeSandboxReady => StripeConfigured && StripeTestKey;
    public bool StripeLiveReady => StripeConfigured && StripeLiveKey && PaymentsLiveApproved && !IsDevelopment;
    public bool StripeCheckoutEnabled => StripeSandboxReady || StripeLiveReady;
    public bool PaymentsEnabled => PayPalCheckoutEnabled || StripeCheckoutEnabled;
    public string LlmProvider { get; set; } = "none";
    public string? LlmBaseUrl { get; set; }
    public string? LlmApiKey { get; set; }
    public string? LlmModel { get; set; }
    public decimal LlmMonthlyBudgetEur { get; set; }
    public int LlmTimeoutSeconds { get; set; } = 20;
    public bool LlmEnabled =>
        !LlmProvider.Equals("none", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(LlmBaseUrl)
        && !string.IsNullOrWhiteSpace(LlmApiKey)
        && !string.IsNullOrWhiteSpace(LlmModel);

    public void ValidateOrThrow()
    {
        if (string.IsNullOrWhiteSpace(SecretKey) || SecretKey.Length < 32)
            throw new InvalidOperationException("SECRET_KEY fehlt oder ist zu kurz.");
        if (!EncryptionKeys.ContainsKey(EncryptionKeyVersion) || EncryptionKeys[EncryptionKeyVersion].Length < 32)
            throw new InvalidOperationException("ENCRYPTION_KEY fehlt oder ist zu kurz.");
        if (string.IsNullOrWhiteSpace(ConnectionString))
            throw new InvalidOperationException("Datenbankverbindung fehlt.");
        if (!IsDevelopment && DatabaseProvider.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("SQLite ist nur in Development zulässig.");
        if (!IsDevelopment && DatabaseProvider.Equals("npgsql", StringComparison.OrdinalIgnoreCase)
            && !ConnectionString.Contains("SSL Mode", StringComparison.OrdinalIgnoreCase)
            && !ConnectionString.Contains("Ssl Mode", StringComparison.OrdinalIgnoreCase)
            && !ConnectionString.Contains("sslmode", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("PostgreSQL muss in Test/Stage/Prod verschlüsselt verbunden werden.");
    }
}
