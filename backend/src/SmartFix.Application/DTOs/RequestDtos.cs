using SmartFix.Domain.Enums;

namespace SmartFix.Application.DTOs;

/// <summary>Framework-agnostic representation of an uploaded file (mapped from IFormFile in the API layer).</summary>
public sealed record UploadedFile(Stream Content, string? FileName, long Length);

public sealed record CreateServiceRequestCommand(
    int ServiceId,
    string Description,
    int GovernorateId,
    int AreaId,
    string Address,
    decimal? Latitude,
    decimal? Longitude,
    DateTime PreferredDate,
    bool IsUrgent,
    decimal Quantity);

public sealed record FileRefDto(int Id, string Url, string? FileName, string ContentType, DateTime CreatedAt);

public sealed record AiAnalysisDto(
    AiAnalysisStatus Status,
    string? PredictedCategory,
    int? PredictedCategoryId,
    string? PredictedCategoryNameAr,
    string? PredictedCategoryNameEn,
    decimal Confidence,
    IReadOnlyList<string> ClarificationQuestions,
    string? AiSummary,
    string ModelVersion,
    string Provider,
    bool MatchesSelectedCategory,
    DateTime CreatedAt);

public sealed record ServiceRequestSummaryDto(
    int Id, ServiceRequestStatus Status, string ServiceNameAr, string ServiceNameEn, string CategoryNameAr, string CategoryNameEn,
    string GovernorateNameAr, string GovernorateNameEn, string AreaNameAr, string AreaNameEn,
    DateTime PreferredDate, bool IsUrgent, decimal Quantity, PricingUnit PricingUnit, decimal EstimatedTotal, string Currency,
    int? ActiveBookingId, BookingStatus? ActiveBookingStatus, DateTime CreatedAt);

public sealed record ServiceRequestDetailDto(
    int Id,
    ServiceRequestStatus Status,
    ServiceDto Service,
    string Description,
    GovernorateDto Governorate,
    AreaDto Area,
    string Address,
    decimal? Latitude,
    decimal? Longitude,
    DateTime PreferredDate,
    bool IsUrgent,
    decimal Quantity,
    PriceQuoteDto EstimatedQuote,
    IReadOnlyList<FileRefDto> Images,
    AiAnalysisDto? AiAnalysis,
    IReadOnlyList<BookingSummaryDto> Bookings,
    DateTime CreatedAt);

public sealed record TechnicianSuggestionDto(
    int Id,
    string DisplayName,
    string? PhotoUrl,
    decimal AverageRating,
    int RatingCount,
    int YearsOfExperience,
    string? Bio,
    IReadOnlyList<string> SkillsAr,
    IReadOnlyList<string> SkillsEn,
    bool CoversArea,
    bool IsAvailableNow,
    int ActiveBookings,
    bool IsFavorite,
    int MatchScore);

public sealed record AvailabilitySlotDto(int DayOfWeek, string StartTime, string EndTime);

public sealed record TechnicianPublicProfileDto(
    int Id,
    string DisplayName,
    string? FullName,
    string? PhotoUrl,
    string? Bio,
    int YearsOfExperience,
    decimal AverageRating,
    int RatingCount,
    int CompletedJobs,
    IReadOnlyList<ServiceCategoryDto> Skills,
    IReadOnlyList<AreaDto> Areas,
    IReadOnlyList<AvailabilitySlotDto> Availability,
    bool IsAvailable,
    bool IsFavorite,
    IReadOnlyList<ReviewDto> RecentReviews);

public sealed record FavoriteDto(int TechnicianId, string DisplayName, string? PhotoUrl, decimal AverageRating, int RatingCount, IReadOnlyList<string> SkillsAr, IReadOnlyList<string> SkillsEn, DateTime CreatedAt);

public sealed record RescheduleRequest(DateTime PreferredDate);
