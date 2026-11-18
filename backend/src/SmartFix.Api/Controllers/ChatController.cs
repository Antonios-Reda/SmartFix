using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;

namespace SmartFix.Api.Controllers;

/// <summary>Support assistant (Gemini) — ChatController → ChatService → GeminiClient. The API key never leaves the server.</summary>
[Route("api/chat")]
[Authorize]
[EnableRateLimiting("chat")]
public class ChatController : ApiControllerBase
{
    private readonly ChatService _chat;
    public ChatController(ChatService chat) => _chat = chat;

    [HttpPost("sessions")]
    public async Task<ActionResult<ChatSessionDto>> CreateSession(CancellationToken ct) => StatusCode(201, await _chat.CreateSessionAsync(ct));

    [HttpGet("sessions/{id:guid}")]
    public async Task<ActionResult<ChatSessionDto>> GetSession(Guid id, CancellationToken ct) => Ok(await _chat.GetSessionAsync(id, ct));

    [HttpPost("sessions/{id:guid}/language")]
    public async Task<ActionResult<ChatSessionDto>> SetLanguage(Guid id, [FromBody] SetChatLanguageRequest request, CancellationToken ct) => Ok(await _chat.SetLanguageAsync(id, request.Language, ct));

    [HttpPost("sessions/{id:guid}/messages")]
    public async Task<ActionResult<ChatReplyDto>> Send(Guid id, [FromBody] SendChatMessageRequest request, CancellationToken ct) => Ok(await _chat.SendMessageAsync(id, request.Content, ct));
}
