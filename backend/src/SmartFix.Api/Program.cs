using Microsoft.AspNetCore.DataProtection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Events;
using SmartFix.Api.Cli;
using SmartFix.Api.Filters;
using SmartFix.Api.Hubs;
using SmartFix.Api.Infrastructure;
using SmartFix.Application;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Options;
using SmartFix.Domain.Exceptions;
using SmartFix.Infrastructure;
using SmartFix.Infrastructure.Persistence;
using SmartFix.Infrastructure.Persistence.Seed;

Log.Logger = new LoggerConfiguration().MinimumLevel.Information().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    var isCli = args.Length > 0 && CliCommands.Known.Contains(args[0].ToLowerInvariant());

    builder.Host.UseSerilog((ctx, services, cfg) => cfg
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", "SmartFix.Api")
        .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
        .WriteTo.File(Path.Combine(ctx.Configuration["Logging:Directory"] ?? "logs", "smartfix-.log"), rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14, restrictedToMinimumLevel: LogEventLevel.Information));

    builder.Configuration.AddInMemoryCollection(EnvironmentAliases.Collect());
    var configuration = builder.Configuration;

    // ---------- services
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(configuration);

    // Data-protection keys are not used for auth (JWT + double-submit CSRF) but ASP.NET Core still creates a key ring.
    // Keep it next to the upload root (outside the content root / wwwroot) instead of the OS user profile.
    var dataProtectionPath = configuration["Security:DataProtectionKeysPath"];
    if (string.IsNullOrWhiteSpace(dataProtectionPath))
        dataProtectionPath = Path.GetFullPath(Path.Combine(configuration["Storage:RootPath"] ?? "storage/uploads", "..", "dataprotection-keys"));
    Directory.CreateDirectory(dataProtectionPath);
    builder.Services.AddDataProtection().SetApplicationName("SmartFix").PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, CurrentUser>();
    builder.Services.AddSingleton<AuthCookieService>();
    builder.Services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();
    builder.Services.AddSmartFixRateLimiting(configuration);

    builder.Services.AddControllers(o =>
        {
            o.Filters.Add<ValidationFilter>();
            o.Filters.Add(new ProducesAttribute("application/json"));
        })
        .AddJsonOptions(o =>
        {
            o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        })
        .ConfigureApiBehaviorOptions(o =>
        {
            // Model-binding failures use the same envelope as everything else.
            o.InvalidModelStateResponseFactory = ctx =>
            {
                var errors = ctx.ModelState.Where(kv => kv.Value?.Errors.Count > 0)
                    .ToDictionary(kv => kv.Key.Length > 0 && kv.Key.StartsWith("$.") ? kv.Key[2..] : kv.Key, kv => new[] { "INVALID" });
                var correlationId = ctx.HttpContext.Items[CorrelationIdMiddleware.ItemKey] as string;
                return new BadRequestObjectResult(new ApiError(ErrorCodes.ValidationFailed, "One or more validation errors occurred.", errors, correlationId));
            };
        });

    builder.Services.Configure<FormOptions>(o =>
    {
        o.MultipartBodyLengthLimit = 50 * 1024 * 1024;
        o.ValueLengthLimit = 64 * 1024;
    });
    builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 50 * 1024 * 1024);

    builder.Services.AddSignalR(o =>
    {
        o.EnableDetailedErrors = builder.Environment.IsDevelopment();
        o.MaximumReceiveMessageSize = 32 * 1024;
    }).AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
    // Options are bound lazily from DI so that configuration overrides (tests, env aliases) are always honoured.
    builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<IOptions<JwtOptions>, IOptions<SecurityOptions>>((o, jwtOpts, secOpts) =>
    {
        var jwt = jwtOpts.Value;
        var security = secOpts.Value;
        if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey (env JWT_SIGNING_KEY / Jwt__SigningKey) must be set to a random string of at least 32 characters.");
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = jwt.Issuer,
            ValidateAudience = true, ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub", RoleClaimType = "role"
        };
        o.Events = new JwtBearerEvents
        {
            // The access token lives in an HttpOnly cookie (never in JavaScript-accessible storage).
            OnMessageReceived = ctx =>
            {
                var token = ctx.Request.Cookies[security.AccessCookieName];
                if (!string.IsNullOrEmpty(token)) ctx.Token = token;
                return Task.CompletedTask;
            },
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                if (ctx.Response.HasStarted) return;
                ctx.Response.StatusCode = 401;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                var error = new ApiError(ErrorCodes.Unauthorized, "Authentication is required.", null, ctx.HttpContext.Items[CorrelationIdMiddleware.ItemKey] as string);
                await ctx.Response.WriteAsync(JsonSerializer.Serialize(error, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            },
            OnForbidden = async ctx =>
            {
                ctx.Response.StatusCode = 403;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                var error = new ApiError(ErrorCodes.Forbidden, "You are not allowed to access this resource.", null, ctx.HttpContext.Items[CorrelationIdMiddleware.ItemKey] as string);
                await ctx.Response.WriteAsync(JsonSerializer.Serialize(error, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            }
        };
    });
    builder.Services.AddAuthorization();

    builder.Services.AddCors();
    builder.Services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>().Configure<IOptions<SecurityOptions>>((o, secOpts) =>
        o.AddDefaultPolicy(p => p
            .WithOrigins(secOpts.Value.FrontendOrigin.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithExposedHeaders(CorrelationIdMiddleware.HeaderName, "Idempotent-Replayed", "Retry-After")));

    if (builder.Environment.IsDevelopment())
    {
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo { Title = "SmartFix API", Version = "v1", Description = "Egyptian home-maintenance marketplace API (development only)." });
            c.CustomSchemaIds(t => t.FullName!.Replace("+", "."));
        });
    }

    builder.Services.AddHealthChecks();

    var app = builder.Build();

    // Fail fast on missing secrets (after Build so test/alias configuration overrides are included).
    var jwtOptions = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
    if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey) || jwtOptions.SigningKey.Length < 32)
        throw new InvalidOperationException("Jwt:SigningKey (env JWT_SIGNING_KEY / Jwt__SigningKey) must be set to a random string of at least 32 characters.");

    if (isCli) return await CliCommands.RunAsync(app, args);

    // ---------- startup tasks
    var dbOptions = app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
    if (dbOptions.ApplyMigrationsOnStartup || dbOptions.SeedOnStartup)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (dbOptions.ApplyMigrationsOnStartup)
        {
            if (dbOptions.IsSqlite)
            {
                Log.Warning("Database provider is SQLite (evaluation mode): creating schema from the model instead of running migrations.");
                await db.Database.EnsureCreatedAsync();
            }
            else
            {
                Log.Information("Applying pending migrations…");
                await db.Database.MigrateAsync();
            }
        }
        if (dbOptions.SeedOnStartup)
        {
            if (await db.Database.CanConnectAsync())
                await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
            else
                Log.Warning("Database is not reachable; seeding skipped.");
        }
    }

    // ---------- pipeline
    app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto });
    app.UseMiddleware<SecurityHeadersMiddleware>();
    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseSerilogRequestLogging(o =>
    {
        o.GetLevel = (ctx, _, ex) => ex is not null || ctx.Response.StatusCode >= 500 ? LogEventLevel.Error : ctx.Response.StatusCode >= 400 ? LogEventLevel.Warning : LogEventLevel.Information;
        o.EnrichDiagnosticContext = (diag, ctx) =>
        {
            diag.Set("ClientIp", ctx.Connection.RemoteIpAddress?.ToString());
            diag.Set("UserId", ctx.User?.FindFirst("sub")?.Value);
            diag.Set("Role", ctx.User?.FindFirst("role")?.Value);
        };
    });
    app.UseMiddleware<ExceptionHandlingMiddleware>();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "SmartFix API v1"));
    }
    else
    {
        app.UseHsts();
    }

    // Production container: the built SPA is copied to wwwroot and served by the API (same origin → no CORS needed).
    var serveSpa = Directory.Exists(Path.Combine(app.Environment.ContentRootPath, "wwwroot")) && File.Exists(Path.Combine(app.Environment.ContentRootPath, "wwwroot", "index.html"));
    if (serveSpa)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = ctx =>
            {
                var isHashedAsset = ctx.File.Name.Contains('-') && ctx.Context.Request.Path.StartsWithSegments("/assets");
                ctx.Context.Response.Headers.CacheControl = isHashedAsset ? "public, max-age=31536000, immutable" : "no-cache";
            }
        });
    }

    app.UseRouting();
    app.UseCors();
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseMiddleware<CsrfMiddleware>();
    app.UseMiddleware<AccountStatusMiddleware>();
    app.UseAuthorization();

    app.MapControllers();
    app.MapHub<ChatHub>("/hubs/chat");
    app.MapHub<TrackingHub>("/hubs/tracking");
    app.MapHub<NotificationsHub>("/hubs/notifications");
    app.MapHealthChecks("/health").AllowAnonymous();
    if (serveSpa) app.MapFallbackToFile("index.html");

    Log.Information("SmartFix API starting (environment: {Env})", app.Environment.EnvironmentName);
    var gemini = app.Services.GetRequiredService<IOptions<GeminiOptions>>().Value;
    if (string.IsNullOrWhiteSpace(gemini.ApiKey))
        Log.Warning("Support assistant: DISABLED (Gemini:ApiKey / GEMINI_API_KEY not set) — the chatbot answers with a fallback message. Model configured: {Model}", gemini.Model);
    else
        Log.Information("Support assistant: ENABLED (model {Model}, thinking {Thinking}, timeout {Timeout}s, retries {Retries}); key length {KeyLength} chars", gemini.Model, string.IsNullOrWhiteSpace(gemini.ThinkingLevel) ? "default" : gemini.ThinkingLevel, gemini.TimeoutSeconds, gemini.MaxRetries, gemini.ApiKey.Trim().Length);
    await app.RunAsync();
    return 0;
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "SmartFix API terminated unexpectedly");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>Exposed for WebApplicationFactory in integration tests.</summary>
public partial class Program { }
