using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

public class ServiceRequest : BaseEntity
{
    public int CustomerId { get; set; }
    public int ServiceId { get; set; }
    public int CategoryId { get; set; }
    public string Description { get; set; } = string.Empty;
    public int GovernorateId { get; set; }
    public int AreaId { get; set; }
    public string Address { get; set; } = string.Empty;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public DateTime PreferredDate { get; set; }
    public bool IsUrgent { get; set; }
    public decimal Quantity { get; set; } = 1;
    public ServiceRequestStatus Status { get; set; } = ServiceRequestStatus.Open;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Customer Customer { get; set; } = null!;
    public Service Service { get; set; } = null!;
    public ServiceCategory Category { get; set; } = null!;
    public Governorate Governorate { get; set; } = null!;
    public Area Area { get; set; } = null!;
    public ICollection<RequestImage> Images { get; set; } = new List<RequestImage>();
    public AiAnalysis? AiAnalysis { get; set; }
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}

public class RequestImage : BaseEntity, IStoredFile
{
    public int ServiceRequestId { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public ServiceRequest ServiceRequest { get; set; } = null!;
}

public class AiAnalysis : BaseEntity
{
    public int ServiceRequestId { get; set; }
    public AiAnalysisStatus Status { get; set; } = AiAnalysisStatus.Completed;
    public string? PredictedCategory { get; set; }
    public int? PredictedCategoryId { get; set; }
    public decimal Confidence { get; set; }
    public string? ClarificationAnswers { get; set; }
    public string? AiSummary { get; set; }
    public string ModelVersion { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public ServiceRequest ServiceRequest { get; set; } = null!;
}

public class Favorite : BaseEntity
{
    public int CustomerId { get; set; }
    public int TechnicianId { get; set; }
    public Customer Customer { get; set; } = null!;
    public Technician Technician { get; set; } = null!;
}
