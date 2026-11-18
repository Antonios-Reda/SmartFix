using SmartFix.Domain.Enums;

namespace SmartFix.Application.DTOs;

public sealed record GovernorateDto(int Id, string Code, string NameAr, string NameEn);
public sealed record AreaDto(int Id, int GovernorateId, string NameAr, string NameEn);

public sealed record ServiceCategoryDto(
    int Id, string Slug, string NameAr, string NameEn, string? DescriptionAr, string? DescriptionEn,
    string IconKey, int SortOrder, bool IsActive, int ServicesCount);

public sealed record ServiceDto(
    int Id, int CategoryId, string CategoryNameAr, string CategoryNameEn, string NameAr, string NameEn,
    string? DescriptionAr, string? DescriptionEn, PricingUnit PricingUnit, decimal BasePrice, string Currency, bool IsActive);

public sealed record CategoryWithServicesDto(ServiceCategoryDto Category, IReadOnlyList<ServiceDto> Services);

public sealed record UpsertCategoryRequest(
    string Slug, string NameAr, string NameEn, string? DescriptionAr, string? DescriptionEn, string IconKey, int SortOrder, bool IsActive);

public sealed record UpsertServiceRequest(
    int CategoryId, string NameAr, string NameEn, string? DescriptionAr, string? DescriptionEn,
    PricingUnit PricingUnit, decimal BasePrice, string Currency, bool IsActive);

public sealed record PriceQuoteDto(
    PricingUnit PricingUnit, decimal UnitPrice, decimal Quantity, decimal BaseAmount, bool IsUrgent, decimal UrgentRate,
    decimal UrgentFee, decimal TotalAmount, decimal CommissionRate, decimal CommissionAmount, decimal TechnicianPayout, string Currency);

public sealed record PlatformSettingsDto(
    decimal CommissionRate, decimal UrgentSurchargeRate, int MaxActiveBookingsPerTechnician, double EtaAverageSpeedKmh,
    decimal MaxQuantity, string? BankName, string? BankAccountName, string? BankAccountNumber, string? BankIban, string? BankInstructions,
    string? InstaPayHandle, string? InstaPayMobile, string? InstaPayAccountName, string? InstaPayInstructions,
    bool BankConfigured, bool InstaPayConfigured, DateTime? UpdatedAt);

public sealed record UpdatePlatformSettingsRequest(
    decimal CommissionRate, decimal UrgentSurchargeRate, int MaxActiveBookingsPerTechnician, double EtaAverageSpeedKmh,
    decimal MaxQuantity, string? BankName, string? BankAccountName, string? BankAccountNumber, string? BankIban, string? BankInstructions,
    string? InstaPayHandle, string? InstaPayMobile, string? InstaPayAccountName, string? InstaPayInstructions);

/// <summary>Scheduling rules published to clients. Times are Cairo wall-clock values formatted without an offset.</summary>
public sealed record ScheduleInfoDto(string TimeZone, DateTime NowLocal, DateTime NowUtc, int SlotMinutes, string DayStart, string DayEnd, int HorizonDays, DateTime NextAvailableSlot);
