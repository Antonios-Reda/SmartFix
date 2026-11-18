using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;

namespace SmartFix.Infrastructure.Persistence.Configurations;

public class GovernorateConfiguration : IEntityTypeConfiguration<Governorate>
{
    public void Configure(EntityTypeBuilder<Governorate> b)
    {
        b.ToTable("GOVERNORATES");
        b.Property(x => x.Code).HasMaxLength(10).IsRequired();
        b.Property(x => x.NameAr).HasMaxLength(100).IsRequired();
        b.Property(x => x.NameEn).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();
    }
}

public class AreaConfiguration : IEntityTypeConfiguration<Area>
{
    public void Configure(EntityTypeBuilder<Area> b)
    {
        b.ToTable("AREAS");
        b.Property(x => x.NameAr).HasMaxLength(100).IsRequired();
        b.Property(x => x.NameEn).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.GovernorateId);
        b.HasIndex(x => new { x.GovernorateId, x.NameEn }).IsUnique();
        b.HasOne(x => x.Governorate).WithMany(g => g.Areas).HasForeignKey(x => x.GovernorateId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ServiceCategoryConfiguration : IEntityTypeConfiguration<ServiceCategory>
{
    public void Configure(EntityTypeBuilder<ServiceCategory> b)
    {
        b.ToTable("SERVICE_CATEGORIES");
        b.Property(x => x.Slug).HasMaxLength(50).IsRequired();
        b.Property(x => x.NameAr).HasMaxLength(100).IsRequired();
        b.Property(x => x.NameEn).HasMaxLength(100).IsRequired();
        b.Property(x => x.DescriptionAr).HasMaxLength(500);
        b.Property(x => x.DescriptionEn).HasMaxLength(500);
        b.Property(x => x.IconKey).HasMaxLength(40).IsRequired();
        b.HasIndex(x => x.Slug).IsUnique();
        b.HasIndex(x => new { x.IsActive, x.SortOrder });
    }
}

public class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> b)
    {
        b.ToTable("SERVICES", t => t.HasCheckConstraint("CK_SERVICES_BasePrice", "[BasePrice] > 0"));
        b.Property(x => x.NameAr).HasMaxLength(150).IsRequired();
        b.Property(x => x.NameEn).HasMaxLength(150).IsRequired();
        b.Property(x => x.DescriptionAr).HasMaxLength(1000);
        b.Property(x => x.DescriptionEn).HasMaxLength(1000);
        b.Property(x => x.BasePrice).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired().HasDefaultValue("EGP");
        b.EnumAsString(x => x.PricingUnit, "SERVICES", "PricingUnit", 10);
        b.HasIndex(x => x.IsActive);
        b.HasIndex(x => new { x.CategoryId, x.IsActive });
        b.HasOne(x => x.Category).WithMany(c => c.Services).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PlatformSettingConfiguration : IEntityTypeConfiguration<PlatformSetting>
{
    public void Configure(EntityTypeBuilder<PlatformSetting> b)
    {
        b.ToTable("PLATFORM_SETTINGS");
        b.Property(x => x.Key).HasMaxLength(60).IsRequired();
        b.Property(x => x.Value).HasMaxLength(500).IsRequired();
        b.Property(x => x.Description).HasMaxLength(300);
        b.HasIndex(x => x.Key).IsUnique();
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("AUDIT_LOGS");
        b.Property(x => x.AdminEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.Action).HasMaxLength(100).IsRequired();
        b.Property(x => x.EntityType).HasMaxLength(60).IsRequired();
        b.Property(x => x.EntityId).HasMaxLength(60);
        b.Property(x => x.IpAddress).HasMaxLength(64);
        b.Property(x => x.CorrelationId).HasMaxLength(64);
        b.HasIndex(x => x.CreatedAt);
        b.HasIndex(x => x.AdminId);
        b.HasIndex(x => new { x.EntityType, x.EntityId });
    }
}
