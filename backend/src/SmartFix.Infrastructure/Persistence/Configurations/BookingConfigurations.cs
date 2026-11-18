using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;

namespace SmartFix.Infrastructure.Persistence.Configurations;

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> b)
    {
        b.ToTable("BOOKINGS", t =>
        {
            t.HasCheckConstraint("CK_BOOKINGS_Quantity", "[Quantity] > 0");
            t.HasCheckConstraint("CK_BOOKINGS_Amounts", "[UnitPrice] > 0 AND [BaseAmount] >= 0 AND [UrgentFee] >= 0 AND [TotalAmount] >= 0 AND [CommissionAmount] >= 0 AND [TechnicianPayout] >= 0");
        });
        b.Property(x => x.ServiceNameAr).HasMaxLength(150).IsRequired();
        b.Property(x => x.ServiceNameEn).HasMaxLength(150).IsRequired();
        b.Property(x => x.UnitPrice).HasPrecision(12, 2);
        b.Property(x => x.Quantity).HasPrecision(9, 2);
        b.Property(x => x.BaseAmount).HasPrecision(12, 2);
        b.Property(x => x.UrgentRate).HasPrecision(5, 4);
        b.Property(x => x.UrgentFee).HasPrecision(12, 2);
        b.Property(x => x.TotalAmount).HasPrecision(12, 2);
        b.Property(x => x.CommissionRate).HasPrecision(5, 4);
        b.Property(x => x.CommissionAmount).HasPrecision(12, 2);
        b.Property(x => x.TechnicianPayout).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.DeclineReason).HasMaxLength(500);
        b.Property(x => x.CancelReason).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.EnumAsString(x => x.Status, "BOOKINGS", "Status", 20);
        b.EnumAsString(x => x.PricingUnit, "BOOKINGS", "PricingUnit", 10);
        b.HasIndex(x => new { x.TechnicianId, x.Status });
        b.HasIndex(x => new { x.CustomerId, x.Status });
        b.HasIndex(x => x.ServiceRequestId);
        b.HasIndex(x => new { x.Status, x.CreatedAt });
        // Financial records: never cascade.
        b.HasOne(x => x.ServiceRequest).WithMany(r => r.Bookings).HasForeignKey(x => x.ServiceRequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class WorkPhotoConfiguration : IEntityTypeConfiguration<WorkPhoto>
{
    public void Configure(EntityTypeBuilder<WorkPhoto> b)
    {
        b.ToTable("WORK_PHOTOS");
        b.Property(x => x.StoragePath).HasMaxLength(300).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.EnumAsString(x => x.Type, "WORK_PHOTOS", "Type", 10);
        b.HasIndex(x => new { x.BookingId, x.Type });
        b.HasOne(x => x.Booking).WithMany(k => k.WorkPhotos).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> b)
    {
        b.ToTable("MESSAGES");
        b.Property(x => x.Content).HasMaxLength(2000).IsRequired();
        b.EnumAsString(x => x.SenderRole, "MESSAGES", "SenderRole", 20);
        b.HasIndex(x => new { x.BookingId, x.SentAt });
        b.HasOne(x => x.Booking).WithMany(k => k.Messages).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("NOTIFICATIONS");
        b.Property(x => x.ReferenceType).HasMaxLength(40);
        b.EnumAsString(x => x.RecipientRole, "NOTIFICATIONS", "RecipientRole", 20);
        b.EnumAsString(x => x.Type, "NOTIFICATIONS", "Type", 40);
        b.HasIndex(x => new { x.RecipientRole, x.RecipientId, x.IsRead, x.CreatedAt });
    }
}

public class LocationLogConfiguration : IEntityTypeConfiguration<LocationLog>
{
    public void Configure(EntityTypeBuilder<LocationLog> b)
    {
        b.ToTable("LOCATION_LOGS", t => t.HasCheckConstraint("CK_LOCATION_LOGS_Coordinates", "[Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180"));
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.Property(x => x.AccuracyMeters).HasPrecision(8, 1);
        b.HasIndex(x => new { x.BookingId, x.RecordedAt });
        b.HasIndex(x => x.RecordedAt);
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> b)
    {
        b.ToTable("REVIEWS", t => t.HasCheckConstraint("CK_REVIEWS_Rating", "[Rating] BETWEEN 1 AND 5"));
        b.Property(x => x.Comment).HasMaxLength(1000);
        b.HasIndex(x => x.BookingId).IsUnique();
        b.HasIndex(x => new { x.TechnicianId, x.CreatedAt });
        b.HasOne(x => x.Booking).WithOne(k => k.Review).HasForeignKey<Review>(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
    }
}
