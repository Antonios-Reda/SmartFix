using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

public class Governorate : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public ICollection<Area> Areas { get; set; } = new List<Area>();
}

public class Area : BaseEntity
{
    public int GovernorateId { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public Governorate Governorate { get; set; } = null!;
}

public class ServiceCategory : BaseEntity
{
    /// <summary>Stable machine-readable key (e.g. "plumbing") used by the AI classifier and seed data.</summary>
    public string Slug { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? DescriptionAr { get; set; }
    public string? DescriptionEn { get; set; }
    public string IconKey { get; set; } = "build";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Service> Services { get; set; } = new List<Service>();
}

public class Service : BaseEntity
{
    public int CategoryId { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? DescriptionAr { get; set; }
    public string? DescriptionEn { get; set; }
    public PricingUnit PricingUnit { get; set; }
    public decimal BasePrice { get; set; }
    public string Currency { get; set; } = "EGP";
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ServiceCategory Category { get; set; } = null!;
}

public class PlatformSetting : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int? UpdatedByAdminId { get; set; }
}

/// <summary>Well-known platform setting keys.</summary>
public static class SettingKeys
{
    public const string CommissionRate = "CommissionRate";
    public const string UrgentSurchargeRate = "UrgentSurchargeRate";
    public const string MaxActiveBookingsPerTechnician = "MaxActiveBookingsPerTechnician";
    public const string EtaAverageSpeedKmh = "EtaAverageSpeedKmh";
    public const string MaxQuantity = "MaxQuantity";
    public const string BankName = "BankName";
    public const string BankAccountName = "BankAccountName";
    public const string BankAccountNumber = "BankAccountNumber";
    public const string BankIban = "BankIban";
    public const string BankInstructions = "BankInstructions";
    public const string InstaPayHandle = "InstaPayHandle";
    public const string InstaPayMobile = "InstaPayMobile";
    public const string InstaPayAccountName = "InstaPayAccountName";
    public const string InstaPayInstructions = "InstaPayInstructions";

    public static readonly string[] All =
    {
        CommissionRate, UrgentSurchargeRate, MaxActiveBookingsPerTechnician, EtaAverageSpeedKmh, MaxQuantity,
        BankName, BankAccountName, BankAccountNumber, BankIban, BankInstructions,
        InstaPayHandle, InstaPayMobile, InstaPayAccountName, InstaPayInstructions
    };
}

public class AuditLog : BaseEntity
{
    public int AdminId { get; set; }
    public string AdminEmail { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? MetadataJson { get; set; }
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
}
