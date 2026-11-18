using Serilog.Context;

namespace SmartFix.Api.Infrastructure;

/// <summary>Assigns a correlation id to every request (honours an incoming X-Correlation-Id if it is well-formed).</summary>
public class CorrelationIdMiddleware
{
    public const string ItemKey = "CorrelationId";
    public const string HeaderName = "X-Correlation-Id";
    private readonly RequestDelegate _next;
    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        var id = incoming.Length is > 0 and <= 64 && incoming.All(c => char.IsLetterOrDigit(c) || c == '-') ? incoming : Guid.NewGuid().ToString("N");
        context.Items[ItemKey] = id;
        context.Response.Headers[HeaderName] = id;
        using (LogContext.PushProperty("CorrelationId", id))
        {
            await _next(context);
        }
    }
}
