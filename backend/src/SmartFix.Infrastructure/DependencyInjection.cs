using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Options;
using SmartFix.Application.Services;
using SmartFix.Infrastructure.Ai;
using SmartFix.Infrastructure.BackgroundServices;
using SmartFix.Infrastructure.Identity;
using SmartFix.Infrastructure.Payments;
using SmartFix.Infrastructure.Persistence;
using SmartFix.Infrastructure.Persistence.Seed;
using SmartFix.Infrastructure.Security;
using SmartFix.Infrastructure.Services;
using SmartFix.Infrastructure.Storage;

namespace SmartFix.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers persistence, identity primitives, storage, AI, payments and background jobs.
    /// <paramref name="configureDb"/> lets tests swap SQL Server for SQLite in-memory.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, Action<DbContextOptionsBuilder>? configureDb = null)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.Section));
        services.Configure<GeminiOptions>(configuration.GetSection(GeminiOptions.Section));
        services.Configure<ClassifierOptions>(configuration.GetSection(ClassifierOptions.Section));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.Section));
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.Section));
        services.Configure<ChatOptions>(configuration.GetSection(ChatOptions.Section));
        services.Configure<RetentionOptions>(configuration.GetSection(RetentionOptions.Section));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.Section));
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.Section));

        services.AddDbContext<AppDbContext>(options =>
        {
            if (configureDb is not null) { configureDb(options); return; }
            var cs = configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(cs))
                throw new InvalidOperationException("ConnectionStrings:Default is not configured (set DB_CONNECTION_STRING or ConnectionStrings__Default).");
            var dbOptions = configuration.GetSection(DatabaseOptions.Section).Get<DatabaseOptions>() ?? new DatabaseOptions();
            if (dbOptions.IsSqlite)
            {
                // Local evaluation mode (no SQL Server available). Not for production: schema comes from EnsureCreated,
                // decimals are stored as REAL and rowversion concurrency tokens are not enforced by SQLite.
                options.UseSqlite(cs, sqlite => sqlite.CommandTimeout(60));
                return;
            }
            options.UseSqlServer(cs, sql =>
            {
                sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
                sql.CommandTimeout(60);
                sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            });
        });
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<DbSeeder>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, PasswordHasherAdapter>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IHostEnvironmentInfo, HostEnvironmentInfo>();
        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddSingleton<ISensitiveDataProtector, DataProtectionSensitiveDataProtector>();
        services.AddScoped<IAccountStatusChecker, AccountStatusChecker>();
        services.AddSingleton<IEmailSender, LoggingEmailSender>();

        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IUploadProcessor, UploadProcessor>();

        services.AddHttpClient<IGeminiClient, GeminiClient>();
        services.AddHttpClient<IMlPredictionApi, HttpMlPredictionApi>();
        services.AddScoped<IServiceClassifier>(sp =>
        {
            var provider = sp.GetRequiredService<IOptions<ClassifierOptions>>().Value.Provider?.Trim();
            return provider?.ToLowerInvariant() switch
            {
                "none" => new NullServiceClassifier(),
                "ml" => new MlServiceClassifier(sp.GetRequiredService<IMlPredictionApi>()),
                _ => ActivatorUtilities.CreateInstance<LlmServiceClassifier>(sp)
            };
        });

        services.AddScoped<IPaymentProvider, ManualPaymentProvider>();
        // GatewayPaymentProviderStub is documentation only; register a real gateway implementation here when available.

        services.AddHostedService<RetentionCleanupService>();
        return services;
    }
}
