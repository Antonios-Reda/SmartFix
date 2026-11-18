using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SmartFix.Application.Common;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Options;
using SmartFix.Infrastructure.Ai;
using Xunit;

namespace SmartFix.UnitTests;

/// <summary>
/// GeminiClient against a scripted HttpMessageHandler: request shape for Gemini 3.5 Flash-Lite and the mapping of every
/// Google error class to a stable GeminiFailure. No network access; a real Gemini call is covered by `check-gemini`.
/// </summary>
public class GeminiClientTests
{
    private const string Key = "AIzaSyFAKE-KEY-0123456789";

    private sealed class ScriptedHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _script = new();
        public List<(HttpRequestMessage Request, string Body)> Requests { get; } = new();

        public ScriptedHandler Then(HttpStatusCode status, string body, TimeSpan? retryAfter = null)
        {
            _script.Enqueue(_ =>
            {
                var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                if (retryAfter is { } ra) response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(ra);
                return response;
            });
            return this;
        }

        public ScriptedHandler ThenThrow(Exception ex)
        {
            _script.Enqueue(_ => throw ex);
            return this;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request, body));
            if (_script.Count == 0) throw new InvalidOperationException("No scripted response left.");
            return _script.Dequeue()(request);
        }
    }

    private static GeminiClient Create(ScriptedHandler handler, Action<GeminiOptions>? configure = null)
    {
        var options = new GeminiOptions { ApiKey = Key, MaxRetries = 2 };
        configure?.Invoke(options);
        return new GeminiClient(new HttpClient(handler), Options.Create(options), NullLogger<GeminiClient>.Instance);
    }

    private static string GoogleError(int code, string status, string message, string? reason = null, string? quotaId = null)
    {
        var details = new List<object>();
        if (reason is not null) details.Add(new Dictionary<string, object> { ["@type"] = "type.googleapis.com/google.rpc.ErrorInfo", ["reason"] = reason, ["domain"] = "googleapis.com" });
        if (quotaId is not null) details.Add(new Dictionary<string, object> { ["@type"] = "type.googleapis.com/google.rpc.QuotaFailure", ["violations"] = new[] { new { quotaMetric = "generativelanguage.googleapis.com/generate_content_requests", quotaId } } });
        return JsonSerializer.Serialize(new { error = new { code, message, status, details } });
    }

    private static string Success(string text, string finish = "STOP") =>
        JsonSerializer.Serialize(new { candidates = new[] { new { content = new { role = "model", parts = new[] { new { text } } }, finishReason = finish } }, usageMetadata = new { promptTokenCount = 120, candidatesTokenCount = 30, thoughtsTokenCount = 4, totalTokenCount = 154 } });

    private static readonly GeminiRequest SampleRequest = new("system", new[]
    {
        new GeminiMessage("model", "Welcome greeting"),
        new GeminiMessage("user", "عندي تسريب مياه تحت الحوض"),
    }, JsonResponse: true, MaxOutputTokens: 1024);

    [Fact]
    public void Default_model_is_gemini_3_5_flash_lite_and_configurable()
    {
        Assert.Equal("gemini-3.5-flash-lite", new GeminiOptions().Model);
        Assert.Equal("gemini-3.5-flash-lite", GeminiOptions.DefaultModel);
        var client = Create(new ScriptedHandler(), o => o.Model = "gemini-3.6-flash");
        Assert.Equal("gemini-3.6-flash", client.ModelName);
        Assert.Equal("gemini-3.5-flash-lite", Create(new ScriptedHandler(), o => o.Model = " ").ModelName);
    }

    [Fact]
    public async Task Not_configured_short_circuits_without_any_http_call()
    {
        var handler = new ScriptedHandler();
        var client = Create(handler, o => o.ApiKey = "   ");
        Assert.False(client.IsConfigured);
        var response = await client.GenerateAsync(SampleRequest);
        Assert.False(response.Success);
        Assert.Equal(GeminiFailure.NotConfigured, response.Failure);
        Assert.Equal("ASSISTANT_NOT_CONFIGURED", AssistantFailureCodes.For(response.Failure));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Request_matches_gemini_3_rules_and_parses_arabic_reply()
    {
        var handler = new ScriptedHandler().Then(HttpStatusCode.OK, Success("{\"reply\":\"أغلق محبس المياه أولاً\",\"classification\":null}"));
        var client = Create(handler);

        var response = await client.GenerateAsync(SampleRequest);

        Assert.True(response.Success);
        Assert.Contains("أغلق محبس المياه", response.Text);
        Assert.Equal(200, response.HttpStatus);
        Assert.NotNull(response.Usage);
        Assert.Equal(120, response.Usage!.PromptTokens);

        var (request, body) = Assert.Single(handler.Requests);
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent", request.RequestUri!.ToString());
        Assert.Equal(Key, Assert.Single(request.Headers.GetValues("x-goog-api-key")));
        Assert.DoesNotContain("key=", request.RequestUri.Query);

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var generation = root.GetProperty("generationConfig");
        Assert.False(generation.TryGetProperty("temperature", out _), "temperature is deprecated for Gemini 3.5 Flash-Lite and must not be sent");
        Assert.False(generation.TryGetProperty("topP", out _));
        Assert.False(generation.TryGetProperty("topK", out _));
        Assert.False(generation.TryGetProperty("candidateCount", out _));
        Assert.Equal("application/json", generation.GetProperty("responseMimeType").GetString());
        Assert.Equal(1024, generation.GetProperty("maxOutputTokens").GetInt32());
        Assert.Equal("minimal", generation.GetProperty("thinkingConfig").GetProperty("thinkingLevel").GetString());
        Assert.Equal("system", root.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString());

        // The stored greeting (a leading model turn) is dropped; the conversation starts and ends with a user turn.
        var contents = root.GetProperty("contents");
        Assert.Equal(1, contents.GetArrayLength());
        Assert.Equal("user", contents[0].GetProperty("role").GetString());
        Assert.Equal(4, root.GetProperty("safetySettings").GetArrayLength());
    }

    [Fact]
    public void Turn_normalization_merges_same_role_and_never_ends_with_a_model_turn()
    {
        var turns = GeminiClient.NormalizeTurns(new[]
        {
            new GeminiMessage("model", "greeting"),
            new GeminiMessage("user", "first"),
            new GeminiMessage("user", "second"),
            new GeminiMessage("model", "answer"),
            new GeminiMessage("model", " "),
            new GeminiMessage("user", "third"),
            new GeminiMessage("model", "trailing prefill"),
        });
        Assert.Equal(new[] { "user", "model", "user" }, turns.Select(t => t.Role));
        Assert.Equal("first\n\nsecond", turns[0].Text);
        Assert.Equal("third", turns[2].Text);
    }

    [Fact]
    public void Thinking_level_is_only_sent_for_gemini_3_plus_models_and_known_values()
    {
        Assert.Equal("minimal", Create(new ScriptedHandler()).ThinkingLevelFor("gemini-3.5-flash-lite"));
        Assert.Equal("high", Create(new ScriptedHandler(), o => o.ThinkingLevel = " HIGH ").ThinkingLevelFor("gemini-3.6-flash"));
        Assert.Null(Create(new ScriptedHandler()).ThinkingLevelFor("gemini-2.5-flash-lite"));
        Assert.Null(Create(new ScriptedHandler()).ThinkingLevelFor("gemini-1.5-flash"));
        Assert.Null(Create(new ScriptedHandler(), o => o.ThinkingLevel = "").ThinkingLevelFor("gemini-3.5-flash-lite"));
        Assert.Null(Create(new ScriptedHandler(), o => o.ThinkingLevel = "turbo").ThinkingLevelFor("gemini-3.5-flash-lite"));
    }

    [Fact]
    public async Task Legacy_model_payload_has_no_thinking_config()
    {
        var handler = new ScriptedHandler().Then(HttpStatusCode.OK, Success("ok"));
        var client = Create(handler, o => o.Model = "gemini-2.5-flash-lite");
        await client.GenerateAsync(SampleRequest);
        using var doc = JsonDocument.Parse(handler.Requests[0].Body);
        Assert.False(doc.RootElement.GetProperty("generationConfig").TryGetProperty("thinkingConfig", out _));
        Assert.Contains("models/gemini-2.5-flash-lite:generateContent", handler.Requests[0].Request.RequestUri!.ToString());
    }

    [Fact]
    public async Task Thought_parts_are_skipped_and_text_parts_concatenated()
    {
        var body = JsonSerializer.Serialize(new { candidates = new[] { new { content = new { parts = new object[] { new { text = "internal reasoning", thought = true }, new { text = "Hello " }, new { text = "world" } } }, finishReason = "STOP" } } });
        var client = Create(new ScriptedHandler().Then(HttpStatusCode.OK, body));
        var response = await client.GenerateAsync(SampleRequest);
        Assert.True(response.Success);
        Assert.Equal("Hello world", response.Text);
    }

    [Fact]
    public async Task Invalid_key_is_classified_and_not_retried()
    {
        var handler = new ScriptedHandler().Then(HttpStatusCode.BadRequest, GoogleError(400, "INVALID_ARGUMENT", "API key not valid. Please pass a valid API key.", "API_KEY_INVALID"));
        var response = await Create(handler).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.InvalidKey, response.Failure);
        Assert.False(response.IsTransient);
        Assert.Equal(400, response.HttpStatus);
        Assert.Contains("API_KEY_INVALID", response.Error);
        Assert.Single(handler.Requests);
        Assert.Equal("ASSISTANT_INVALID_KEY", AssistantFailureCodes.For(response.Failure));
    }

    [Fact]
    public async Task Unauthorized_is_treated_as_invalid_key()
    {
        var response = await Create(new ScriptedHandler().Then(HttpStatusCode.Unauthorized, GoogleError(401, "UNAUTHENTICATED", "Request had invalid authentication credentials."))).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.InvalidKey, response.Failure);
    }

    [Fact]
    public async Task Unknown_model_is_classified_as_model_not_found()
    {
        var handler = new ScriptedHandler().Then(HttpStatusCode.NotFound, GoogleError(404, "NOT_FOUND", "models/gemini-9-ultra is not found for API version v1beta, or is not supported for generateContent."));
        var response = await Create(handler, o => o.Model = "gemini-9-ultra").GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.ModelNotFound, response.Failure);
        Assert.False(response.IsTransient);
        Assert.Single(handler.Requests);
        Assert.Equal("ASSISTANT_MODEL_NOT_FOUND", AssistantFailureCodes.For(response.Failure));
    }

    [Fact]
    public async Task Permission_denied_is_classified()
    {
        var handler = new ScriptedHandler().Then(HttpStatusCode.Forbidden, GoogleError(403, "PERMISSION_DENIED", "Requests from this Android client application are blocked.", "API_KEY_ANDROID_APP_BLOCKED"));
        var response = await Create(handler).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.PermissionDenied, response.Failure);
        Assert.Contains("API_KEY_ANDROID_APP_BLOCKED", response.Error);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Unsupported_region_and_other_bad_requests_are_distinguished()
    {
        var region = await Create(new ScriptedHandler().Then(HttpStatusCode.BadRequest, GoogleError(400, "FAILED_PRECONDITION", "User location is not supported for the API use."))).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.UnsupportedRegion, region.Failure);

        var invalid = await Create(new ScriptedHandler().Then(HttpStatusCode.BadRequest, GoogleError(400, "INVALID_ARGUMENT", "Invalid JSON payload received. Unknown name \"thinking_budget\" at 'generation_config'."))).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.InvalidRequest, invalid.Failure);
        Assert.False(invalid.IsTransient);
    }

    [Fact]
    public async Task Per_minute_rate_limit_is_retried_then_reported_as_transient()
    {
        var handler = new ScriptedHandler()
            .Then(HttpStatusCode.TooManyRequests, GoogleError(429, "RESOURCE_EXHAUSTED", "Resource has been exhausted (e.g. check quota).", "RATE_LIMIT_EXCEEDED", "GenerateRequestsPerMinutePerProjectPerModel"), TimeSpan.FromMilliseconds(10))
            .Then(HttpStatusCode.TooManyRequests, GoogleError(429, "RESOURCE_EXHAUSTED", "Resource has been exhausted (e.g. check quota).", "RATE_LIMIT_EXCEEDED", "GenerateRequestsPerMinutePerProjectPerModel"), TimeSpan.FromMilliseconds(10));
        var response = await Create(handler).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.RateLimited, response.Failure);
        Assert.True(response.IsTransient);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("ASSISTANT_RATE_LIMITED", AssistantFailureCodes.For(response.Failure));
    }

    [Fact]
    public async Task Rate_limit_followed_by_success_recovers()
    {
        var handler = new ScriptedHandler()
            .Then(HttpStatusCode.TooManyRequests, GoogleError(429, "RESOURCE_EXHAUSTED", "Resource has been exhausted (e.g. check quota)."), TimeSpan.FromMilliseconds(5))
            .Then(HttpStatusCode.OK, Success("{\"reply\":\"recovered\"}"));
        var response = await Create(handler).GenerateAsync(SampleRequest);
        Assert.True(response.Success);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Daily_quota_exhaustion_is_not_retried()
    {
        var handler = new ScriptedHandler().Then(HttpStatusCode.TooManyRequests, GoogleError(429, "RESOURCE_EXHAUSTED", "You exceeded your current quota, please check your plan and billing details.", "RATE_LIMIT_EXCEEDED", "GenerateRequestsPerDayPerProjectPerModel-FreeTier"));
        var response = await Create(handler).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.QuotaExceeded, response.Failure);
        Assert.False(response.IsTransient);
        Assert.Single(handler.Requests);
        Assert.Equal("ASSISTANT_QUOTA_EXCEEDED", AssistantFailureCodes.For(response.Failure));
    }

    [Fact]
    public async Task Server_errors_are_retried_then_reported_as_upstream()
    {
        var handler = new ScriptedHandler()
            .Then(HttpStatusCode.ServiceUnavailable, GoogleError(503, "UNAVAILABLE", "The model is overloaded. Please try again later."))
            .Then(HttpStatusCode.InternalServerError, "<html>502 Bad Gateway</html>");
        var response = await Create(handler).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.UpstreamError, response.Failure);
        Assert.True(response.IsTransient);
        Assert.Equal(500, response.HttpStatus);
        Assert.Equal("HTTP 500", response.Error);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Timeouts_and_network_errors_are_classified_after_retries()
    {
        var timeout = await Create(new ScriptedHandler().ThenThrow(new TaskCanceledException("timeout")).ThenThrow(new TaskCanceledException("timeout"))).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.Timeout, timeout.Failure);
        Assert.True(timeout.IsTransient);

        var network = await Create(new ScriptedHandler().ThenThrow(new HttpRequestException("No such host is known (generativelanguage.googleapis.com:443)")).ThenThrow(new HttpRequestException("No such host"))).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.Network, network.Failure);
        Assert.True(network.IsTransient);
        Assert.Equal("ASSISTANT_NETWORK_ERROR", AssistantFailureCodes.For(network.Failure));
    }

    [Fact]
    public async Task Caller_cancellation_is_propagated_not_classified_as_timeout()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var client = Create(new ScriptedHandler().ThenThrow(new TaskCanceledException("cancelled")));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GenerateAsync(SampleRequest, cts.Token));
    }

    [Fact]
    public async Task Safety_block_and_empty_candidates_are_empty_response()
    {
        var blocked = JsonSerializer.Serialize(new { promptFeedback = new { blockReason = "SAFETY" } });
        var response = await Create(new ScriptedHandler().Then(HttpStatusCode.OK, blocked)).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.EmptyResponse, response.Failure);
        Assert.Equal("SAFETY", response.FinishReason);
        Assert.Contains("SAFETY", response.Error);

        var truncated = JsonSerializer.Serialize(new { candidates = new[] { new { content = new { parts = Array.Empty<object>() }, finishReason = "MAX_TOKENS" } } });
        var response2 = await Create(new ScriptedHandler().Then(HttpStatusCode.OK, truncated)).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.EmptyResponse, response2.Failure);
        Assert.Equal("MAX_TOKENS", response2.FinishReason);
    }

    [Fact]
    public async Task Malformed_success_body_is_unexpected_response()
    {
        var response = await Create(new ScriptedHandler().Then(HttpStatusCode.OK, "<html>not json</html>")).GenerateAsync(SampleRequest);
        Assert.Equal(GeminiFailure.UnexpectedResponse, response.Failure);
        Assert.False(response.IsTransient);
    }

    [Fact]
    public async Task Diagnostics_never_contain_the_api_key()
    {
        var leaky = GoogleError(400, "INVALID_ARGUMENT", $"API key not valid: {Key} (see https://x?key={Key})", "API_KEY_INVALID");
        var response = await Create(new ScriptedHandler().Then(HttpStatusCode.BadRequest, leaky)).GenerateAsync(SampleRequest);
        Assert.DoesNotContain(Key, response.Error);
        Assert.Contains("[redacted]", response.Error);
    }

    [Fact]
    public async Task Probe_sends_a_tiny_plain_text_request()
    {
        var handler = new ScriptedHandler().Then(HttpStatusCode.OK, Success("OK"));
        var response = await Create(handler).ProbeAsync();
        Assert.True(response.Success);
        Assert.Equal("OK", response.Text);
        using var doc = JsonDocument.Parse(handler.Requests[0].Body);
        Assert.Equal("text/plain", doc.RootElement.GetProperty("generationConfig").GetProperty("responseMimeType").GetString());
        Assert.Equal(64, doc.RootElement.GetProperty("generationConfig").GetProperty("maxOutputTokens").GetInt32());
    }

    [Fact]
    public async Task Base_url_without_trailing_slash_is_normalized()
    {
        var handler = new ScriptedHandler().Then(HttpStatusCode.OK, Success("OK"));
        var client = Create(handler, o => o.BaseUrl = "https://generativelanguage.googleapis.com/v1beta");
        await client.ProbeAsync();
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent", handler.Requests[0].Request.RequestUri!.ToString());
    }
}
