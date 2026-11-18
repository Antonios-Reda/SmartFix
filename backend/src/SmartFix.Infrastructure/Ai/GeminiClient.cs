using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Options;

namespace SmartFix.Infrastructure.Ai;

/// <summary>
/// Typed HttpClient for the Google AI Studio Gemini REST API (POST {BaseUrl}models/{model}:generateContent, API v1beta).
/// No Google SDK is used, so there is no package to upgrade when the model changes: the model id is pure configuration.
///
/// Request rules applied for Gemini 3.x models (gemini-3.5-flash-lite is the default):
/// - no sampling parameters (temperature/topP/topK are deprecated and ignored since 3.5 Flash-Lite; 400 in future models);
/// - generationConfig.thinkingConfig.thinkingLevel from Gemini:ThinkingLevel (skipped for 1.x/2.x models, which reject it);
/// - contents must start with a user turn and END with a user turn (a trailing "model" turn is a prefill → HTTP 400),
///   and consecutive same-role turns are merged;
/// - responseMimeType=application/json when the caller expects JSON.
///
/// Failure handling: Google's error envelope ({"error":{"code","message","status","details"}}) is parsed and mapped to a
/// <see cref="GeminiFailure"/>; only per-minute rate limits, 5xx, timeouts and network errors are retried (backoff + jitter,
/// Retry-After honoured). Diagnostics are logged without the key, without prompts and without replies.
/// PRIVACY: free-tier Google AI Studio usage may allow Google to use submitted prompts to improve its products; callers
/// must only send the minimum, non-personal information.
/// </summary>
public class GeminiClient : IGeminiClient
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    private static readonly Regex LegacyModel = new(@"^gemini-[12]\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly string[] ThinkingLevels = { "minimal", "low", "medium", "high" };

    private readonly HttpClient _http;
    private readonly GeminiOptions _options;
    private readonly ILogger<GeminiClient> _logger;

    public GeminiClient(HttpClient http, IOptions<GeminiOptions> options, ILogger<GeminiClient> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl) ? "https://generativelanguage.googleapis.com/v1beta/" : _options.BaseUrl;
        if (!baseUrl.EndsWith('/')) baseUrl += "/";
        _http.BaseAddress = new Uri(baseUrl);
        _http.Timeout = TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 5, 120));
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);
    public string ModelName => string.IsNullOrWhiteSpace(_options.Model) ? GeminiOptions.DefaultModel : _options.Model.Trim();

    public Task<GeminiResponse> ProbeAsync(CancellationToken ct = default) =>
        GenerateAsync(new GeminiRequest("You are a connectivity probe for a server. Reply with exactly the single word: OK",
            new[] { new GeminiMessage("user", "ping") }, JsonResponse: false, MaxOutputTokens: 64), ct);

    public async Task<GeminiResponse> GenerateAsync(GeminiRequest request, CancellationToken ct = default)
    {
        if (!IsConfigured) return GeminiResponse.Fail(GeminiFailure.NotConfigured, "Gemini:ApiKey is not configured.");

        var payload = BuildPayload(request);
        var attempts = Math.Max(1, _options.MaxRetries);
        var stopwatch = Stopwatch.StartNew();
        GeminiResponse? last = null;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Post, $"models/{ModelName}:generateContent");
                message.Headers.Add("x-goog-api-key", _options.ApiKey);
                message.Content = JsonContent.Create(payload, options: JsonOpts);
                using var response = await _http.SendAsync(message, ct);
                var body = await response.Content.ReadAsStringAsync(ct);

                if (response.IsSuccessStatusCode)
                    return ParseSuccess(body, stopwatch.ElapsedMilliseconds);

                last = ClassifyHttpFailure((int)response.StatusCode, body, stopwatch.ElapsedMilliseconds);
                _logger.LogWarning("Gemini {Model} request failed: {Failure} HTTP {Status} ({Detail}) attempt {Attempt}/{Max}", ModelName, last.Failure, (int)response.StatusCode, last.Error, attempt, attempts);
                if (!last.IsTransient) return last;
                if (attempt < attempts) await Task.Delay(Backoff(attempt, response.Headers.RetryAfter?.Delta), ct);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                last = GeminiResponse.Fail(GeminiFailure.Timeout, $"No response within {_http.Timeout.TotalSeconds:0}s.", transient: true, latencyMs: stopwatch.ElapsedMilliseconds);
                _logger.LogWarning("Gemini {Model} request timed out after {Timeout}s (attempt {Attempt}/{Max})", ModelName, _http.Timeout.TotalSeconds, attempt, attempts);
                if (attempt < attempts) await Task.Delay(Backoff(attempt, null), ct);
            }
            catch (HttpRequestException ex)
            {
                last = GeminiResponse.Fail(GeminiFailure.Network, Redact(ex.Message), transient: true, latencyMs: stopwatch.ElapsedMilliseconds);
                _logger.LogWarning("Gemini {Model} network error: {Detail} (attempt {Attempt}/{Max})", ModelName, last.Error, attempt, attempts);
                if (attempt < attempts) await Task.Delay(Backoff(attempt, null), ct);
            }
        }
        return last ?? GeminiResponse.Fail(GeminiFailure.UpstreamError, "unavailable", transient: true, latencyMs: stopwatch.ElapsedMilliseconds);
    }

    // ------------------------------------------------------------------ request

    private object BuildPayload(GeminiRequest request)
    {
        var contents = NormalizeTurns(request.Messages)
            .Select(m => new { role = m.Role, parts = new[] { new { text = m.Text } } })
            .ToArray();

        var generationConfig = new Dictionary<string, object>
        {
            ["maxOutputTokens"] = Math.Clamp(request.MaxOutputTokens, 16, 65536),
            ["responseMimeType"] = request.JsonResponse ? "application/json" : "text/plain"
        };
        var thinking = ThinkingLevelFor(ModelName);
        if (thinking is not null) generationConfig["thinkingConfig"] = new { thinkingLevel = thinking };

        return new
        {
            systemInstruction = new { parts = new[] { new { text = request.SystemInstruction } } },
            contents,
            generationConfig,
            safetySettings = new[]
            {
                new { category = "HARM_CATEGORY_HARASSMENT", threshold = "BLOCK_MEDIUM_AND_ABOVE" },
                new { category = "HARM_CATEGORY_HATE_SPEECH", threshold = "BLOCK_MEDIUM_AND_ABOVE" },
                new { category = "HARM_CATEGORY_SEXUALLY_EXPLICIT", threshold = "BLOCK_MEDIUM_AND_ABOVE" },
                new { category = "HARM_CATEGORY_DANGEROUS_CONTENT", threshold = "BLOCK_MEDIUM_AND_ABOVE" }
            }
        };
    }

    /// <summary>
    /// thinkingLevel is only valid for Gemini 3+ models ("use with earlier models results in an error"), so it is sent
    /// only when configured with a known value and the model is not a 1.x/2.x id.
    /// </summary>
    internal string? ThinkingLevelFor(string model)
    {
        var level = _options.ThinkingLevel?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(level) || !ThinkingLevels.Contains(level)) return null;
        return LegacyModel.IsMatch(model) ? null : level;
    }

    /// <summary>
    /// Gemini requires the conversation to start with a user turn and to end with a user turn (a final model turn counts
    /// as a prefill and is rejected since Gemini 3.5 Flash-Lite). Leading model turns (the stored greeting) and trailing
    /// model turns are dropped, consecutive same-role turns are merged, and blank turns are skipped.
    /// </summary>
    internal static IReadOnlyList<GeminiMessage> NormalizeTurns(IReadOnlyList<GeminiMessage> messages)
    {
        var result = new List<GeminiMessage>();
        foreach (var m in messages)
        {
            if (string.IsNullOrWhiteSpace(m.Text)) continue;
            var role = string.Equals(m.Role, "model", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
            if (result.Count == 0 && role == "model") continue;
            if (result.Count > 0 && result[^1].Role == role)
                result[^1] = result[^1] with { Text = result[^1].Text + "\n\n" + m.Text };
            else
                result.Add(new GeminiMessage(role, m.Text));
        }
        while (result.Count > 0 && result[^1].Role == "model") result.RemoveAt(result.Count - 1);
        return result;
    }

    // ------------------------------------------------------------------ responses

    private GeminiResponse ParseSuccess(string body, long latencyMs)
    {
        GenerateContentResponse? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<GenerateContentResponse>(body, JsonOpts);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning("Gemini {Model} returned a non-JSON success body ({Length} bytes): {Error}", ModelName, body.Length, ex.Message);
            return GeminiResponse.Fail(GeminiFailure.UnexpectedResponse, "Response body was not valid JSON.", latencyMs: latencyMs);
        }
        if (parsed is null) return GeminiResponse.Fail(GeminiFailure.UnexpectedResponse, "Empty response body.", latencyMs: latencyMs);

        var candidate = parsed.Candidates?.FirstOrDefault();
        var usage = parsed.UsageMetadata is { } u ? new GeminiUsage(u.PromptTokenCount, u.CandidatesTokenCount, u.ThoughtsTokenCount, u.TotalTokenCount) : null;
        // Gemini 3 may return "thought" parts when thoughts are requested; only non-thought text parts form the answer.
        var text = string.Concat(candidate?.Content?.Parts?.Where(p => p.Thought != true && p.Text is not null).Select(p => p.Text) ?? Array.Empty<string>());
        if (string.IsNullOrWhiteSpace(text))
        {
            var reason = parsed.PromptFeedback?.BlockReason is { } blocked ? $"prompt blocked: {blocked}" : candidate?.FinishReason ?? "no candidates";
            _logger.LogWarning("Gemini {Model} returned no text ({Reason})", ModelName, reason);
            return GeminiResponse.Fail(GeminiFailure.EmptyResponse, reason, httpStatus: 200, finishReason: candidate?.FinishReason ?? parsed.PromptFeedback?.BlockReason, latencyMs: latencyMs);
        }
        if (candidate?.FinishReason is { } finish && finish != "STOP")
            _logger.LogInformation("Gemini {Model} finished with {FinishReason} (answer may be truncated)", ModelName, finish);
        _logger.LogDebug("Gemini {Model} ok in {Latency} ms (prompt {Prompt}, output {Output}, thoughts {Thoughts} tokens)", ModelName, latencyMs, usage?.PromptTokens, usage?.OutputTokens, usage?.ThoughtTokens);
        return GeminiResponse.Ok(text, latencyMs, usage, candidate?.FinishReason);
    }

    /// <summary>Maps an HTTP error + Google error envelope to a stable failure kind with a sanitized diagnostic.</summary>
    internal GeminiResponse ClassifyHttpFailure(int status, string? body, long latencyMs)
    {
        var error = ParseError(body);
        var googleStatus = error?.Status ?? string.Empty;
        var reason = error?.Reason ?? string.Empty;
        var messageText = error?.Message ?? string.Empty;
        var detail = Redact(string.Join(" ", new[] { googleStatus, reason.Length > 0 ? $"[{reason}]" : null, Truncate(messageText, 200) }.Where(x => !string.IsNullOrWhiteSpace(x))));
        if (detail.Length == 0) detail = $"HTTP {status}";

        GeminiFailure failure;
        var transient = false;
        switch (status)
        {
            case 400 when reason.Equals("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase) || messageText.Contains("API key not valid", StringComparison.OrdinalIgnoreCase) || messageText.Contains("API key expired", StringComparison.OrdinalIgnoreCase):
            case 401:
                failure = GeminiFailure.InvalidKey; break;
            case 400 when googleStatus.Equals("FAILED_PRECONDITION", StringComparison.OrdinalIgnoreCase) && messageText.Contains("location", StringComparison.OrdinalIgnoreCase):
                failure = GeminiFailure.UnsupportedRegion; break;
            case 400:
                failure = GeminiFailure.InvalidRequest; break;
            case 403:
                failure = GeminiFailure.PermissionDenied; break;
            case 404:
                failure = GeminiFailure.ModelNotFound; break;
            case 429:
                var daily = error?.QuotaIds.Any(q => q.Contains("PerDay", StringComparison.OrdinalIgnoreCase)) == true
                            || messageText.Contains("billing", StringComparison.OrdinalIgnoreCase)
                            || messageText.Contains("per day", StringComparison.OrdinalIgnoreCase);
                failure = daily ? GeminiFailure.QuotaExceeded : GeminiFailure.RateLimited;
                transient = !daily;
                break;
            case >= 500:
                failure = GeminiFailure.UpstreamError; transient = true; break;
            default:
                failure = GeminiFailure.UnexpectedResponse; break;
        }
        return GeminiResponse.Fail(failure, detail, transient, status, latencyMs: latencyMs);
    }

    private static GoogleError? ParseError(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("error", out var err) || err.ValueKind != JsonValueKind.Object) return null;
            var result = new GoogleError
            {
                Message = err.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null,
                Status = err.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null
            };
            if (err.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array)
            {
                foreach (var d in details.EnumerateArray())
                {
                    if (result.Reason is null && d.TryGetProperty("reason", out var r) && r.ValueKind == JsonValueKind.String) result.Reason = r.GetString();
                    if (d.TryGetProperty("violations", out var v) && v.ValueKind == JsonValueKind.Array)
                        foreach (var violation in v.EnumerateArray())
                            if (violation.TryGetProperty("quotaId", out var q) && q.ValueKind == JsonValueKind.String && q.GetString() is { } id) result.QuotaIds.Add(id);
                }
            }
            return result;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Removes the configured API key (and key-like query strings) from any text that might be logged or returned.</summary>
    private string Redact(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var cleaned = Regex.Replace(text, @"key=[^&\s]+", "key=[redacted]", RegexOptions.IgnoreCase);
        if (!string.IsNullOrEmpty(_options.ApiKey)) cleaned = cleaned.Replace(_options.ApiKey, "[redacted]", StringComparison.Ordinal);
        return cleaned;
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max] + "…";

    private static TimeSpan Backoff(int attempt, TimeSpan? retryAfter)
    {
        if (retryAfter is { } ra && ra > TimeSpan.Zero && ra < TimeSpan.FromSeconds(30)) return ra;
        var baseMs = 500 * Math.Pow(2, attempt - 1);
        return TimeSpan.FromMilliseconds(baseMs + Random.Shared.Next(0, 250));
    }

    private sealed class GoogleError
    {
        public string? Message { get; set; }
        public string? Status { get; set; }
        public string? Reason { get; set; }
        public List<string> QuotaIds { get; } = new();
    }

    private sealed class GenerateContentResponse
    {
        public List<Candidate>? Candidates { get; set; }
        public PromptFeedbackInfo? PromptFeedback { get; set; }
        public UsageInfo? UsageMetadata { get; set; }
    }
    private sealed class Candidate { public ContentInfo? Content { get; set; } public string? FinishReason { get; set; } }
    private sealed class ContentInfo { public List<Part>? Parts { get; set; } }
    private sealed class Part { public string? Text { get; set; } public bool? Thought { get; set; } }
    private sealed class PromptFeedbackInfo { public string? BlockReason { get; set; } }
    private sealed class UsageInfo { public int PromptTokenCount { get; set; } public int CandidatesTokenCount { get; set; } public int ThoughtsTokenCount { get; set; } public int TotalTokenCount { get; set; } }
}
