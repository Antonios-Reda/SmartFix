using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartFix.Application.DTOs;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Services;
using SmartFix.Domain.Services;

namespace SmartFix.Api.Controllers;

/// <summary>Public reference data: service catalog, governorates, areas, price quotes, platform payment details.</summary>
[Route("api/catalog")]
[AllowAnonymous]
public class CatalogController : ApiControllerBase
{
    private readonly CatalogService _catalog;
    private readonly PricingService _pricing;
    private readonly PlatformSettingsService _settings;

    public CatalogController(CatalogService catalog, PricingService pricing, PlatformSettingsService settings)
    {
        _catalog = catalog;
        _pricing = pricing;
        _settings = settings;
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<ServiceCategoryDto>>> Categories(CancellationToken ct) => Ok(await _catalog.GetCategoriesAsync(false, ct));

    [HttpGet("services")]
    public async Task<ActionResult<IReadOnlyList<CategoryWithServicesDto>>> Services(CancellationToken ct) => Ok(await _catalog.GetCatalogAsync(false, ct));

    [HttpGet("services/{id:int}")]
    public async Task<ActionResult<ServiceDto>> Service(int id, CancellationToken ct) => Ok(await _catalog.GetServiceAsync(id, ct));

    /// <summary>Server-side price preview (same calculator used for bookings).</summary>
    [HttpGet("services/{id:int}/quote")]
    public async Task<ActionResult<PriceQuoteDto>> Quote(int id, [FromQuery] decimal quantity = 1, [FromQuery] bool urgent = false, CancellationToken ct = default)
    {
        var service = await _catalog.GetServiceEntityAsync(id, ct);
        var quote = await _pricing.QuoteAsync(service, quantity, urgent, ct);
        return Ok(quote.ToDto());
    }

    [HttpGet("governorates")]
    public async Task<ActionResult<IReadOnlyList<GovernorateDto>>> Governorates(CancellationToken ct) => Ok(await _catalog.GetGovernoratesAsync(ct));

    [HttpGet("governorates/{id:int}/areas")]
    public async Task<ActionResult<IReadOnlyList<AreaDto>>> Areas(int id, CancellationToken ct) => Ok(await _catalog.GetAreasAsync(id, ct));

    /// <summary>Scheduling rules + the server's current Cairo time so the date picker never trusts the device clock.</summary>
    [HttpGet("schedule")]
    public IActionResult Schedule()
    {
        var nowLocal = CairoTime.NowLocal();
        return Ok(new ScheduleInfoDto(SchedulingRules.TimeZoneId, nowLocal, DateTime.UtcNow, SchedulingRules.SlotMinutes,
            SchedulingRules.DayStart.ToString(@"hh\:mm"), SchedulingRules.DayEnd.ToString(@"hh\:mm"), SchedulingRules.HorizonDays,
            SchedulingRules.NextAvailableSlot(nowLocal)));
    }

    /// <summary>Public pricing parameters (rates only; bank details are returned with payment instructions).</summary>
    [HttpGet("pricing")]
    public async Task<IActionResult> Pricing(CancellationToken ct)
    {
        var s = await _settings.GetAsync(ct);
        return Ok(new { s.CommissionRate, s.UrgentSurchargeRate, s.MaxQuantity, s.EtaAverageSpeedKmh, currency = "EGP" });
    }
}
