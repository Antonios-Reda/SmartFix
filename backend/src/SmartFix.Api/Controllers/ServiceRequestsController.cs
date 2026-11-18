using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartFix.Api.Filters;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Controllers;

[Route("api/requests")]
[Authorize(Roles = "Customer")]
public class ServiceRequestsController : ApiControllerBase
{
    private readonly ServiceRequestService _requests;
    private readonly TechnicianSuggestionService _suggestions;

    public ServiceRequestsController(ServiceRequestService requests, TechnicianSuggestionService suggestions)
    {
        _requests = requests;
        _suggestions = suggestions;
    }

    /// <summary>Multipart: JSON fields + up to 5 images (field name "images").</summary>
    [HttpPost]
    [Idempotent]
    [EnableRateLimiting("upload")]
    [RequestSizeLimit(30 * 1024 * 1024)]
    public async Task<ActionResult<ServiceRequestDetailDto>> Create([FromForm] CreateServiceRequestForm form, CancellationToken ct)
    {
        if (form.Images is { Count: > 5 }) throw new BusinessRuleException(ErrorCodes.TooManyFiles, "A request can have at most 5 images.");
        var cmd = new CreateServiceRequestCommand(form.ServiceId, form.Description, form.GovernorateId, form.AreaId, form.Address,
            form.Latitude, form.Longitude, form.PreferredDate, form.IsUrgent, form.Quantity);
        var created = await _requests.CreateAsync(cmd, ToUploads(form.Images), ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] ServiceRequestStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _requests.ListMineAsync(status, ClampPage(page), ClampPageSize(pageSize), ct));

    [HttpGet("{id:int}")]
    [Authorize(Roles = "Customer,Technician,Admin")]
    public async Task<ActionResult<ServiceRequestDetailDto>> Get(int id, CancellationToken ct) => Ok(await _requests.GetDetailAsync(id, ct));

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await _requests.CancelAsync(id, ct);
        return NoContent();
    }

    /// <summary>Customer changes the appointment (Cairo-time slot rules + conflict checks enforced server-side).</summary>
    [HttpPut("{id:int}/schedule")]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<ServiceRequestDetailDto>> Reschedule(int id, [FromBody] RescheduleRequest request, CancellationToken ct)
        => Ok(await _requests.RescheduleAsync(id, request.PreferredDate, ct));

    [HttpPost("{id:int}/reanalyze")]
    [EnableRateLimiting("chat")]
    public async Task<ActionResult<AiAnalysisDto?>> Reanalyze(int id, CancellationToken ct) => Ok(await _requests.ReanalyzeAsync(id, ct));

    [HttpGet("{id:int}/suggestions")]
    public async Task<ActionResult<IReadOnlyList<TechnicianSuggestionDto>>> Suggestions(int id, CancellationToken ct) => Ok(await _suggestions.SuggestAsync(id, ct));
}

public class CreateServiceRequestForm
{
    public int ServiceId { get; set; }
    public string Description { get; set; } = string.Empty;
    public int GovernorateId { get; set; }
    public int AreaId { get; set; }
    public string Address { get; set; } = string.Empty;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public DateTime PreferredDate { get; set; }
    public bool IsUrgent { get; set; }
    public decimal Quantity { get; set; } = 1;
    public List<IFormFile>? Images { get; set; }
}
