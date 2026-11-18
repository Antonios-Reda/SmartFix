using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Infrastructure;

public class RateLimitingOptions
{
    public const string Section = "RateLimiting";
    public int GlobalPerMinute { get; set; } = 300;
    public int AuthPerMinute { get; set; } = 10;
    public int ChatPerMinute { get; set; } = 10;
    public int UploadPerMinute { get; set; } = 30;
    public int TrackingPerMinute { get; set; } = 60;
}

public static class RateLimitingSetup
{
    /// <summary>Fixed-window limiters keyed by authenticated account (or IP for anonymous callers).</summary>
    public static IServiceCollection AddSmartFixRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RateLimitingOptions>(configuration.GetSection(RateLimitingOptions.Section));
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => Window(Partition(ctx), Limits(ctx).GlobalPerMinute));
            options.AddPolicy("auth", ctx => Window("auth:" + Ip(ctx), Limits(ctx).AuthPerMinute));
            options.AddPolicy("chat", ctx => Window("chat:" + Partition(ctx), Limits(ctx).ChatPerMinute));
            options.AddPolicy("upload", ctx => Window("upload:" + Partition(ctx), Limits(ctx).UploadPerMinute));
            options.AddPolicy("tracking", ctx => Window("tracking:" + Partition(ctx), Limits(ctx).TrackingPerMinute));
            options.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retry.TotalSeconds).ToString();
                var error = new ApiError(ErrorCodes.RateLimited, "Too many requests. Please wait a moment and try again.", null, context.HttpContext.Items[CorrelationIdMiddleware.ItemKey] as string);
                await context.HttpContext.Response.WriteAsync(JsonSerializer.Serialize(error, new JsonSerializerOptions(JsonSerializerDefaults.Web)), ct);
            };
        });
        return services;
    }

    private static RateLimitingOptions Limits(HttpContext ctx) => ctx.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;

    private static RateLimitPartition<string> Window(string key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions { PermitLimit = Math.Max(1, permits), Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });

    private static string Ip(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static string Partition(HttpContext ctx)
    {
        var sub = ctx.User?.FindFirst("sub")?.Value ?? ctx.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return sub is not null ? "user:" + sub : "ip:" + Ip(ctx);
    }
}
