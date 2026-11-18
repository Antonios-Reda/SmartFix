using SmartFix.Application.Common.Interfaces;

namespace SmartFix.Application.Common;

/// <summary>
/// Stable, non-sensitive reason codes returned to the frontend when the assistant answers with a fallback
/// (ChatReplyDto.FallbackReason / AssistantProbeDto.FailureCode). The frontend translates them; the backend never sends raw
/// provider messages or secrets to clients. Keep in sync with frontend/src/i18n/locales/*/common.json → support.fallbackReasons.
/// </summary>
public static class AssistantFailureCodes
{
    public const string NotConfigured = "ASSISTANT_NOT_CONFIGURED";
    public const string InvalidKey = "ASSISTANT_INVALID_KEY";
    public const string PermissionDenied = "ASSISTANT_PERMISSION_DENIED";
    public const string ModelNotFound = "ASSISTANT_MODEL_NOT_FOUND";
    public const string RegionNotSupported = "ASSISTANT_REGION_NOT_SUPPORTED";
    public const string InvalidRequest = "ASSISTANT_INVALID_REQUEST";
    public const string RateLimited = "ASSISTANT_RATE_LIMITED";
    public const string QuotaExceeded = "ASSISTANT_QUOTA_EXCEEDED";
    public const string Timeout = "ASSISTANT_TIMEOUT";
    public const string NetworkError = "ASSISTANT_NETWORK_ERROR";
    public const string UpstreamError = "ASSISTANT_UPSTREAM_ERROR";
    public const string EmptyResponse = "ASSISTANT_EMPTY_RESPONSE";
    public const string UnexpectedResponse = "ASSISTANT_UNEXPECTED_RESPONSE";

    public static string? For(GeminiFailure failure) => failure switch
    {
        GeminiFailure.None => null,
        GeminiFailure.NotConfigured => NotConfigured,
        GeminiFailure.InvalidKey => InvalidKey,
        GeminiFailure.PermissionDenied => PermissionDenied,
        GeminiFailure.ModelNotFound => ModelNotFound,
        GeminiFailure.UnsupportedRegion => RegionNotSupported,
        GeminiFailure.InvalidRequest => InvalidRequest,
        GeminiFailure.RateLimited => RateLimited,
        GeminiFailure.QuotaExceeded => QuotaExceeded,
        GeminiFailure.Timeout => Timeout,
        GeminiFailure.Network => NetworkError,
        GeminiFailure.UpstreamError => UpstreamError,
        GeminiFailure.EmptyResponse => EmptyResponse,
        _ => UnexpectedResponse
    };
}
