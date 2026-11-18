using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

public class Booking : BaseEntity
{
    public int ServiceRequestId { get; set; }
    public int CustomerId { get; set; }
    public int TechnicianId { get; set; }
    public BookingStatus Status { get; set; } = BookingStatus.REQUESTED;

    // ----- Financial snapshot (immutable after creation) -----
    public int ServiceId { get; set; }
    public string ServiceNameAr { get; set; } = string.Empty;
    public string ServiceNameEn { get; set; } = string.Empty;
    public PricingUnit PricingUnit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Quantity { get; set; }
    public decimal BaseAmount { get; set; }
    public bool IsUrgent { get; set; }
    public decimal UrgentRate { get; set; }
    public decimal UrgentFee { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal CommissionRate { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal TechnicianPayout { get; set; }
    public string Currency { get; set; } = "EGP";

    // ----- Lifecycle timestamps -----
    public DateTime? AcceptedAt { get; set; }
    public DateTime? DeclinedAt { get; set; }
    public string? DeclineReason { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public DateTime? OnTheWayAt { get; set; }
    public DateTime? ArrivedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public int? ClosedByAdminId { get; set; }

    // ----- GPS tracking session -----
    public DateTime? TrackingConsentAt { get; set; }
    public bool TrackingActive { get; set; }
    public DateTime? TrackingStoppedAt { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public byte[]? RowVersion { get; set; }

    public ServiceRequest ServiceRequest { get; set; } = null!;
    public Customer Customer { get; set; } = null!;
    public Technician Technician { get; set; } = null!;
    public Payment? Payment { get; set; }
    public Review? Review { get; set; }
    public ICollection<WorkPhoto> WorkPhotos { get; set; } = new List<WorkPhoto>();
    public ICollection<Message> Messages { get; set; } = new List<Message>();
    public ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();
}

public class WorkPhoto : BaseEntity, IStoredFile
{
    public int BookingId { get; set; }
    public WorkPhotoType Type { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public Booking Booking { get; set; } = null!;
}

public class Message : BaseEntity
{
    public int BookingId { get; set; }
    public UserRole SenderRole { get; set; }
    public int SenderId { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
    public Booking Booking { get; set; } = null!;
}

public class Notification : BaseEntity
{
    public UserRole RecipientRole { get; set; }
    public int RecipientId { get; set; }
    public NotificationType Type { get; set; }
    public string? ReferenceType { get; set; }
    public int? ReferenceId { get; set; }
    public string? DataJson { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
}

public class LocationLog : BaseEntity
{
    public int BookingId { get; set; }
    public int TechnicianId { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public decimal? AccuracyMeters { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
    public Booking Booking { get; set; } = null!;
}

public class Review : BaseEntity
{
    public int BookingId { get; set; }
    public int CustomerId { get; set; }
    public int TechnicianId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public Booking Booking { get; set; } = null!;
    public Customer Customer { get; set; } = null!;
    public Technician Technician { get; set; } = null!;
}
