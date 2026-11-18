using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;

namespace SmartFix.Api.Controllers;

/// <summary>Technician community (posts + comments). Admins can read and moderate; customers have no access.</summary>
[Route("api/community")]
[Authorize(Roles = "Technician,Admin")]
public class CommunityController : ApiControllerBase
{
    private readonly CommunityService _community;
    public CommunityController(CommunityService community) => _community = community;

    [HttpGet("posts")]
    public async Task<IActionResult> Posts([FromQuery] string? search, [FromQuery] string? tag, [FromQuery] bool includeHidden = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _community.ListPostsAsync(search, tag, includeHidden && User.IsInRole("Admin"), ClampPage(page), ClampPageSize(pageSize), ct));

    [HttpGet("posts/{id:int}")]
    public async Task<ActionResult<CommunityPostDetailDto>> Post(int id, CancellationToken ct) => Ok(await _community.GetPostAsync(id, ct));

    [HttpPost("posts")]
    [Authorize(Roles = "Technician")]
    public async Task<ActionResult<CommunityPostDto>> CreatePost([FromBody] CreatePostRequest request, CancellationToken ct)
    {
        var created = await _community.CreatePostAsync(request, ct);
        return CreatedAtAction(nameof(Post), new { id = created.Id }, created);
    }

    [HttpPost("posts/{id:int}/comments")]
    [Authorize(Roles = "Technician")]
    public async Task<ActionResult<CommunityCommentDto>> AddComment(int id, [FromBody] CreateCommentRequest request, CancellationToken ct)
        => StatusCode(201, await _community.AddCommentAsync(id, request, ct));
}
