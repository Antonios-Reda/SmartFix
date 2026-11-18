using SmartFix.Domain.Enums;

namespace SmartFix.Application.DTOs;

public sealed record CustomerProfileDto(
    int Id, string FullName, string Email, string? Phone, string PreferredLanguage, int? GovernorateId, int? AreaId, string? Address, DateTime CreatedAt);

public sealed record UpdateCustomerProfileRequest(string FullName, string? Phone, string PreferredLanguage, int? GovernorateId, int? AreaId, string? Address);
public sealed record UpdateLanguageRequest(string PreferredLanguage);

public sealed record CustomerDashboardDto(
    int OpenRequests, int ActiveBookings, int CompletedBookings, int PendingPayments, int UnreadNotifications,
    IReadOnlyList<BookingSummaryDto> RecentBookings);

public sealed record VerificationDocDto(int Id, VerificationDocType DocType, string Url, string? FileName, DateTime UploadedAt);

public sealed record TechnicianProfileDto(
    int Id,
    string FullName,
    string Nickname,
    string Email,
    string? Phone,
    string PreferredLanguage,
    string? Bio,
    int YearsOfExperience,
    string? PhotoUrl,
    VerificationStatus VerificationStatus,
    string? VerificationNote,
    AccountStatus Status,
    bool IsAvailable,
    decimal AverageRating,
    int RatingCount,
    IReadOnlyList<ServiceCategoryDto> Skills,
    IReadOnlyList<AreaDto> Areas,
    IReadOnlyList<AvailabilitySlotDto> Availability,
    IReadOnlyList<VerificationDocDto> Documents,
    DateTime CreatedAt);

public sealed record UpdateTechnicianProfileRequest(
    string FullName, string Nickname, string? Phone, string PreferredLanguage, string? Bio, int YearsOfExperience, bool IsAvailable);

public sealed record UpdateSkillsRequest(int[] CategoryIds);
public sealed record UpdateAreasRequest(int[] AreaIds);
public sealed record UpdateAvailabilityRequest(IReadOnlyList<AvailabilitySlotDto> Slots);

public sealed record TechnicianDashboardDto(
    VerificationStatus VerificationStatus,
    string? VerificationNote,
    bool ProfileComplete,
    int PendingRequests,
    int ActiveBookings,
    int CompletedBookings,
    int MaxActiveBookings,
    decimal AverageRating,
    int RatingCount,
    PayoutSummaryDto Payouts,
    decimal OutstandingCommission,
    bool IsBlockedFromNewJobs,
    IReadOnlyList<BookingSummaryDto> RecentBookings);
