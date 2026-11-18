using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;
using SmartFix.Domain.Enums;

namespace SmartFix.Api.Controllers;

[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController : ApiControllerBase
{
    private readonly AdminService _admin;
    private readonly PaymentService _payments;
    private readonly PayoutService _payouts;
    private readonly CommissionSettlementService _settlementService;
    private readonly ComplaintService _complaints;
    private readonly CatalogService _catalog;
    private readonly PlatformSettingsService _settings;
    private readonly AuditLogService _audit;
    private readonly CommunityService _community;
    private readonly TrackingService _tracking;
    private readonly TechnicianService _technicians;
    private readonly ICurrentUser _user;
    private readonly ChatService _assistant;
    private readonly TechnicianPayoutDetailsService _payoutDetails;

    public AdminController(AdminService admin, PaymentService payments, PayoutService payouts, ComplaintService complaints, CatalogService catalog,
        PlatformSettingsService settings, AuditLogService audit, CommunityService community, TrackingService tracking, TechnicianService technicians, ICurrentUser user,
        CommissionSettlementService settlementService, ChatService assistant, TechnicianPayoutDetailsService payoutDetails)
    {
        _assistant = assistant;
        _payoutDetails = payoutDetails;
        _admin = admin;
        _payments = payments;
        _payouts = payouts;
        _settlementService = settlementService;
        _complaints = complaints;
        _catalog = catalog;
        _settings = settings;
        _audit = audit;
        _community = community;
        _tracking = tracking;
        _technicians = technicians;
        _user = user;
    }

    // ---------------- dashboard
    [HttpGet("dashboard")]
    public async Task<ActionResult<AdminDashboardDto>> Dashboard(CancellationToken ct) => Ok(await _admin.GetDashboardAsync(ct));

    // ---------------- technicians
    [HttpGet("technicians")]
    public async Task<IActionResult> Technicians([FromQuery] VerificationStatus? verification, [FromQuery] AccountStatus? status, [FromQuery] bool includeDeleted = false,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _admin.ListTechniciansAsync(verification, status, includeDeleted, search, ClampPage(page), ClampPageSize(pageSize), ct));

    [HttpGet("technicians/{id:int}")]
    public async Task<ActionResult<AdminTechnicianDetailDto>> Technician(int id, CancellationToken ct) => Ok(await _admin.GetTechnicianAsync(id, ct));

    [HttpGet("technicians/{id:int}/profile")]
    public async Task<ActionResult<TechnicianProfileDto>> TechnicianProfile(int id, CancellationToken ct) => Ok(await _technicians.GetProfileAsync(id, ct));

    [HttpPost("technicians/{id:int}/approve")]
    public async Task<ActionResult<AdminTechnicianDetailDto>> Approve(int id, [FromBody] VerificationDecisionRequest? request, CancellationToken ct) => Ok(await _admin.ApproveTechnicianAsync(id, request?.Note, ct));

    [HttpPost("technicians/{id:int}/reject")]
    public async Task<ActionResult<AdminTechnicianDetailDto>> Reject(int id, [FromBody] VerificationDecisionRequest request, CancellationToken ct) => Ok(await _admin.RejectTechnicianAsync(id, request.Note, ct));

    [HttpPost("technicians/{id:int}/block")]
    public async Task<ActionResult<AdminTechnicianDetailDto>> BlockTechnician(int id, [FromBody] ReasonRequest request, CancellationToken ct) => Ok(await _admin.BlockTechnicianAsync(id, request.Reason, ct));

    [HttpPost("technicians/{id:int}/unblock")]
    public async Task<ActionResult<AdminTechnicianDetailDto>> UnblockTechnician(int id, CancellationToken ct) => Ok(await _admin.UnblockTechnicianAsync(id, ct));

    [HttpDelete("technicians/{id:int}")]
    public async Task<IActionResult> DeleteTechnician(int id, [FromBody] ReasonRequest request, CancellationToken ct)
    {
        await _admin.SoftDeleteTechnicianAsync(id, request.Reason, ct);
        return NoContent();
    }

    [HttpGet("technicians/{id:int}/payouts")]
    public async Task<ActionResult<PayoutSummaryDto>> TechnicianPayouts(int id, CancellationToken ct) => Ok(await _payouts.SummaryForTechnicianAsync(id, ct));

    /// <summary>The technician's configured payout account(s) with full values — needed to execute a transfer. Every read is audited.</summary>
    [HttpGet("technicians/{id:int}/payout-details")]
    public async Task<ActionResult<TechnicianPayoutDetailsDto>> TechnicianPayoutDetails(int id, CancellationToken ct) => Ok(await _payoutDetails.GetForAdminAsync(id, ct));

    // ---------------- customers
    [HttpGet("customers")]
    public async Task<IActionResult> Customers([FromQuery] AccountStatus? status, [FromQuery] bool includeDeleted = false, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _admin.ListCustomersAsync(status, includeDeleted, search, ClampPage(page), ClampPageSize(pageSize), ct));

    [HttpPost("customers/{id:int}/block")]
    public async Task<IActionResult> BlockCustomer(int id, [FromBody] ReasonRequest request, CancellationToken ct)
    {
        await _admin.SetCustomerBlockedAsync(id, true, request.Reason, ct);
        return NoContent();
    }

    [HttpPost("customers/{id:int}/unblock")]
    public async Task<IActionResult> UnblockCustomer(int id, CancellationToken ct)
    {
        await _admin.SetCustomerBlockedAsync(id, false, null, ct);
        return NoContent();
    }

    [HttpDelete("customers/{id:int}")]
    public async Task<IActionResult> DeleteCustomer(int id, [FromBody] ReasonRequest request, CancellationToken ct)
    {
        await _admin.SoftDeleteCustomerAsync(id, request.Reason, ct);
        return NoContent();
    }

    // ---------------- payments & payouts
    [HttpGet("payments")]
    public async Task<IActionResult> Payments([FromQuery] PaymentStatus[]? status, [FromQuery] PaymentMethod? method, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _payments.AdminListAsync(status is { Length: > 0 } ? status : null, method, search, ClampPage(page), ClampPageSize(pageSize), ct));

    [HttpGet("payments/{id:int}")]
    public async Task<ActionResult<PaymentDto>> Payment(int id, CancellationToken ct) => Ok(await _payments.AdminGetAsync(id, ct));

    /// <summary>Electronic methods only: administrator verifies the transfer reached the platform (payment → PAID, payout record created and held until completion).</summary>
    [HttpPost("payments/{id:int}/verify")]
    [HttpPost("payments/{id:int}/confirm")]
    public async Task<ActionResult<PaymentDto>> VerifyPayment(int id, CancellationToken ct) => Ok(await _payments.AdminVerifyAsync(id, ct));

    [HttpPost("payments/{id:int}/reject")]
    public async Task<ActionResult<PaymentDto>> RejectPayment(int id, [FromBody] RejectPaymentRequest request, CancellationToken ct) => Ok(await _payments.AdminRejectAsync(id, request.Reason, ct));

    [HttpGet("payouts")]
    public async Task<IActionResult> Payouts([FromQuery] PayoutStatus? status, [FromQuery] int? technicianId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _payouts.AdminListAsync(status, technicianId, ClampPage(page), ClampPageSize(pageSize), ct));

    // ---------------- commission settlements (cash bookings)
    [HttpGet("settlements")]
    public async Task<IActionResult> Settlements([FromQuery] SettlementStatus? status, [FromQuery] int? technicianId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _settlementService.AdminListAsync(status, technicianId, ClampPage(page), ClampPageSize(pageSize), ct));

    /// <summary>Administrator confirms the technician's transfer arrived; the verified amount settles the oldest debts first.</summary>
    [HttpPost("settlements/{id:int}/verify")]
    public async Task<ActionResult<CommissionSettlementDto>> VerifySettlement(int id, [FromBody] VerifySettlementRequest? request, CancellationToken ct)
        => Ok(await _settlementService.VerifyAsync(id, request ?? new VerifySettlementRequest(null, null), ct));

    [HttpPost("settlements/{id:int}/reject")]
    public async Task<ActionResult<CommissionSettlementDto>> RejectSettlement(int id, [FromBody] RejectSettlementRequest request, CancellationToken ct)
        => Ok(await _settlementService.RejectAsync(id, request.Reason, ct));

    [HttpGet("commission/debtors")]
    public async Task<ActionResult<IReadOnlyList<AdminTechnicianCommissionDto>>> CommissionDebtors(CancellationToken ct) => Ok(await _settlementService.AdminDebtorsAsync(ct));

    [HttpGet("technicians/{id:int}/commission")]
    public async Task<ActionResult<CommissionAccountDto>> TechnicianCommission(int id, CancellationToken ct) => Ok(await _settlementService.AdminAccountAsync(id, ct));

    /// <summary>Payout + the technician's current payout account + the recorded destination snapshot (once paid).</summary>
    [HttpGet("payouts/{id:int}")]
    public async Task<ActionResult<AdminPayoutDetailDto>> Payout(int id, CancellationToken ct) => Ok(await _payouts.AdminGetAsync(id, ct));

    [HttpPost("payouts/{id:int}/mark-paid")]
    public async Task<ActionResult<PayoutDto>> MarkPayoutPaid(int id, [FromBody] MarkPayoutPaidRequest request, CancellationToken ct) => Ok(await _payouts.MarkPaidAsync(id, request, ct));

    // ---------------- complaints
    [HttpGet("complaints/{id:int}")]
    public async Task<ActionResult<AdminComplaintDetailDto>> Complaint(int id, CancellationToken ct) => Ok(await _complaints.GetAdminDetailAsync(id, ct));

    [HttpPost("complaints/{id:int}/status")]
    public async Task<ActionResult<ComplaintDto>> ComplaintStatus(int id, [FromBody] ComplaintStatusUpdateRequest request, CancellationToken ct) => Ok(await _complaints.SetStatusAsync(id, request.Status, ct));

    [HttpPost("complaints/{id:int}/resolve")]
    public async Task<ActionResult<ComplaintDto>> ResolveComplaint(int id, [FromBody] ResolveComplaintRequest request, CancellationToken ct) => Ok(await _complaints.ResolveAsync(id, request, ct));

    // ---------------- catalog management
    [HttpGet("catalog")]
    public async Task<IActionResult> Catalog(CancellationToken ct) => Ok(await _catalog.GetCatalogAsync(true, ct));

    [HttpPost("catalog/categories")]
    public async Task<ActionResult<ServiceCategoryDto>> CreateCategory([FromBody] UpsertCategoryRequest request, CancellationToken ct) => StatusCode(201, await _catalog.CreateCategoryAsync(request, ct));

    [HttpPut("catalog/categories/{id:int}")]
    public async Task<ActionResult<ServiceCategoryDto>> UpdateCategory(int id, [FromBody] UpsertCategoryRequest request, CancellationToken ct) => Ok(await _catalog.UpdateCategoryAsync(id, request, ct));

    [HttpDelete("catalog/categories/{id:int}")]
    public async Task<IActionResult> DeactivateCategory(int id, CancellationToken ct)
    {
        await _catalog.DeactivateCategoryAsync(id, ct);
        return NoContent();
    }

    [HttpPost("catalog/services")]
    public async Task<ActionResult<ServiceDto>> CreateService([FromBody] UpsertServiceRequest request, CancellationToken ct) => StatusCode(201, await _catalog.CreateServiceAsync(request, ct));

    [HttpPut("catalog/services/{id:int}")]
    public async Task<ActionResult<ServiceDto>> UpdateService(int id, [FromBody] UpsertServiceRequest request, CancellationToken ct) => Ok(await _catalog.UpdateServiceAsync(id, request, ct));

    [HttpDelete("catalog/services/{id:int}")]
    public async Task<IActionResult> DeactivateService(int id, CancellationToken ct)
    {
        await _catalog.DeactivateServiceAsync(id, ct);
        return NoContent();
    }

    // ---------------- settings & audit
    [HttpGet("settings")]
    public async Task<ActionResult<PlatformSettingsDto>> Settings(CancellationToken ct) => Ok(await _settings.GetDtoAsync(ct));

    [HttpPut("settings")]
    public async Task<ActionResult<PlatformSettingsDto>> UpdateSettings([FromBody] UpdatePlatformSettingsRequest request, CancellationToken ct) => Ok(await _settings.UpdateAsync(request, _user.Id, ct));

    // ---------------- support assistant (Gemini) diagnostics — configuration view and live probe, never the key
    [HttpGet("assistant/status")]
    public ActionResult<AssistantStatusDto> AssistantStatus() => Ok(_assistant.GetStatus());

    [HttpPost("assistant/probe")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("chat")]
    public async Task<ActionResult<AssistantProbeDto>> AssistantProbe(CancellationToken ct) => Ok(await _assistant.ProbeAsync(ct));

    [HttpGet("audit-logs")]
    public async Task<IActionResult> AuditLogs([FromQuery] string? action, [FromQuery] string? entityType, [FromQuery] int? adminId, [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
        => Ok(await _audit.ListAsync(action, entityType, adminId, from, to, ClampPage(page), ClampPageSize(pageSize, 200), ct));

    // ---------------- community moderation
    [HttpPost("community/posts/{id:int}/moderate")]
    public async Task<IActionResult> ModeratePost(int id, [FromQuery, BindRequired] ContentStatus status, [FromBody] ModerateContentRequest request, CancellationToken ct)
    {
        await _community.ModeratePostAsync(id, status, request.Reason, ct);
        return NoContent();
    }

    [HttpPost("community/comments/{id:int}/moderate")]
    public async Task<IActionResult> ModerateComment(int id, [FromQuery, BindRequired] ContentStatus status, [FromBody] ModerateContentRequest request, CancellationToken ct)
    {
        await _community.ModerateCommentAsync(id, status, request.Reason, ct);
        return NoContent();
    }

    // ---------------- tracking history
    [HttpGet("bookings/{id:int}/locations")]
    public async Task<ActionResult<AdminBookingLocationDto>> BookingLocations(int id, CancellationToken ct) => Ok(await _tracking.GetAdminHistoryAsync(id, ct));
}
