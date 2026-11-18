using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartFix.Api.Filters;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Controllers;

[Route("api/complaints")]
[Authorize]
public class ComplaintsController : ApiControllerBase
{
    private readonly ComplaintService _complaints;
    public ComplaintsController(ComplaintService complaints) => _complaints = complaints;

    /// <summary>Multipart: bookingId, subject, description + up to 5 evidence files (images/PDF) in "evidence".</summary>
    [HttpPost]
    [Authorize(Roles = "Customer")]
    [Idempotent]
    [EnableRateLimiting("upload")]
    [RequestSizeLimit(40 * 1024 * 1024)]
    public async Task<ActionResult<ComplaintDto>> Create([FromForm] CreateComplaintForm form, CancellationToken ct)
    {
        if (form.Evidence is { Count: > 5 }) throw new BusinessRuleException(ErrorCodes.TooManyFiles, "At most 5 evidence files.");
        var created = await _complaints.CreateAsync(new CreateComplaintCommand(form.BookingId, form.Subject, form.Description), ToUploads(form.Evidence), ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] ComplaintStatus[]? status, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _complaints.ListAsync(status is { Length: > 0 } ? status : null, search, ClampPage(page), ClampPageSize(pageSize), ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ComplaintDto>> Get(int id, CancellationToken ct) => Ok(await _complaints.GetAsync(id, ct));

    /// <summary>
    /// Appends a response to the complaint thread. Role-aware: the technician the complaint is about, the customer who
    /// filed it, or an administrator. The sender identity comes from the authenticated principal, never from the body.
    /// </summary>
    [HttpPost("{id:int}/responses")]
    public async Task<ActionResult<ComplaintDto>> Respond(int id, [FromBody] CreateComplaintResponseRequest request, CancellationToken ct)
        => Ok(await _complaints.AddResponseAsync(id, request, ct));
}

public class CreateComplaintForm
{
    public int BookingId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<IFormFile>? Evidence { get; set; }
}
