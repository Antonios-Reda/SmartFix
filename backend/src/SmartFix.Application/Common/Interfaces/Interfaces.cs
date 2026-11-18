using SmartFix.Application.Common.Models;
using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Application.Common.Interfaces;

/// <summary>Information about the caller of the current request (populated from the validated JWT).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    int Id { get; }
    UserRole Role { get; }
    string? Email { get; }
    /// <summary>Preferred UI language of the caller ("ar" | "en").</summary>
    string Language { get; }
    string? IpAddress { get; }
    string? CorrelationId { get; }
}

public interface IClock
{
    DateTime UtcNow { get; }
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hashedPassword, string providedPassword);
}

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(IAccount account, string language);
    /// <summary>Generates a cryptographically secure random token (URL safe).</summary>
    string GenerateSecureToken(int bytes = 48);
    /// <summary>SHA-256 hash (hex) used to store refresh / reset tokens at rest.</summary>
    string HashToken(string token);
}

public interface IFileStorage
{
    /// <summary>Saves the stream under a random GUID file name and returns the relative storage path.</summary>
    Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default);
    Task<Stream?> OpenReadAsync(string relativePath, CancellationToken ct = default);
    Task DeleteAsync(string relativePath, CancellationToken ct = default);
}

public sealed record ProcessedUpload(string StoragePath, string ContentType, long SizeBytes, string SafeFileName);

public interface IUploadProcessor
{
    /// <summary>Validates (allowlist, size, magic bytes), re-encodes (strips EXIF) and stores an image.</summary>
    Task<ProcessedUpload> ProcessImageAsync(Stream content, string? originalFileName, long length, string folder, CancellationToken ct = default);
    /// <summary>Validates and stores an image or a PDF document.</summary>
    Task<ProcessedUpload> ProcessDocumentAsync(Stream content, string? originalFileName, long length, string folder, CancellationToken ct = default);
}

/// <summary>
/// Thin abstraction over the Gemini generateContent REST call. Implemented by Infrastructure.Ai.GeminiClient; replaced
/// by fakes in tests. Text-only: no tools/function calling, no streaming, no multimodal input.
/// </summary>
public interface IGeminiClient
{
    /// <summary>True when an API key is configured (Gemini:ApiKey / GEMINI_API_KEY). Never exposes the key itself.</summary>
    bool IsConfigured { get; }
    /// <summary>Configured model id (Gemini:Model / GEMINI_MODEL), e.g. gemini-3.5-flash-lite.</summary>
    string ModelName { get; }
    Task<GeminiResponse> GenerateAsync(GeminiRequest request, CancellationToken ct = default);
    /// <summary>Sends a minimal request to verify key/model/connectivity. Used by the admin diagnostics endpoint and CLI.</summary>
    Task<GeminiResponse> ProbeAsync(CancellationToken ct = default);
}

public sealed record GeminiMessage(string Role, string Text);

/// <summary>
/// One generateContent request. Sampling parameters (temperature/topP/topK) are intentionally absent: Google deprecated
/// them starting with Gemini 3.5 Flash-Lite (ignored today, HTTP 400 in future generations). Determinism is driven by
/// the system instruction and, for JSON answers, by responseMimeType=application/json.
/// </summary>
public sealed record GeminiRequest(
    string SystemInstruction,
    IReadOnlyList<GeminiMessage> Messages,
    bool JsonResponse = false,
    int MaxOutputTokens = 1024);

/// <summary>
/// Stable classification of why a Gemini call failed. Mapped to ASSISTANT_* codes for the frontend and logged (without
/// secrets) on the backend. Keep in sync with ChatService.FallbackReason and the frontend locale keys.
/// </summary>
public enum GeminiFailure
{
    None = 0,
    /// <summary>Gemini:ApiKey is empty — the assistant runs in fallback mode by design.</summary>
    NotConfigured,
    /// <summary>HTTP 400 with reason API_KEY_INVALID (or HTTP 401): the key is malformed, revoked or belongs to another product.</summary>
    InvalidKey,
    /// <summary>HTTP 403: key restrictions (IP/referrer/API), leaked-key block, API disabled or billing problem.</summary>
    PermissionDenied,
    /// <summary>HTTP 404: the configured model id does not exist for this API version or does not support generateContent.</summary>
    ModelNotFound,
    /// <summary>HTTP 400 FAILED_PRECONDITION "User location is not supported".</summary>
    UnsupportedRegion,
    /// <summary>Other HTTP 400: unsupported generation parameter or malformed request (a code/config bug, never transient).</summary>
    InvalidRequest,
    /// <summary>HTTP 429 per-minute limit (RPM/TPM) — retried with backoff, usually resolves within a minute.</summary>
    RateLimited,
    /// <summary>HTTP 429 daily quota / spend limit exhausted — retrying does not help until the quota resets.</summary>
    QuotaExceeded,
    /// <summary>No response within Gemini:TimeoutSeconds (after retries).</summary>
    Timeout,
    /// <summary>DNS/TLS/socket failure reaching generativelanguage.googleapis.com (after retries).</summary>
    Network,
    /// <summary>HTTP 5xx from Google (model overloaded / internal error) after retries.</summary>
    UpstreamError,
    /// <summary>HTTP 200 but no text (safety block, recitation, empty candidate, max tokens reached while thinking).</summary>
    EmptyResponse,
    /// <summary>HTTP 200 but the body was not the expected generateContent JSON shape.</summary>
    UnexpectedResponse
}

