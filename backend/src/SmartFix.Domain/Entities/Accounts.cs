using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

public class Customer : BaseEntity, IAccount, ISoftDeletable
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string PreferredLanguage { get; set; } = "ar";
    public int? GovernorateId { get; set; }
    public int? AreaId { get; set; }
    public string? Address { get; set; }
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public string? BlockReason { get; set; }
    public DateTime? BlockedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeleteReason { get; set; }
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutEndUtc { get; set; }
    public DateTime? PasswordChangedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public UserRole Role => UserRole.Customer;

    public Governorate? Governorate { get; set; }
    public Area? Area { get; set; }
    public ICollection<Favorite> Favorites { get; set; } = new List<Favorite>();
}

public class Technician : BaseEntity, IAccount, ISoftDeletable
{
    public string FullName { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string PreferredLanguage { get; set; } = "ar";
    public string? Bio { get; set; }
    public int YearsOfExperience { get; set; }
    public string? ProfilePhotoPath { get; set; }
    public string? ProfilePhotoContentType { get; set; }
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.PendingVerification;
    public string? VerificationNote { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public int? VerifiedByAdminId { get; set; }
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public string? BlockReason { get; set; }
    public DateTime? BlockedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeleteReason { get; set; }
    public bool IsAvailable { get; set; } = true;
    public decimal AverageRating { get; set; }
    public int RatingCount { get; set; }
    public int PenaltyPoints { get; set; }
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutEndUtc { get; set; }
    public DateTime? PasswordChangedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Provider-agnostic optimistic concurrency token. It is rotated whenever the technician
    /// accepts a booking so concurrent acceptances cannot exceed the active-booking limit.
    /// </summary>
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    public UserRole Role => UserRole.Technician;

    public ICollection<TechnicianSkill> Skills { get; set; } = new List<TechnicianSkill>();
    public ICollection<TechnicianArea> Areas { get; set; } = new List<TechnicianArea>();
    public ICollection<AvailabilitySlot> AvailabilitySlots { get; set; } = new List<AvailabilitySlot>();
    public ICollection<TechnicianVerificationDoc> VerificationDocs { get; set; } = new List<TechnicianVerificationDoc>();
    /// <summary>The technician's own receiving account(s) for payouts; null until configured. Never part of public profiles.</summary>
    public TechnicianPayoutDetails? PayoutDetails { get; set; }
}

public class Admin : BaseEntity, IAccount
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutEndUtc { get; set; }
    public DateTime? PasswordChangedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public UserRole Role => UserRole.Admin;
}

/// <summary>
/// Global registry guaranteeing that an email address is unique across CUSTOMERS, TECHNICIANS and ADMINS
/// without introducing a shared USERS table. Rows are inserted in the same transaction as the account.
/// </summary>
public class EmailRegistryEntry : BaseEntity
{
    public string NormalizedEmail { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public int AccountId { get; set; }
}

public class RefreshToken : BaseEntity
{
    public string TokenHash { get; set; } = string.Empty;
    public Guid FamilyId { get; set; }
    public UserRole Role { get; set; }
    public int AccountId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokeReason { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? CreatedByIp { get; set; }
    public bool IsActive => RevokedAt is null && ExpiresAt > DateTime.UtcNow;
}

public class PasswordResetToken : BaseEntity
{
    public UserRole Role { get; set; }
    public int AccountId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime? InvalidatedAt { get; set; }
}

public class IdempotencyRecord : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public int AccountId { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public int? ResponseStatusCode { get; set; }
    public string? ResponseBody { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
