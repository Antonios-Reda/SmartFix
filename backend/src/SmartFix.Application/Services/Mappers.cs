using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

/// <summary>Builds authorized file URLs. Files are never served statically; see FilesController.</summary>
public static class FileUrls
{
    public static string RequestImage(int id) => $"/api/files/request-images/{id}";
    public static string WorkPhoto(int id) => $"/api/files/work-photos/{id}";
    public static string PaymentProof(int id) => $"/api/files/payment-proofs/{id}";
    public static string VerificationDoc(int id) => $"/api/files/verification-docs/{id}";
    public static string ComplaintEvidence(int id) => $"/api/files/complaint-evidence/{id}";
    public static string TechnicianPhoto(int technicianId) => $"/api/files/technicians/{technicianId}/photo";
    public static string SettlementReceipt(int settlementId) => $"/api/files/settlement-receipts/{settlementId}";
}

public static class Mappers
{
    public static GovernorateDto ToDto(this Governorate g) => new(g.Id, g.Code, g.NameAr, g.NameEn);
    public static AreaDto ToDto(this Area a) => new(a.Id, a.GovernorateId, a.NameAr, a.NameEn);

    public static ServiceCategoryDto ToDto(this ServiceCategory c, int servicesCount = 0) =>
        new(c.Id, c.Slug, c.NameAr, c.NameEn, c.DescriptionAr, c.DescriptionEn, c.IconKey, c.SortOrder, c.IsActive, servicesCount);

    public static ServiceDto ToDto(this Service s) =>
        new(s.Id, s.CategoryId, s.Category?.NameAr ?? string.Empty, s.Category?.NameEn ?? string.Empty, s.NameAr, s.NameEn,
            s.DescriptionAr, s.DescriptionEn, s.PricingUnit, s.BasePrice, s.Currency, s.IsActive);

    public static PriceQuoteDto ToDto(this PriceQuote q) =>
        new(q.PricingUnit, q.UnitPrice, q.Quantity, q.BaseAmount, q.IsUrgent, q.UrgentRate, q.UrgentFee, q.TotalAmount,
            q.CommissionRate, q.CommissionAmount, q.TechnicianPayout, q.Currency);

    public static PriceQuoteDto QuoteFromBooking(Booking b) =>
        new(b.PricingUnit, b.UnitPrice, b.Quantity, b.BaseAmount, b.IsUrgent, b.UrgentRate, b.UrgentFee, b.TotalAmount,
            b.CommissionRate, b.CommissionAmount, b.TechnicianPayout, b.Currency);

    public static AvailabilitySlotDto ToDto(this AvailabilitySlot s) =>
        new(s.DayOfWeek, s.StartTime.ToString(@"hh\:mm"), s.EndTime.ToString(@"hh\:mm"));

    public static ReviewDto ToDto(this Review r) =>
        new(r.Id, r.BookingId, r.TechnicianId, r.Rating, r.Comment, FirstName(r.Customer?.FullName),
            r.Booking?.ServiceNameAr ?? string.Empty, r.Booking?.ServiceNameEn ?? string.Empty, r.CreatedAt);

    public static WorkPhotoDto ToDto(this WorkPhoto p) => new(p.Id, p.Type, FileUrls.WorkPhoto(p.Id), p.CreatedAt);

    public static PaymentProofDto ToDto(this PaymentProof p) =>
        new(p.Id, FileUrls.PaymentProof(p.Id), p.OriginalFileName, p.Note, p.TransferReference, p.IsSuperseded, p.CreatedAt);

    public static PaymentDto ToDto(this Payment p, PaymentInstructionsDto? instructions = null, Booking? booking = null)
    {
        var b = booking ?? p.Booking;
        var breakdown = b is null
            ? new PaymentBreakdownDto(p.Amount, 0m, 0m, p.Amount, p.Currency)
            : new PaymentBreakdownDto(b.TotalAmount, b.CommissionRate, b.CommissionAmount, b.TechnicianPayout, b.Currency);
        return new PaymentDto(p.Id, p.BookingId, p.Method, p.Status, p.Amount, p.Currency, p.ProviderName, p.CashReceivedAt, p.ConfirmedAt, p.RejectedAt,
            p.RejectionReason, p.CustomerCashConfirmedAt, p.Proofs.OrderByDescending(x => x.CreatedAt).Select(ToDto).ToList(), instructions, breakdown, p.CreatedAt);
    }

    public static ComplaintDto ToDto(this Complaint c, IReadOnlyList<ComplaintResponseDto>? responses) =>
        new(c.Id, c.BookingId, c.Subject, c.Description, c.Status, c.ResolutionAction, c.ResolutionNote, c.RefundAmount,
            c.ResolvedAt, c.Customer?.FullName ?? string.Empty, c.Technician?.FullName ?? string.Empty,
            c.Booking?.ServiceNameAr ?? string.Empty, c.Booking?.ServiceNameEn ?? string.Empty,
            c.Evidence.Select(e => new FileRefDto(e.Id, FileUrls.ComplaintEvidence(e.Id), e.OriginalFileName, e.ContentType, e.CreatedAt)).ToList(),
            c.CreatedAt, c.UpdatedAt, c.Responses.Count,
            c.Status != ComplaintStatus.RESOLVED && !c.Responses.Any(r => r.SenderRole == UserRole.Technician),
            responses);

    /// <summary>List projection: the response thread is not loaded, only counted.</summary>
    public static ComplaintDto ToDto(this Complaint c) => c.ToDto(null);

    public static ComplaintResponseDto ToDto(this ComplaintResponse r, string senderName) =>
        new(r.Id, r.SenderRole, r.SenderId, senderName, r.Content, r.CreatedAt);

