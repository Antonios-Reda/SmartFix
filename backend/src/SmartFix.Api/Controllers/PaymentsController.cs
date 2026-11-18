using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartFix.Api.Filters;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Controllers;

[Route("api/payments")]
[Authorize]
public class PaymentsController : ApiControllerBase
{
    private readonly PaymentService _payments;
    private readonly PayoutService _payouts;
    private readonly CommissionSettlementService _settlements;

    public PaymentsController(PaymentService payments, PayoutService payouts, CommissionSettlementService settlements)
    {
        _payments = payments;
        _payouts = payouts;
        _settlements = settlements;
    }

    /// <summary>Platform account details per method (from PLATFORM_SETTINGS); IsConfigured=false when not entered yet.</summary>
    [HttpGet("instructions")]
    public async Task<ActionResult<IReadOnlyList<PaymentInstructionsDto>>> Instructions(CancellationToken ct) => Ok(await _payments.GetAllInstructionsAsync(ct));

    /// <summary>Electronic methods — multipart: "proof" (image or PDF) + transferReference (required) + optional note. Moves the payment to AWAITING_VERIFICATION.</summary>
    [HttpPost("{id:int}/proof")]
    [Authorize(Roles = "Customer")]
    [Idempotent]
    [EnableRateLimiting("upload")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<PaymentDto>> SubmitProof(int id, [FromForm] SubmitProofForm form, CancellationToken ct)
    {
        if (form.Proof is null) throw new BusinessRuleException(ErrorCodes.PaymentProofRequired, "A proof file is required.");
        return Ok(await _payments.SubmitProofAsync(id, ToUpload(form.Proof), new SubmitPaymentProofRequest(form.Note, form.TransferReference), ct));
    }

    // ---------------------------------------------------------------- technician earnings (electronic) & commission (cash)

    [HttpGet("payouts/me")]
    [Authorize(Roles = "Technician")]
    public async Task<ActionResult<TechnicianPayoutsDto>> MyPayouts(CancellationToken ct) => Ok(await _payouts.GetMineAsync(ct));

    /// <summary>Technician commission account: debts per cash booking, settlements and their verification status, platform accounts.</summary>
    [HttpGet("commission/me")]
    [Authorize(Roles = "Technician")]
    public async Task<ActionResult<CommissionAccountDto>> MyCommission(CancellationToken ct) => Ok(await _settlements.GetMyAccountAsync(ct));

    /// <summary>Technician declares a transfer to the platform. Multipart: amount, method, transferReference, note?, receipt? (image/PDF). Stays PENDING_VERIFICATION until an admin verifies it.</summary>
    [HttpPost("commission/settlements")]
    [Authorize(Roles = "Technician")]
    [Idempotent]
    [EnableRateLimiting("upload")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<CommissionSettlementDto>> SubmitSettlement([FromForm] SubmitSettlementForm form, CancellationToken ct)
    {
        if (!Enum.TryParse<PaymentMethod>(form.Method, true, out var method))
            throw new ValidationFailedException(new Dictionary<string, string[]> { ["method"] = new[] { "INVALID_METHOD" } });
        var request = new SubmitSettlementRequest(form.Amount, method, form.TransferReference ?? string.Empty, form.Note);
        var result = await _settlements.SubmitAsync(request, form.Receipt is null ? null : ToUpload(form.Receipt), ct);
        return StatusCode(201, result);
    }
}

public class SubmitProofForm
{
    public IFormFile? Proof { get; set; }
    public string? Note { get; set; }
    public string? TransferReference { get; set; }
}

public class SubmitSettlementForm
{
    public decimal Amount { get; set; }
    public string? Method { get; set; }
    public string? TransferReference { get; set; }
    public string? Note { get; set; }
    public IFormFile? Receipt { get; set; }
}
