namespace SmartFix.Application.Common.Options;

public class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "SmartFix";
    public string Audience { get; set; } = "SmartFix.Web";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

/// <summary>
/// Configuration section "Gemini" (appsettings.json, .NET User Secrets, or env GEMINI_API_KEY / GEMINI_MODEL /
/// GEMINI_THINKING_LEVEL via EnvironmentAliases). The API key is read only by the backend and never returned to clients.
/// </summary>
public class GeminiOptions
{
    public const string Section = "Gemini";
    public const string DefaultModel = "gemini-3.5-flash-lite";

    public string? ApiKey { get; set; }

    /// <summary>
    /// Model id used by the support chatbot and the LLM classifier. Default: gemini-3.5-flash-lite (stable GA id, see
    /// https://ai.google.dev/gemini-api/docs/models/gemini-3.5-flash-lite). Change it in configuration only — no source
    /// change is needed. Google retires models over time: check https://ai.google.dev/gemini-api/docs/deprecations.
    /// </summary>
    public string Model { get; set; } = DefaultModel;

    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta/";
    public int TimeoutSeconds { get; set; } = 25;
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Gemini 3+ thinking level (minimal | low | medium | high). "minimal" keeps latency and cost lowest for a support
    /// chatbot. Leave empty to use the model default. Ignored automatically for Gemini 1.x/2.x models, which reject it.
    /// </summary>
    public string? ThinkingLevel { get; set; } = "minimal";

    /// <summary>
    /// Upper bound for generated tokens per reply (includes thinking tokens on Gemini 3+). The chat prompt asks for
    /// ≤120 words, so 1024 leaves headroom for the JSON envelope without allowing runaway cost.
    /// </summary>
    public int MaxOutputTokens { get; set; } = 1024;
}

public class ClassifierOptions
{
    public const string Section = "Classifier";
    /// <summary>None | Llm | Ml</summary>
    public string Provider { get; set; } = "Llm";
    public MlOptions Ml { get; set; } = new();

    public class MlOptions
    {
        public string? BaseUrl { get; set; }
        public int TimeoutSeconds { get; set; } = 10;
    }
}

public class StorageOptions
{
    public const string Section = "Storage";
    public string RootPath { get; set; } = "storage/uploads";
    public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;
    public long MaxDocumentBytes { get; set; } = 10 * 1024 * 1024;
    public int MaxImageDimension { get; set; } = 2048;
}

public class SecurityOptions
{
    public const string Section = "Security";
    public string FrontendOrigin { get; set; } = "http://localhost:5173";
    public bool ForceSecureCookies { get; set; }
    public string AccessCookieName { get; set; } = "sf_access";
    public string RefreshCookieName { get; set; } = "sf_refresh";
    public string CsrfCookieName { get; set; } = "XSRF-TOKEN";
    public string CsrfHeaderName { get; set; } = "X-CSRF-Token";
    public int MaxFailedLoginAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    public int PasswordResetTokenMinutes { get; set; } = 30;
    public string PublicBaseUrl { get; set; } = "http://localhost:5173";
}

public class ChatOptions
{
    public const string Section = "Chat";
    public int MaxInputLength { get; set; } = 1000;
    public int MaxMessagesPerHour { get; set; } = 20;
    public int RetentionDays { get; set; } = 30;
    public int HistoryWindow { get; set; } = 12;
}

public class RetentionOptions
{
    public const string Section = "Retention";
    public int LocationLogDays { get; set; } = 7;
    public int ChatDays { get; set; } = 30;
    public int IdempotencyHours { get; set; } = 24;
    public int CleanupIntervalMinutes { get; set; } = 60;
}

public class SeedOptions
{
    public const string Section = "Seed";
    public string? AdminEmail { get; set; }
    public string? AdminPassword { get; set; }
    public string? AdminFullName { get; set; } = "Platform Administrator";
    public bool EnableDemoAccounts { get; set; }
    public string? DemoCustomerEmail { get; set; }
    public string? DemoCustomerPassword { get; set; }
    public string? DemoTechnicianEmail { get; set; }
    public string? DemoTechnicianPassword { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIban { get; set; }
    public string? BankInstructions { get; set; }
    public string? InstaPayHandle { get; set; }
    public string? InstaPayMobile { get; set; }
    public string? InstaPayAccountName { get; set; }
    public string? InstaPayInstructions { get; set; }
    public decimal CommissionRate { get; set; } = 0.10m;
    public decimal UrgentSurchargeRate { get; set; } = 0.10m;
    public int MaxActiveBookingsPerTechnician { get; set; } = 3;
    public double EtaAverageSpeedKmh { get; set; } = 30;
    public decimal MaxQuantity { get; set; } = 1000;
}

public class DatabaseOptions
{
    public const string Section = "Database";
    /// <summary>"SqlServer" (default, production) or "Sqlite" (local evaluation only: schema is created from the model, no migrations, no rowversion enforcement).</summary>
    public string Provider { get; set; } = "SqlServer";
    public bool ApplyMigrationsOnStartup { get; set; }
    public bool SeedOnStartup { get; set; } = true;
    public bool IsSqlite => string.Equals(Provider?.Trim(), "Sqlite", StringComparison.OrdinalIgnoreCase);
}