    public static MessageDto ToDto(this Message m, string senderName) =>
        new(m.Id, m.BookingId, m.SenderRole, m.SenderId, senderName, m.Content, m.SentAt, m.ReadAt);

    public static NotificationDto ToDto(this Notification n) =>
        new(n.Id, n.Type, n.ReferenceType, n.ReferenceId, n.DataJson, n.IsRead, n.CreatedAt);

    public static PayoutDto ToDto(this Payout p) =>
        new(p.Id, p.BookingId, p.TechnicianId, p.Technician?.FullName ?? string.Empty, p.Booking?.ServiceNameAr ?? string.Empty,
            p.Booking?.ServiceNameEn ?? string.Empty, p.TotalAmount, p.CommissionAmount, p.PayoutAmount, p.Currency, p.Status,
            p.Payment?.Status ?? PaymentStatus.PAID, p.Booking?.Status ?? BookingStatus.COMPLETED, p.AvailableAt, p.PaidAt, p.Method,
            p.BankTransferReference, p.Note, p.PaidByAdminId, p.CreatedAt, PayoutDestinationMapper.Summarize(p));

    public static CommissionDebtDto ToDto(this CommissionDebt d) =>
        new(d.Id, d.BookingId, d.Booking?.ServiceNameAr ?? string.Empty, d.Booking?.ServiceNameEn ?? string.Empty, d.Booking?.TotalAmount ?? 0m,
            d.Booking?.CommissionRate ?? 0m, d.Amount, d.SettledAmount, d.Amount - d.SettledAmount, d.Currency, d.Status, d.CreatedAt, d.SettledAt);

    public static CommissionSettlementDto ToDto(this CommissionSettlement s) =>
        new(s.Id, s.TechnicianId, s.Technician?.FullName ?? string.Empty, s.DeclaredAmount, s.VerifiedAmount, s.Currency, s.Method, s.TransferReference, s.Note,
            s.ReceiptStoragePath is null ? null : FileUrls.SettlementReceipt(s.Id), s.ReceiptFileName, s.Status, s.SubmittedAt, s.ReviewedAt, s.ReviewedByAdminId, s.RejectionReason,
            s.Allocations.OrderBy(a => a.Id).Select(a => new SettlementAllocationDto(a.DebtId, a.Debt?.BookingId ?? 0, a.Amount)).ToList());

    public static AuditLogDto ToDto(this AuditLog a) =>
        new(a.Id, a.AdminId, a.AdminEmail, a.Action, a.EntityType, a.EntityId, a.MetadataJson, a.CreatedAt);

    public static CommunityAuthorDto ToAuthor(this Technician t) =>
        new(t.Id, t.Nickname, t.ProfilePhotoPath is null ? null : FileUrls.TechnicianPhoto(t.Id));

    public static CommunityPostDto ToDto(this CommunityPost p, int commentsCount) =>
        new(p.Id, p.Title, p.Content, SplitTags(p.Tags), p.Technician.ToAuthor(), commentsCount, p.Status, p.ModerationReason, p.CreatedAt);

    public static CommunityCommentDto ToDto(this CommunityComment c) =>
        new(c.Id, c.PostId, c.Content, c.Technician.ToAuthor(), c.Status, c.CreatedAt);

    public static ChatMessageDto ToDto(this ChatMessage m) => new(m.Id, m.Role, m.Content, m.StructuredJson, m.CreatedAt);

    public static IReadOnlyList<string> SplitTags(string tags) =>
        string.IsNullOrWhiteSpace(tags) ? Array.Empty<string>() : tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static string FirstName(string? fullName) =>
        string.IsNullOrWhiteSpace(fullName) ? string.Empty : fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];

    /// <summary>
    /// Privacy rule: customers see the technician nickname until the booking is accepted. Admins always see full names.
    /// </summary>
    public static string TechnicianDisplayName(Technician t, BookingStatus? bookingStatus, UserRole viewer)
    {
        if (viewer == UserRole.Admin || viewer == UserRole.Technician) return t.FullName;
        return bookingStatus is not null && BookingStateMachine.RevealsTechnicianFullName(bookingStatus.Value)
            ? t.FullName
            : t.Nickname;
    }

    public static PartySummaryDto TechnicianParty(Technician t, BookingStatus status, UserRole viewer)
    {
        var reveal = viewer != UserRole.Customer || BookingStateMachine.RevealsTechnicianFullName(status);
        return new PartySummaryDto(t.Id, TechnicianDisplayName(t, status, viewer), reveal ? t.Phone : null,
            t.ProfilePhotoPath is null ? null : FileUrls.TechnicianPhoto(t.Id), t.AverageRating);
    }

    public static PartySummaryDto CustomerParty(Customer c, BookingStatus status, UserRole viewer)
    {
        // Technicians see the customer's phone only once they have accepted the job.
        var reveal = viewer != UserRole.Technician || BookingStateMachine.RevealsTechnicianFullName(status);
        return new PartySummaryDto(c.Id, reveal ? c.FullName : FirstName(c.FullName), reveal ? c.Phone : null, null, null);
    }

    public static BookingSummaryDto ToSummary(this Booking b, UserRole viewer, bool hasOpenComplaint) =>
        new(b.Id, b.Status, b.ServiceRequestId, b.ServiceNameAr, b.ServiceNameEn,
            CustomerParty(b.Customer, b.Status, viewer), TechnicianParty(b.Technician, b.Status, viewer),
            b.TotalAmount, b.Currency, b.IsUrgent, b.ServiceRequest.PreferredDate,
            b.ServiceRequest.Area?.NameAr ?? string.Empty, b.ServiceRequest.Area?.NameEn ?? string.Empty,
            b.Payment?.Status, hasOpenComplaint, b.CreatedAt);
}