/// <summary>
/// Result of a Gemini call. <see cref="Error"/> is a short diagnostic (Google status/reason + truncated message) that is safe
/// to log and to show to administrators: the client redacts the API key before building it.
/// </summary>
public sealed record GeminiResponse(
    bool Success,
    string? Text,
    string? Error,
    bool IsTransient = false,
    GeminiFailure Failure = GeminiFailure.None,
    int? HttpStatus = null,
    string? FinishReason = null,
    long LatencyMs = 0,
    GeminiUsage? Usage = null)
{
    public static GeminiResponse Ok(string text, long latencyMs, GeminiUsage? usage = null, string? finishReason = null) =>
        new(true, text, null, false, GeminiFailure.None, 200, finishReason, latencyMs, usage);

    public static GeminiResponse Fail(GeminiFailure failure, string? error, bool transient = false, int? httpStatus = null, string? finishReason = null, long latencyMs = 0) =>
        new(false, null, error, transient, failure, httpStatus, finishReason, latencyMs);
}

/// <summary>Token usage reported by Gemini (usageMetadata). Logged for cost monitoring; never contains content.</summary>
public sealed record GeminiUsage(int PromptTokens, int OutputTokens, int ThoughtTokens, int TotalTokens);

public sealed record ClassificationResult(
    string Category,
    decimal Confidence,
    string ModelVersion,
    string Provider,
    string? Summary = null,
    IReadOnlyList<string>? ClarifyingQuestions = null);

/// <summary>
/// Pluggable maintenance-text classifier. Implementations: Null (returns null), Llm (Gemini), Ml (HTTP adapter to
/// a future model exposing POST /predict — see /ml-model/README.md).
/// </summary>
public interface IServiceClassifier
{
    string ProviderName { get; }
    Task<ClassificationResult?> ClassifyAsync(string text, string language, IReadOnlyList<CategoryOption> categories, CancellationToken ct = default);
}

public sealed record CategoryOption(int Id, string Slug, string NameAr, string NameEn);

/// <summary>Adapter contract for a future externally hosted ML model (HTTP). See ml-model/README.md.</summary>
public interface IMlPredictionApi
{
    Task<MlPrediction?> PredictAsync(string text, string language, CancellationToken ct = default);
}

public sealed record MlPrediction(string Category, decimal Confidence, string ModelVersion);

public interface IRealtimeNotifier
{
    Task NotifyUserAsync(UserRole role, int accountId, string eventName, object payload, CancellationToken ct = default);
    Task NotifyBookingGroupAsync(int bookingId, string eventName, object payload, CancellationToken ct = default);
    Task NotifyTrackingGroupAsync(int bookingId, string eventName, object payload, CancellationToken ct = default);
}

/// <summary>
/// Reversible encryption for sensitive account identifiers stored at rest (technician payout accounts, payout
/// destination snapshots). Implemented with ASP.NET Core Data Protection in the infrastructure layer.
/// </summary>
public interface ISensitiveDataProtector
{
    string Protect(string plaintext);
    /// <summary>Returns null when the ciphertext cannot be read (e.g. the key ring was lost) instead of throwing.</summary>
    string? TryUnprotect(string? ciphertext);
}

public interface IAuditLogger
{
    Task LogAsync(string action, string entityType, object? entityId, object? metadata = null, CancellationToken ct = default);
}

public interface IAccountStatusChecker
{
    /// <summary>Returns the reason the account must be rejected or null when the account is in good standing.</summary>
    Task<string?> GetRejectionCodeAsync(UserRole role, int accountId, CancellationToken ct = default);
    /// <summary>Drops any cached status for the account so a block/unblock/delete takes effect on the very next request.</summary>
    void Invalidate(UserRole role, int accountId);
}

public interface IPaymentProvider
{
    string Name { get; }
    bool Supports(PaymentMethod method);
    /// <summary>Prepares a payment and returns customer-facing instructions.</summary>
    Task<PaymentInstructions> InitiateAsync(PaymentMethod method, decimal amount, string currency, CancellationToken ct = default);
}

public sealed record PaymentInstructions(
    string Provider,
    PaymentMethod Method,
    bool RequiresProofUpload,
    string? BankName,
    string? BankAccountName,
    string? BankAccountNumber,
    string? BankIban,
    string? InstaPayHandle,
    string? RedirectUrl);
