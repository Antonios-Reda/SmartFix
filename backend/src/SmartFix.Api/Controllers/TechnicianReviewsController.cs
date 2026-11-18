using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartFix.Application.Common.Models;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;

namespace SmartFix.Api.Controllers;

/// <summary>
/// Reviews of a technician. Readable by every signed-in user (customers compare technicians, technicians read their own
/// feedback, admins investigate complaints). Kept out of TechniciansController, whose class-level policy is technician-only.
/// </summary>
[Route("api/technicians/{technicianId:int}/reviews")]
[Authorize]
public class TechnicianReviewsController : ApiControllerBase
{
    private readonly ReviewService _reviews;

    public TechnicianReviewsController(ReviewService reviews) => _reviews = reviews;

    [HttpGet]
    public async Task<ActionResult<PagedResult<ReviewDto>>> List(int technicianId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
        => Ok(await _reviews.ListForTechnicianAsync(technicianId, ClampPage(page), ClampPageSize(pageSize), ct));
}
