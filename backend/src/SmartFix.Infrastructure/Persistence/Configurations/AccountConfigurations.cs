using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;

namespace SmartFix.Infrastructure.Persistence.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.ToTable("CUSTOMERS");
        b.Property(x => x.FullName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(20);
        b.Property(x => x.PreferredLanguage).HasMaxLength(2).IsRequired();
        b.Property(x => x.Address).HasMaxLength(300);
        b.Property(x => x.BlockReason).HasMaxLength(1000);
        b.Property(x => x.DeleteReason).HasMaxLength(1000);
        b.EnumAsString(x => x.Status, "CUSTOMERS", "Status");
        b.HasIndex(x => x.NormalizedEmail).IsUnique();
        b.HasIndex(x => x.DeletedAt);
        b.HasOne(x => x.Governorate).WithMany().HasForeignKey(x => x.GovernorateId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.AreaId).OnDelete(DeleteBehavior.Restrict);
        b.Ignore(x => x.Role);
    }
}

public class TechnicianConfiguration : IEntityTypeConfiguration<Technician>
{
    public void Configure(EntityTypeBuilder<Technician> b)
    {
        b.ToTable("TECHNICIANS", t => t.HasCheckConstraint("CK_TECHNICIANS_AverageRating", "[AverageRating] >= 0 AND [AverageRating] <= 5"));
        b.Property(x => x.FullName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Nickname).HasMaxLength(40).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(20);
        b.Property(x => x.PreferredLanguage).HasMaxLength(2).IsRequired();
        b.Property(x => x.Bio).HasMaxLength(1000);
        b.Property(x => x.ProfilePhotoPath).HasMaxLength(300);
        b.Property(x => x.ProfilePhotoContentType).HasMaxLength(100);
        b.Property(x => x.VerificationNote).HasMaxLength(1000);
        b.Property(x => x.BlockReason).HasMaxLength(1000);
        b.Property(x => x.DeleteReason).HasMaxLength(1000);
        b.Property(x => x.AverageRating).HasPrecision(3, 2);
        b.Property(x => x.ConcurrencyStamp).HasMaxLength(64).IsRequired().IsConcurrencyToken();
        b.EnumAsString(x => x.Status, "TECHNICIANS", "Status");
        b.EnumAsString(x => x.VerificationStatus, "TECHNICIANS", "VerificationStatus");
        b.HasIndex(x => x.NormalizedEmail).IsUnique();
        b.HasIndex(x => new { x.VerificationStatus, x.Status, x.DeletedAt });
        b.Ignore(x => x.Role);
    }
}

public class AdminConfiguration : IEntityTypeConfiguration<Admin>
{
    public void Configure(EntityTypeBuilder<Admin> b)
    {
        b.ToTable("ADMINS");
        b.Property(x => x.FullName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        b.EnumAsString(x => x.Status, "ADMINS", "Status");
        b.HasIndex(x => x.NormalizedEmail).IsUnique();
        b.Ignore(x => x.Role);
    }
}

public class EmailRegistryConfiguration : IEntityTypeConfiguration<EmailRegistryEntry>
{
    public void Configure(EntityTypeBuilder<EmailRegistryEntry> b)
    {
        b.ToTable("EMAIL_REGISTRY");
        b.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        b.EnumAsString(x => x.Role, "EMAIL_REGISTRY", "Role", 20);
        b.HasIndex(x => x.NormalizedEmail).IsUnique();
        b.HasIndex(x => new { x.Role, x.AccountId }).IsUnique();
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("REFRESH_TOKENS");
        b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        b.Property(x => x.ReplacedByTokenHash).HasMaxLength(128);
        b.Property(x => x.RevokeReason).HasMaxLength(50);
        b.Property(x => x.CreatedByIp).HasMaxLength(64);
        b.EnumAsString(x => x.Role, "REFRESH_TOKENS", "Role", 20);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => x.FamilyId);
        b.HasIndex(x => new { x.Role, x.AccountId, x.RevokedAt });
        b.HasIndex(x => x.ExpiresAt);
        b.Ignore(x => x.IsActive);
    }
}

public class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> b)
    {
        b.ToTable("PASSWORD_RESET_TOKENS");
        b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        b.EnumAsString(x => x.Role, "PASSWORD_RESET_TOKENS", "Role", 20);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => new { x.Role, x.AccountId });
    }
}

public class IdempotencyConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> b)
    {
        b.ToTable("IDEMPOTENCY_KEYS");
        b.Property(x => x.Key).HasMaxLength(128).IsRequired();
        b.Property(x => x.Endpoint).HasMaxLength(200).IsRequired();
        b.Property(x => x.RequestHash).HasMaxLength(128).IsRequired();
        b.EnumAsString(x => x.Role, "IDEMPOTENCY_KEYS", "Role", 20);
        b.HasIndex(x => new { x.Role, x.AccountId, x.Key }).IsUnique();
        b.HasIndex(x => x.ExpiresAt);
    }
}
