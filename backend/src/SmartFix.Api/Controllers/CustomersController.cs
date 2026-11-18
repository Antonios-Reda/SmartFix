using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;

namespace SmartFix.Api.Controllers;

[Route("api/customers/me")]
[Authorize(Roles = "Customer")]
public class CustomersController : ApiControllerBase
{
    private readonly CustomerService _customers;
    private readonly FavoriteService _favorites;
    private readonly TechnicianSuggestionService _technicians;

    public CustomersController(CustomerService customers, FavoriteService favorites, TechnicianSuggestionService technicians)
    {
        _customers = customers;
        _favorites = favorites;
        _technicians = technicians;
    }

    [HttpGet]
    public async Task<ActionResult<CustomerProfileDto>> Profile(CancellationToken ct) => Ok(await _customers.GetProfileAsync(ct));

    [HttpPut]
    public async Task<ActionResult<CustomerProfileDto>> Update([FromBody] UpdateCustomerProfileRequest request, CancellationToken ct) => Ok(await _customers.UpdateProfileAsync(request, ct));

    [HttpGet("dashboard")]
    public async Task<ActionResult<CustomerDashboardDto>> Dashboard(CancellationToken ct) => Ok(await _customers.GetDashboardAsync(ct));

    [HttpGet("favorites")]
    public async Task<ActionResult<IReadOnlyList<FavoriteDto>>> Favorites(CancellationToken ct) => Ok(await _favorites.ListAsync(ct));

    [HttpPut("favorites/{technicianId:int}")]
    public async Task<IActionResult> AddFavorite(int technicianId, CancellationToken ct)
    {
        await _favorites.AddAsync(technicianId, ct);
        return NoContent();
    }

    [HttpDelete("favorites/{technicianId:int}")]
    public async Task<IActionResult> RemoveFavorite(int technicianId, CancellationToken ct)
    {
        await _favorites.RemoveAsync(technicianId, ct);
        return NoContent();
    }

    /// <summary>Public technician card (nickname/rating; full name only once a booking is accepted).</summary>
    [HttpGet("/api/technicians/{technicianId:int}/public")]
    [Authorize(Roles = "Customer,Admin")]
    public async Task<ActionResult<TechnicianPublicProfileDto>> PublicProfile(int technicianId, CancellationToken ct) => Ok(await _technicians.GetPublicProfileAsync(technicianId, ct));
}
