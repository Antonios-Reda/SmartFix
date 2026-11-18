using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SmartFix.Application.Common;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Options;
using SmartFix.Application.Services;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Infrastructure.Persistence;
using Xunit;

namespace SmartFix.UnitTests;

/// <summary>
/// ChatService with a fake IGeminiClient (no network): fallback reasons, history handling, Arabic/English replies,
/// catalog-validated classification and the admin diagnostics view.
/// </summary>
public class ChatServiceTests : IAsyncLifetime
{
    private sealed class FakeUser : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int Id => 42;
        public UserRole Role => UserRole.Customer;
        public string? Email => "customer@example.com";
        public string Language => "ar";
        public string? IpAddress => "127.0.0.1";
        public string? CorrelationId => "test";
    }

    private sealed class FakeGemini : IGeminiClient
    {
        public bool IsConfigured { get; set; } = true;
        public string ModelName { get; set; } = "gemini-3.5-flash-lite";
        public Queue<GeminiResponse> Responses { get; } = new();
        public List<GeminiRequest> Requests { get; } = new();

        public Task<GeminiResponse> GenerateAsync(GeminiRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);
            return Task.FromResult(Responses.Count > 0 ? Responses.Dequeue() : GeminiResponse.Ok("{\"reply\":\"default\"}", 10));
        }

        public Task<GeminiResponse> ProbeAsync(CancellationToken ct = default) => GenerateAsync(new GeminiRequest("probe", new[] { new GeminiMessage("user", "ping") }), ct);
    }

    private SqliteConnection _connection = null!;
    private AppDbContext _db = null!;
    private readonly FakeGemini _gemini = new();

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
        _db.ServiceCategories.Add(new ServiceCategory { Slug = "plumbing", NameAr = "سباكة", NameEn = "Plumbing", SortOrder = 1 });
        _db.ServiceCategories.Add(new ServiceCategory { Slug = "electrical", NameAr = "كهرباء", NameEn = "Electrical", SortOrder = 2 });
        await _db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private ChatService Create(GeminiOptions? geminiOptions = null, ChatOptions? chatOptions = null) =>
        new(_db, new FakeUser(), _gemini, Options.Create(chatOptions ?? new ChatOptions()), Options.Create(geminiOptions ?? new GeminiOptions()), NullLogger<ChatService>.Instance);

    private static async Task<Guid> StartAsync(ChatService service, string language)
    {
        var session = await service.CreateSessionAsync();
        await service.SetLanguageAsync(session.Id, language);
        return session.Id;
    }

    [Fact]
    public async Task Without_key_reply_is_fallback_with_not_configured_reason_and_marked_in_history()
    {
        _gemini.IsConfigured = false;
        var service = Create();
        var id = await StartAsync(service, "ar");

        var reply = await service.SendMessageAsync(id, "عندي تسريب مياه تحت الحوض، أعمل إيه؟");

        Assert.Equal(ChatService.StatusFallback, reply.AssistantStatus);
        Assert.Equal(AssistantFailureCodes.NotConfigured, reply.FallbackReason);
        Assert.Contains("لم تتم معالجة رسالتك", reply.Reply.Content);
        Assert.Null(reply.Classification);
        Assert.Empty(_gemini.Requests);
        using var marker = JsonDocument.Parse(reply.Reply.StructuredJson!);
        Assert.True(marker.RootElement.GetProperty("fallback").GetBoolean());
        Assert.Equal(AssistantFailureCodes.NotConfigured, marker.RootElement.GetProperty("reason").GetString());

        var session = await service.GetSessionAsync(id);
        Assert.False(session.AssistantAvailable);
        Assert.Equal(new[] { ChatRole.Assistant, ChatRole.User, ChatRole.Assistant }, session.Messages.Select(m => m.Role));
        Assert.Equal(19, reply.RemainingMessagesThisHour);
    }

    [Fact]
    public async Task Arabic_reply_with_catalog_classification_is_returned_and_persisted()
    {
        _gemini.Responses.Enqueue(GeminiResponse.Ok("{\"reply\":\"أغلق محبس المياه أسفل الحوض أولاً ثم ضع وعاءً تحت التسريب.\",\"classification\":{\"category\":\"PLUMBING\",\"confidence\":0.93,\"summary\":\"تسريب مياه تحت الحوض\",\"clarifying_questions\":[]}}", 120));
        var service = Create();
        var id = await StartAsync(service, "ar");

        var reply = await service.SendMessageAsync(id, "عندي تسريب مياه تحت الحوض، أعمل إيه؟");

        Assert.Equal(ChatService.StatusOk, reply.AssistantStatus);
        Assert.Null(reply.FallbackReason);
        Assert.StartsWith("أغلق محبس المياه", reply.Reply.Content);
        Assert.NotNull(reply.Classification);
        Assert.Equal("plumbing", reply.Classification!.Slug);
        Assert.Equal("سباكة", reply.Classification.NameAr);
        Assert.Equal(0.93m, reply.Classification.Confidence);

        var request = Assert.Single(_gemini.Requests);
        Assert.True(request.JsonResponse);
        Assert.Equal(1024, request.MaxOutputTokens);
        Assert.Contains("Reply ONLY in Modern Standard Arabic", request.SystemInstruction);
        Assert.Contains("- plumbing: Plumbing / سباكة", request.SystemInstruction);
        Assert.Contains("technician confirms in the app that the cash was received", request.SystemInstruction);
        Assert.Contains("commission debt", request.SystemInstruction);
        Assert.Contains("SAFETY FIRST", request.SystemInstruction);
        Assert.DoesNotContain("confirmed by the customer in the app, then confirmed by an administrator", request.SystemInstruction);
        Assert.Equal("user", request.Messages[^1].Role);
        Assert.Equal("عندي تسريب مياه تحت الحوض، أعمل إيه؟", request.Messages[^1].Text);
    }

    [Fact]
    public async Task English_reply_ignores_unknown_category_and_uses_english_instruction()
    {
        _gemini.Responses.Enqueue(GeminiResponse.Ok("```json\n{\"reply\":\"Check the breaker first.\",\"classification\":{\"category\":\"rocket-science\",\"confidence\":0.5}}\n```", 90));
        var service = Create();
        var id = await StartAsync(service, "en");

        var reply = await service.SendMessageAsync(id, "How do I troubleshoot an air conditioner that is not cooling?");

        Assert.Equal(ChatService.StatusOk, reply.AssistantStatus);
        Assert.Equal("Check the breaker first.", reply.Reply.Content);
        Assert.Null(reply.Classification);
        Assert.Contains("Reply ONLY in English", _gemini.Requests[0].SystemInstruction);
    }

    [Fact]
    public async Task Plain_text_model_output_is_accepted_as_reply()
    {
        _gemini.Responses.Enqueue(GeminiResponse.Ok("Turn off the water valve under the sink.", 50));
        var service = Create();
        var id = await StartAsync(service, "en");
        var reply = await service.SendMessageAsync(id, "leak under sink");
        Assert.Equal(ChatService.StatusOk, reply.AssistantStatus);
        Assert.Equal("Turn off the water valve under the sink.", reply.Reply.Content);
    }

    [Theory]
    [InlineData(GeminiFailure.InvalidKey, "ASSISTANT_INVALID_KEY")]
    [InlineData(GeminiFailure.ModelNotFound, "ASSISTANT_MODEL_NOT_FOUND")]
    [InlineData(GeminiFailure.PermissionDenied, "ASSISTANT_PERMISSION_DENIED")]
    [InlineData(GeminiFailure.RateLimited, "ASSISTANT_RATE_LIMITED")]
    [InlineData(GeminiFailure.QuotaExceeded, "ASSISTANT_QUOTA_EXCEEDED")]
    [InlineData(GeminiFailure.Timeout, "ASSISTANT_TIMEOUT")]
    [InlineData(GeminiFailure.Network, "ASSISTANT_NETWORK_ERROR")]
    [InlineData(GeminiFailure.UpstreamError, "ASSISTANT_UPSTREAM_ERROR")]
    [InlineData(GeminiFailure.EmptyResponse, "ASSISTANT_EMPTY_RESPONSE")]
    [InlineData(GeminiFailure.UnexpectedResponse, "ASSISTANT_UNEXPECTED_RESPONSE")]
    [InlineData(GeminiFailure.UnsupportedRegion, "ASSISTANT_REGION_NOT_SUPPORTED")]
    [InlineData(GeminiFailure.InvalidRequest, "ASSISTANT_INVALID_REQUEST")]
    public async Task Each_gemini_failure_maps_to_a_stable_reason_code_and_fallback_text(GeminiFailure failure, string expectedCode)
    {
        _gemini.Responses.Enqueue(GeminiResponse.Fail(failure, "API key not valid [API_KEY_INVALID] secret-detail", httpStatus: 400));
        var service = Create();
        var id = await StartAsync(service, "en");

        var reply = await service.SendMessageAsync(id, "My AC is not cooling");

        Assert.Equal(ChatService.StatusFallback, reply.AssistantStatus);
        Assert.Equal(expectedCode, reply.FallbackReason);
        Assert.Contains("was not processed", reply.Reply.Content);
        Assert.DoesNotContain("secret-detail", reply.Reply.Content);
        Assert.DoesNotContain("secret-detail", reply.Reply.StructuredJson);
        var transient = failure is GeminiFailure.RateLimited or GeminiFailure.Timeout or GeminiFailure.Network or GeminiFailure.UpstreamError;
        Assert.Equal(transient, reply.Reply.Content.Contains("try again in a minute"));
    }

    [Fact]
    public async Task Empty_model_reply_json_is_unexpected_response()
    {
        _gemini.Responses.Enqueue(GeminiResponse.Ok("{\"reply\":\"   \",\"classification\":null}", 10));
        var service = Create();
        var id = await StartAsync(service, "en");
        var reply = await service.SendMessageAsync(id, "hello");
        Assert.Equal(AssistantFailureCodes.UnexpectedResponse, reply.FallbackReason);
    }

    [Fact]
    public async Task History_excludes_fallback_messages_and_respects_the_window()
    {
        var service = Create(chatOptions: new ChatOptions { HistoryWindow = 4 });
        var id = await StartAsync(service, "en");

        _gemini.Responses.Enqueue(GeminiResponse.Fail(GeminiFailure.Timeout, "timeout", transient: true));
        await service.SendMessageAsync(id, "first question");
        _gemini.Responses.Enqueue(GeminiResponse.Ok("{\"reply\":\"answer two\"}", 10));
        await service.SendMessageAsync(id, "second question");
        _gemini.Responses.Enqueue(GeminiResponse.Ok("{\"reply\":\"answer three\"}", 10));
        await service.SendMessageAsync(id, "third question");

        var last = _gemini.Requests[^1];
        var texts = last.Messages.Select(m => $"{m.Role}:{m.Text}").ToList();
        Assert.DoesNotContain(texts, t => t.Contains("was not processed"));
        Assert.Equal(4, texts.Count);
        Assert.Equal(new[] { "user:first question", "user:second question", "model:answer two", "user:third question" }, texts);
    }

    [Fact]
    public async Task Hourly_limit_and_language_requirement_are_enforced()
    {
        var service = Create(chatOptions: new ChatOptions { MaxMessagesPerHour = 1 });
        var session = await service.CreateSessionAsync();
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.SendMessageAsync(session.Id, "hi"));
        await service.SetLanguageAsync(session.Id, "en");
        await service.SendMessageAsync(session.Id, "hi");
        var ex = await Assert.ThrowsAsync<DomainException>(() => service.SendMessageAsync(session.Id, "again"));
        Assert.Equal(ErrorCodes.RateLimited, ex.Code);
    }

    [Fact]
    public async Task Status_and_probe_expose_configuration_without_secrets()
    {
        var service = Create(new GeminiOptions { ApiKey = "AIzaSySECRET", Model = "gemini-3.5-flash-lite", ThinkingLevel = "minimal", BaseUrl = "https://generativelanguage.googleapis.com/v1beta/" });
        var status = service.GetStatus();
        Assert.True(status.Configured);
        Assert.Equal("gemini-3.5-flash-lite", status.Model);
        Assert.Equal("generativelanguage.googleapis.com", status.BaseUrlHost);
        Assert.Equal("minimal", status.ThinkingLevel);
        Assert.Equal(12, status.HistoryWindow);
        Assert.DoesNotContain("SECRET", JsonSerializer.Serialize(status));

        _gemini.Responses.Enqueue(GeminiResponse.Fail(GeminiFailure.ModelNotFound, "NOT_FOUND models/x is not found", httpStatus: 404, latencyMs: 35));
        var probe = await service.ProbeAsync();
        Assert.False(probe.Ok);
        Assert.Equal("ModelNotFound", probe.Failure);
        Assert.Equal(AssistantFailureCodes.ModelNotFound, probe.FailureCode);
        Assert.Equal(404, probe.HttpStatus);
        Assert.DoesNotContain("SECRET", JsonSerializer.Serialize(probe));

        _gemini.Responses.Enqueue(GeminiResponse.Ok("OK", 80));
        var ok = await service.ProbeAsync();
        Assert.True(ok.Ok);
        Assert.Equal("OK", ok.SampleReply);
        Assert.Null(ok.FailureCode);
    }
}
