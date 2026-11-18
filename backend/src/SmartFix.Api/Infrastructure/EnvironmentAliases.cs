namespace SmartFix.Api.Infrastructure;

/// <summary>
/// Maps friendly environment variable names (used in .env / docker-compose) onto the hierarchical configuration keys.
/// Standard ASP.NET Core names (e.g. Jwt__SigningKey) keep working; an explicit alias wins over appsettings values.
/// </summary>
public static class EnvironmentAliases
{
    private static readonly (string Env, string Key)[] Map =
    {
        ("DB_CONNECTION_STRING", "ConnectionStrings:Default"),
        ("DB_PROVIDER", "Database:Provider"),
        ("JWT_SIGNING_KEY", "Jwt:SigningKey"),
        ("JWT_ISSUER", "Jwt:Issuer"),
        ("JWT_AUDIENCE", "Jwt:Audience"),
        ("FRONTEND_ORIGIN", "Security:FrontendOrigin"),
        ("PUBLIC_BASE_URL", "Security:PublicBaseUrl"),
        ("FORCE_SECURE_COOKIES", "Security:ForceSecureCookies"),
        ("STORAGE_ROOT", "Storage:RootPath"),
        ("GEMINI_API_KEY", "Gemini:ApiKey"),
        ("GEMINI_MODEL", "Gemini:Model"),
        ("GEMINI_THINKING_LEVEL", "Gemini:ThinkingLevel"),
        ("CLASSIFIER_PROVIDER", "Classifier:Provider"),
        ("ML_SERVICE_URL", "Classifier:Ml:BaseUrl"),
        ("ADMIN_EMAIL", "Seed:AdminEmail"),
        ("ADMIN_PASSWORD", "Seed:AdminPassword"),
        ("ADMIN_FULL_NAME", "Seed:AdminFullName"),
        ("ENABLE_DEMO_ACCOUNTS", "Seed:EnableDemoAccounts"),
        ("DEMO_CUSTOMER_EMAIL", "Seed:DemoCustomerEmail"),
        ("DEMO_CUSTOMER_PASSWORD", "Seed:DemoCustomerPassword"),
        ("DEMO_TECHNICIAN_EMAIL", "Seed:DemoTechnicianEmail"),
        ("DEMO_TECHNICIAN_PASSWORD", "Seed:DemoTechnicianPassword"),
        ("PLATFORM_BANK_NAME", "Seed:BankName"),
        ("PLATFORM_BANK_ACCOUNT_NAME", "Seed:BankAccountName"),
        ("PLATFORM_BANK_ACCOUNT_NUMBER", "Seed:BankAccountNumber"),
        ("PLATFORM_BANK_IBAN", "Seed:BankIban"),
        ("PLATFORM_BANK_INSTRUCTIONS", "Seed:BankInstructions"),
        ("PLATFORM_INSTAPAY_HANDLE", "Seed:InstaPayHandle"),
        ("PLATFORM_INSTAPAY_MOBILE", "Seed:InstaPayMobile"),
        ("PLATFORM_INSTAPAY_ACCOUNT_NAME", "Seed:InstaPayAccountName"),
        ("PLATFORM_INSTAPAY_INSTRUCTIONS", "Seed:InstaPayInstructions"),
        ("APPLY_MIGRATIONS_ON_STARTUP", "Database:ApplyMigrationsOnStartup"),
        ("SEED_ON_STARTUP", "Database:SeedOnStartup"),
        ("LOG_DIRECTORY", "Logging:Directory"),
    };

    public static IDictionary<string, string?> Collect()
    {
        var values = new Dictionary<string, string?>();
        foreach (var (env, key) in Map)
        {
            var value = Environment.GetEnvironmentVariable(env);
            if (!string.IsNullOrWhiteSpace(value)) values[key] = value;
        }
        return values;
    }
}
