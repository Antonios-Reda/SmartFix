using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartFix.Api.Filters;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Api.Controllers;

[Route("api/bookings")]
[Authorize]
public class BookingsController : ApiControllerBase
{
    private readonly BookingService _bookings;
    private readonly MessageService _messages;
    private readonly TrackingService _tracking;
    private readonly ReviewService _reviews;
    private readonly PaymentService _payments;

    public BookingsController(BookingService bookings, MessageService messages, TrackingService tracking, ReviewService reviews, PaymentService payments)
    {
        _bookings = bookings;
        _messages = messages;
        _tracking = tracking;
        _reviews = reviews;
        _payments = payments;
    }

    /// <summary>Customers and technicians see their own bookings; admins see all (optionally filtered).</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] BookingStatus[]? status, [FromQuery] int? technicianId, [FromQuery] int? customerId, [FromQuery] string? search,
        [FromQuery] bool activeOnly = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _bookings.ListAsync(status is { Length: > 0 } ? status : null, technicianId, customerId, search, activeOnly, ClampPage(page), ClampPageSize(pageSize), ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<BookingDetailDto>> Get(int id, CancellationToken ct) => Ok(await _bookings.GetDetailAsync(id, ct));

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [Idempotent]
    public async Task<ActionResult<BookingDetailDto>> Create([FromBody] CreateBookingRequest request, CancellationToken ct)
    {
        var created = await _bookings.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<BookingDetailDto>> Cancel(int id, [FromBody] BookingReasonRequest? request, CancellationToken ct)
        => Ok(await _bookings.CancelAsync(id, request?.Reason, ct));

    [HttpPost("{id:int}/accept")]
    [Authorize(Roles = "Technician")]
    public async Task<ActionResult<BookingDetailDto>> Accept(int id, CancellationToken ct) => Ok(await _bookings.AcceptAsync(id, ct));

    [HttpPost("{id:int}/decline")]
    [Authorize(Roles = "Technician")]
    public async Task<ActionResult<BookingDetailDto>> Decline(int id, [FromBody] BookingReasonRequest? request, CancellationToken ct)
        => Ok(await _bookings.DeclineAsync(id, request?.Reason, ct));

    /// <summary>Technician-driven transitions: ON_THE_WAY → ARRIVED → IN_PROGRESS → COMPLETED (state machine enforced server-side).</summary>
    [HttpPost("{id:int}/status")]
    [Authorize(Roles = "Technician")]
    public async Task<ActionResult<BookingDetailDto>> ChangeStatus(int id, [FromBody] ChangeBookingStatusRequest request, CancellationToken ct)
        => Ok(await _bookings.ChangeStatusAsync(id, request.Status, ct));

    [HttpPost("{id:int}/close")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<BookingDetailDto>> Close(int id, CancellationToken ct) => Ok(await _bookings.CloseAsync(id, ct));

    /// <summary>Multipart field "photos" (1–5 images) with ?type=BEFORE|AFTER.</summary>
    [HttpPost("{id:int}/photos")]
    [Authorize(Roles = "Technician")]
    [EnableRateLimiting("upload")]
    [RequestSizeLimit(30 * 1024 * 1024)]
    public async Task<ActionResult<IReadOnlyList<WorkPhotoDto>>> UploadPhotos(int id, [FromQuery] WorkPhotoType type, List<IFormFile> photos, CancellationToken ct)
    {
        if (photos.Count == 0) throw new BusinessRuleException(ErrorCodes.FileInvalid, "At least one photo is required.");
        if (photos.Count > 5) throw new BusinessRuleException(ErrorCodes.TooManyFiles, "At most 5 photos per upload.");
        return Ok(await _bookings.UploadWorkPhotosAsync(id, type, ToUploads(photos), ct));
    }

    [HttpPost("{id:int}/tracking-consent")]
    [Authorize(Roles = "Technician")]
    public async Task<ActionResult<BookingDetailDto>> TrackingConsent(int id, [FromBody] TrackingConsentRequest request, CancellationToken ct)
        => Ok(await _bookings.SetTrackingConsentAsync(id, request.Enabled, ct));

    [HttpGet("{id:int}/tracking")]
    public async Task<ActionResult<TrackingSnapshotDto>> Tracking(int id, CancellationToken ct) => Ok(await _tracking.GetSnapshotAsync(id, ct));

    /// <summary>HTTP fallback for devices where the SignalR connection drops; same validation as the hub.</summary>
    [HttpPost("{id:int}/location")]
    [Authorize(Roles = "Technician")]
    [EnableRateLimiting("tracking")]
    public async Task<ActionResult<LocationUpdateDto>> Location(int id, [FromBody] LocationUpdateRequest request, CancellationToken ct)
        => Ok(await _tracking.UpdateLocationAsync(id, request.Latitude, request.Longitude, request.AccuracyMeters, ct));

    [HttpGet("{id:int}/messages")]
    public async Task<ActionResult<IReadOnlyList<MessageDto>>> Messages(int id, [FromQuery] int? beforeId, [FromQuery] int take = 50, CancellationToken ct = default)
        => Ok(await _messages.ListAsync(id, beforeId, Math.Clamp(take, 1, 100), ct));

    [HttpPost("{id:int}/messages")]
    [Authorize(Roles = "Customer,Technician")]
    public async Task<ActionResult<MessageDto>> SendMessage(int id, [FromBody] SendMessageRequest request, CancellationToken ct)
        => Ok(await _messages.SendAsync(id, request.Content, ct));

    [HttpPost("{id:int}/messages/read")]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        await _messages.MarkReadAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/review")]
    [Authorize(Roles = "Customer")]
    [Idempotent]
    public async Task<ActionResult<ReviewDto>> Review(int id, [FromBody] CreateReviewRequest request, CancellationToken ct)
        => StatusCode(201, await _reviews.CreateAsync(id, request, ct));

    [HttpGet("{id:int}/payment")]
    public async Task<ActionResult<PaymentDto>> Payment(int id, CancellationToken ct) => Ok(await _payments.GetForBookingAsync(id, ct));

    [HttpPost("{id:int}/payment/method")]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<PaymentDto>> SelectMethod(int id, [FromBody] SelectPaymentMethodRequest request, CancellationToken ct)
        => Ok(await _payments.SelectMethodAsync(id, request.Method, ct));

    /// <summary>
    /// Cash only: the assigned technician confirms the customer paid in cash. Marks the payment PAID and records the
    /// platform commission as a debt owed by the technician (exactly once; retries are idempotent).
    /// </summary>
    [HttpPost("{id:int}/payment/cash-received")]
    [Authorize(Roles = "Technician")]
    [Idempotent]
    public async Task<ActionResult<PaymentDto>> ConfirmCashReceived(int id, CancellationToken ct) => Ok(await _payments.ConfirmCashReceivedAsync(id, ct));
}

public sealed record TrackingConsentRequest(bool Enabled);
public sealed record LocationUpdateRequest(double Latitude, double Longitude, double? AccuracyMeters);
