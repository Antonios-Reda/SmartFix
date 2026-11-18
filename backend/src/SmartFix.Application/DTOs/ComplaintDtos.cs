using SmartFix.Domain.Enums;

namespace SmartFix.Application.DTOs;

public sealed record CreateComplaintCommand(int BookingId, string Subject, string Description);

public sealed record ComplaintDto(
    int Id,
    int BookingId,
    string Subject,
    string Description,
    ComplaintStatus Status,
    ComplaintResolutionAction? ResolutionAction,
    string? ResolutionNote,
    decimal? RefundAmount,
    DateTime? ResolvedAt,
    string CustomerName,
    string TechnicianName,
    string ServiceNameAr,
    string ServiceNameEn,
    IReadOnlyList<FileRefDto> Evidence,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int ResponseCount,
    /// <summary>True while the complaint is open and the technician has not responded yet.</summary>
    bool TechnicianResponseRequired,
    /// <summary>Response thread; populated by the detail endpoints only (null in lists).</summary>
    IReadOnlyList<ComplaintResponseDto>? Responses);

public sealed record ComplaintResponseDto(int Id, UserRole SenderRole, int SenderId, string SenderName, string Content, DateTime CreatedAt);
public sealed record CreateComplaintResponseRequest(string Content);

public sealed record AdminComplaintDetailDto(
    ComplaintDto Complaint,
    BookingDetailDto Booking,
    IReadOnlyList<MessageDto> Messages);

public sealed record ResolveComplaintRequest(ComplaintResolutionAction Action, string Note, decimal? RefundAmount);
public sealed record ComplaintStatusUpdateRequest(ComplaintStatus Status);
