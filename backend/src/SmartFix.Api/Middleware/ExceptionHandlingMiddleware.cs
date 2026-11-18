using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Infrastructure;

/// <summary>Converts every exception into the stable error envelope. Stack traces are never returned to clients.</summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly JsonSerializerOptions _json;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
        _json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            var correlationId = context.Items[CorrelationIdMiddleware.ItemKey] as string;
            var (status, error) = Map(ex, correlationId);
            if (status >= 500) _logger.LogError(ex, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
            else if (status is 401 or 403 or 409 or 423) _logger.LogWarning("{Code} for {Method} {Path}: {Message}", error.Code, context.Request.Method, context.Request.Path, ex.Message);
            else _logger.LogInformation("{Code} for {Method} {Path}", error.Code, context.Request.Method, context.Request.Path);

            context.Response.Clear();
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            if (correlationId is not null) context.Response.Headers[CorrelationIdMiddleware.HeaderName] = correlationId;
            await context.Response.WriteAsync(JsonSerializer.Serialize(error, _json));
        }
    }

    public static (int Status, ApiError Error) Map(Exception ex, string? correlationId) => ex switch
    {
        ValidationFailedException v => (400, new ApiError(v.Code, v.Message, v.Errors, correlationId)),
        DomainException d => (d.StatusCode, new ApiError(d.Code, d.Message, d.Details, correlationId)),
        DbUpdateConcurrencyException => (409, new ApiError(ErrorCodes.ConcurrencyConflict, "The record was modified by someone else. Please reload and try again.", null, correlationId)),
        DbUpdateException dbEx when IsUniqueViolation(dbEx) => (409, new ApiError(ErrorCodes.Conflict, "A conflicting record already exists.", null, correlationId)),
        BadHttpRequestException b => (b.StatusCode, new ApiError(b.StatusCode == 413 ? ErrorCodes.FileTooLarge : ErrorCodes.ValidationFailed, b.StatusCode == 413 ? "The request body is too large." : "The request could not be processed.", null, correlationId)),
        OperationCanceledException => (499, new ApiError("REQUEST_CANCELLED", "The request was cancelled.", null, correlationId)),
        _ => (500, new ApiError(ErrorCodes.ServerError, "An unexpected error occurred.", null, correlationId))
    };

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        var msg = ex.InnerException?.Message ?? ex.Message;
        return msg.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) || msg.Contains("duplicate key", StringComparison.OrdinalIgnoreCase);
    }
}
