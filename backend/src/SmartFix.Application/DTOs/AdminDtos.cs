using SmartFix.Domain.Enums;

namespace SmartFix.Application.DTOs;

public sealed record AdminDashboardDto(
    int PendingVerifications,
    int OpenBookings,
    int OpenComplaints,
    int PaymentsAwaitingReview,
    int TotalCustomers,
    int TotalTechnicians,
    int VerifiedTechnicians,
    int PendingPayouts,
    int SettlementsAwaitingVerification,
    decimal OutstandingCommission,
    IReadOnlyDictionary<string, int> BookingsByStatus,
    IReadOnlyList<AuditLogDto> RecentAudit);

public sealed record AdminTechnicianListItemDto(
    int Id, string FullName, string Nickname, string Email, string? Phone, VerificationStatus VerificationStatus,
    AccountStatus Status, DateTime? DeletedAt, decimal AverageRating, int RatingCount, int ActiveBookings, int DocumentCount, DateTime CreatedAt);

public sealed record AdminTechnicianDetailDto(
    TechnicianProfileDto Profile,
    string? BlockReason,
    DateTime? BlockedAt,
    DateTime? DeletedAt,
    string? DeleteReason,
    DateTime? VerifiedAt,
    int PenaltyPoints,
    int ActiveBookings,
    int CompletedBookings,
    IReadOnlyList<BookingSummaryDto> RecentBookings);

public sealed record AdminCustomerDto(
    int Id, string FullName, string Email, string? Phone, AccountStatus Status, string? BlockReason, DateTime? DeletedAt,
    int BookingsCount, DateTime CreatedAt);

public sealed record VerificationDecisionRequest(string? Note);
public sealed record ReasonRequest(string Reason);

public sealed record AuditLogDto(int Id, int AdminId, string AdminEmail, string Action, string EntityType, string? EntityId, string? MetadataJson, DateTime CreatedAt);

public sealed record AdminBookingLocationDto(int BookingId, LocationUpdateDto? LastLocation, IReadOnlyList<LocationUpdateDto> Recent);
