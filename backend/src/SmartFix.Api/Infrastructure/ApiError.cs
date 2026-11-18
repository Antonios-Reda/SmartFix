namespace SmartFix.Api.Infrastructure;

/// <summary>Stable error envelope returned by every failing endpoint. Codes are translated by the frontend.</summary>
public sealed record ApiError(string Code, string Message, object? Details, string? CorrelationId);
