using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;

namespace SmartFix.Infrastructure.Persistence.Configurations;

public class ServiceRequestConfiguration : IEntityTypeConfiguration<ServiceRequest>
{
    public void Configure(EntityTypeBuilder<ServiceRequest> b)
    {
        b.ToTable("SERVICE_REQUESTS", t => t.HasCheckConstraint("CK_SERVICE_REQUESTS_Quantity", "[Quantity] > 0"));
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Address).HasMaxLength(300).IsRequired();
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.Property(x => x.Quantity).HasPrecision(9, 2);
        b.EnumAsString(x => x.Status, "SERVICE_REQUESTS", "Status", 20);
        b.HasIndex(x => new { x.CustomerId, x.Status });
        b.HasIndex(x => new { x.CategoryId, x.AreaId, x.Status });
        b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Governorate).WithMany().HasForeignKey(x => x.GovernorateId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.AreaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AiAnalysis).WithOne(a => a.ServiceRequest).HasForeignKey<AiAnalysis>(a => a.ServiceRequestId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class RequestImageConfiguration : IEntityTypeConfiguration<RequestImage>
{
    public void Configure(EntityTypeBuilder<RequestImage> b)
    {
        b.ToTable("REQUEST_IMAGES");
        b.Property(x => x.StoragePath).HasMaxLength(300).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.ServiceRequestId);
        b.HasOne(x => x.ServiceRequest).WithMany(r => r.Images).HasForeignKey(x => x.ServiceRequestId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class AiAnalysisConfiguration : IEntityTypeConfiguration<AiAnalysis>
{
    public void Configure(EntityTypeBuilder<AiAnalysis> b)
    {
        b.ToTable("AI_ANALYSES", t => t.HasCheckConstraint("CK_AI_ANALYSES_Confidence", "[Confidence] >= 0 AND [Confidence] <= 1"));
        b.Property(x => x.PredictedCategory).HasMaxLength(50);
        b.Property(x => x.Confidence).HasPrecision(5, 4);
        b.Property(x => x.AiSummary).HasMaxLength(1000);
        b.Property(x => x.ModelVersion).HasMaxLength(100).IsRequired();
        b.Property(x => x.Provider).HasMaxLength(30).IsRequired();
        b.EnumAsString(x => x.Status, "AI_ANALYSES", "Status", 20);
        b.HasIndex(x => x.ServiceRequestId).IsUnique();
    }
}

public class FavoriteConfiguration : IEntityTypeConfiguration<Favorite>
{
    public void Configure(EntityTypeBuilder<Favorite> b)
    {
        b.ToTable("FAVORITES");
        b.HasIndex(x => new { x.CustomerId, x.TechnicianId }).IsUnique();
        b.HasOne(x => x.Customer).WithMany(c => c.Favorites).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TechnicianVerificationDocConfiguration : IEntityTypeConfiguration<TechnicianVerificationDoc>
{
    public void Configure(EntityTypeBuilder<TechnicianVerificationDoc> b)
    {
        b.ToTable("TECHNICIAN_VERIFICATION_DOCS");
        b.Property(x => x.StoragePath).HasMaxLength(300).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(200);
        b.EnumAsString(x => x.DocType, "TECHNICIAN_VERIFICATION_DOCS", "DocType", 30);
        b.HasIndex(x => new { x.TechnicianId, x.DocType });
        b.HasOne(x => x.Technician).WithMany(t => t.VerificationDocs).HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TechnicianAreaConfiguration : IEntityTypeConfiguration<TechnicianArea>
{
    public void Configure(EntityTypeBuilder<TechnicianArea> b)
    {
        b.ToTable("TECHNICIAN_AREAS");
        b.HasIndex(x => new { x.TechnicianId, x.AreaId }).IsUnique();
        b.HasIndex(x => x.AreaId);
        b.HasOne(x => x.Technician).WithMany(t => t.Areas).HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.AreaId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TechnicianSkillConfiguration : IEntityTypeConfiguration<TechnicianSkill>
{
    public void Configure(EntityTypeBuilder<TechnicianSkill> b)
    {
        b.ToTable("TECHNICIAN_SKILLS");
        b.HasIndex(x => new { x.TechnicianId, x.ServiceCategoryId }).IsUnique();
        b.HasIndex(x => x.ServiceCategoryId);
        b.HasOne(x => x.Technician).WithMany(t => t.Skills).HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ServiceCategory).WithMany().HasForeignKey(x => x.ServiceCategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AvailabilitySlotConfiguration : IEntityTypeConfiguration<AvailabilitySlot>
{
    public void Configure(EntityTypeBuilder<AvailabilitySlot> b)
    {
        b.ToTable("AVAILABILITY_SLOTS", t => t.HasCheckConstraint("CK_AVAILABILITY_SLOTS_DayOfWeek", "[DayOfWeek] BETWEEN 0 AND 6"));
        b.HasIndex(x => new { x.TechnicianId, x.DayOfWeek });
        b.HasOne(x => x.Technician).WithMany(t => t.AvailabilitySlots).HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Cascade);
    }
}
