namespace SmartFix.Domain.Common;

/// <summary>Base class for all persisted entities. Timestamps are always UTC.</summary>
public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Marker for account entities that support soft deletion.</summary>
public interface ISoftDeletable
{
    DateTime? DeletedAt { get; set; }
    string? DeleteReason { get; set; }
}

/// <summary>Common shape shared by the three independent account tables.</summary>
public interface IAccount
{
    int Id { get; }
    string Email { get; set; }
    string NormalizedEmail { get; set; }
    string PasswordHash { get; set; }
    string FullName { get; set; }
    Enums.AccountStatus Status { get; set; }
    int FailedLoginAttempts { get; set; }
    DateTime? LockoutEndUtc { get; set; }
    DateTime? PasswordChangedAt { get; set; }
    Enums.UserRole Role { get; }
}

/// <summary>Common shape for privately stored uploaded files.</summary>
public interface IStoredFile
{
    string StoragePath { get; set; }
    string ContentType { get; set; }
    long SizeBytes { get; set; }
}
