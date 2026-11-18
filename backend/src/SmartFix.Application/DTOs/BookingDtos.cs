using SmartFix.Domain.Enums;

namespace SmartFix.Application.DTOs;

public sealed record CreateBookingRequest(int ServiceRequestId, int TechnicianId);
public sealed record BookingReasonRequest(string? Reason);
public sealed record ChangeBookingStatusRequest(BookingStatus Status);

public sealed record PartySummaryDto(int Id, string DisplayName, string? Phone, string? PhotoUrl, decimal? AverageRating);

public sealed record BookingSummaryDto(
    int Id,
    BookingStatus Status,
    int ServiceRequestId,
    string ServiceNameAr,
    string ServiceNameEn,
    PartySummaryDto Customer,
    PartySummaryDto Technician,
    decimal TotalAmount,
    string Currency,
    bool IsUrgent,
    DateTime PreferredDate,
    string AreaNameAr,
    string AreaNameEn,
    PaymentStatus? PaymentStatus,
    bool HasOpenComplaint,
    DateTime CreatedAt);

public sealed record BookingDetailDto(
    int Id,
    BookingStatus Status,
    int ServiceRequestId,
    string ServiceNameAr,
    string ServiceNameEn,
    string CategoryNameAr,
    string CategoryNameEn,
    string Description,
    PartySummaryDto Customer,
    PartySummaryDto Technician,
    PriceQuoteDto Quote,
    string Address,
    string GovernorateNameAr,
    string GovernorateNameEn,
    string AreaNameAr,
    string AreaNameEn,
    decimal? Latitude,
    decimal? Longitude,
    DateTime PreferredDate,
    DateTime? AcceptedAt,
    DateTime? DeclinedAt,
    string? DeclineReason,
    DateTime? CancelledAt,
    string? CancelReason,
    DateTime? OnTheWayAt,
    DateTime? ArrivedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    DateTime? ClosedAt,
    bool TrackingActive,
    DateTime? TrackingConsentAt,
    IReadOnlyList<WorkPhotoDto> WorkPhotos,
    IReadOnlyList<FileRefDto> RequestImages,
    PaymentDto? Payment,
    ReviewDto? Review,
    IReadOnlyList<ComplaintDto> Complaints,
    bool HasOpenComplaint,
    bool CanClose,
    IReadOnlyList<BookingStatus> AllowedTransitions,
    /// <summary>Technician + cash + on site + not yet paid: the "Confirm cash received" action is available.</summary>
    bool CanConfirmCashReceived,
    /// <summary>Stable error code explaining why the technician's next step is blocked by the payment (null when not blocked).</summary>
    string? NextStepBlockedCode,
    DateTime CreatedAt);

public sealed record WorkPhotoDto(int Id, WorkPhotoType Type, string Url, DateTime UploadedAt);

public sealed record MessageDto(int Id, int BookingId, UserRole SenderRole, int SenderId, string SenderName, string Content, DateTime SentAt, DateTime? ReadAt);
public sealed record SendMessageRequest(string Content);

public sealed record NotificationDto(int Id, NotificationType Type, string? ReferenceType, int? ReferenceId, string? DataJson, bool IsRead, DateTime CreatedAt);

public sealed record LocationUpdateDto(int BookingId, double Latitude, double Longitude, double? AccuracyMeters, DateTime RecordedAt);

public sealed record TrackingSnapshotDto(
    int BookingId,
    BookingStatus Status,
    bool TrackingActive,
    DateTime? TrackingConsentAt,
    LocationUpdateDto? LastLocation,
    double? DestinationLatitude,
    double? DestinationLongitude,
    double? DistanceKm,
    double? EtaMinutes,
    double AverageSpeedKmh);

public sealed record ReviewDto(int Id, int BookingId, int TechnicianId, int Rating, string? Comment, string CustomerDisplayName, string ServiceNameAr, string ServiceNameEn, DateTime CreatedAt);
public sealed record CreateReviewRequest(int Rating, string? Comment);
