using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartFix.Application.Services;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Filters;

/// <summary>
/// Marks a creation endpoint as idempotent. Clients must send an <c>Idempotency-Key</c> header (≤128 chars, unique per
/// account). A replay with the same key and identical payload returns the original response; the same key with a
/// different payload is rejected (422 IDEMPOTENCY_KEY_REUSED); a concurrent duplicate gets 409 REQUEST_IN_PROGRESS.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class IdempotentAttribute : Attribute, IFilterFactory
{
    public bool IsReusable => false;
    public IFilterMetadata CreateInstance(IServiceProvider serviceProvider) => new IdempotencyFilter(serviceProvider.GetRequiredService<IdempotencyService>());
}

public class IdempotencyFilter : IAsyncActionFilter
{
    public const string HeaderName = "Idempotency-Key";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly IdempotencyService _service;

    public IdempotencyFilter(IdempotencyService service) => _service = service;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        var key = http.Request.Headers[HeaderName].ToString().Trim();
        if (string.IsNullOrEmpty(key) || key.Length > 128 || !key.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ':' or '.'))
            throw new DomainException(ErrorCodes.IdempotencyKeyRequired, "A valid Idempotency-Key header is required for this operation.", 400);

        var endpoint = $"{http.Request.Method} {http.Request.Path}";
        var hash = await ComputeRequestHashAsync(http, context);
        var start = await _service.BeginAsync(key, endpoint, hash, http.RequestAborted);

        if (start.IsReplay)
        {
            http.Response.Headers["Idempotent-Replayed"] = "true";
            context.Result = new ContentResult
            {
                StatusCode = start.Record.ResponseStatusCode ?? 200,
                Content = start.Record.ResponseBody,
                ContentType = "application/json; charset=utf-8"
            };
            return;
        }

        ActionExecutedContext executed;
        try
        {
            executed = await next();
        }
        catch
        {
            await _service.AbandonAsync(start.Record, CancellationToken.None);
            throw;
        }

        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            await _service.AbandonAsync(start.Record, CancellationToken.None);
            return;
        }

        var (status, body) = executed.Result switch
        {
            ObjectResult o => (o.StatusCode ?? 200, o.Value is null ? null : JsonSerializer.Serialize(o.Value, o.Value.GetType(), Json)),
            StatusCodeResult s => (s.StatusCode, null),
            _ => (200, null)
        };
        if (status >= 400) { await _service.AbandonAsync(start.Record, CancellationToken.None); return; }
        await _service.CompleteAsync(start.Record, status, body, CancellationToken.None);
    }

    /// <summary>Hashes the bound action arguments (JSON body or multipart fields + file names/sizes), not raw bytes.</summary>
    private static async Task<string> ComputeRequestHashAsync(HttpContext http, ActionExecutingContext context)
    {
        var sb = new StringBuilder();
        foreach (var (name, value) in context.ActionArguments.OrderBy(a => a.Key, StringComparer.Ordinal))
        {
            if (value is CancellationToken) continue;
            sb.Append(name).Append('=');
            Describe(sb, value);
            sb.Append(';');
        }
        if (http.Request.HasFormContentType && !context.ActionArguments.Values.Any(v => v is IFormCollection or IFormFile or IEnumerable<IFormFile>))
        {
            var form = await http.Request.ReadFormAsync(http.RequestAborted);
            foreach (var kv in form.OrderBy(k => k.Key, StringComparer.Ordinal)) sb.Append(kv.Key).Append(':').Append(kv.Value).Append(',');
            foreach (var f in form.Files) sb.Append(f.Name).Append(':').Append(f.FileName).Append(':').Append(f.Length).Append(',');
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    private static void Describe(StringBuilder sb, object? value)
    {
        switch (value)
        {
            case null: sb.Append("null"); break;
            case IFormFile f: sb.Append(f.FileName).Append(':').Append(f.Length); break;
            case IEnumerable<IFormFile> files: foreach (var f in files) sb.Append(f.FileName).Append(':').Append(f.Length).Append(','); break;
            case IFormCollection form:
                foreach (var kv in form.OrderBy(k => k.Key, StringComparer.Ordinal)) sb.Append(kv.Key).Append(':').Append(kv.Value).Append(',');
                foreach (var f in form.Files) sb.Append(f.Name).Append(':').Append(f.FileName).Append(':').Append(f.Length).Append(',');
                break;
            case string or ValueType: sb.Append(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)); break;
            default:
                var type = value.GetType();
                var hasFiles = type.GetProperties().Any(p => typeof(IFormFile).IsAssignableFrom(p.PropertyType) || typeof(IEnumerable<IFormFile>).IsAssignableFrom(p.PropertyType));
                if (!hasFiles) { sb.Append(JsonSerializer.Serialize(value, type, Json)); break; }
                sb.Append('{');
                foreach (var prop in type.GetProperties().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    sb.Append(prop.Name).Append('=');
                    Describe(sb, prop.GetValue(value));
                    sb.Append(',');
                }
                sb.Append('}');
                break;
        }
    }
}
