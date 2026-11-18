using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

public class Complaint : BaseEntity
{
    public int BookingId { get; set; }
    public int CustomerId { get; set; }
    public int TechnicianId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ComplaintStatus Status { get; set; } = ComplaintStatus.OPEN;
    public ComplaintResolutionAction? ResolutionAction { get; set; }
    public string? ResolutionNote { get; set; }
    public decimal? RefundAmount { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public int? ResolvedByAdminId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Booking Booking { get; set; } = null!;
    public Customer Customer { get; set; } = null!;
    public Technician Technician { get; set; } = null!;
    public ICollection<ComplaintEvidence> Evidence { get; set; } = new List<ComplaintEvidence>();
    public ICollection<ComplaintResponse> Responses { get; set; } = new List<ComplaintResponse>();
}

/// <summary>
/// A response posted on a complaint by one of its parties: the technician the complaint is about, the customer who
/// filed it, or an administrator. Responses are append-only (never edited or deleted) so the thread is an audit trail.
/// </summary>
public class ComplaintResponse : BaseEntity
{
    public int ComplaintId { get; set; }
    public UserRole SenderRole { get; set; }
    /// <summary>Id of the technician / customer / admin account that posted the response (interpreted with <see cref="SenderRole"/>).</summary>
    public int SenderId { get; set; }
    public string Content { get; set; } = string.Empty;
    public Complaint Complaint { get; set; } = null!;
}

public class ComplaintEvidence : BaseEntity, IStoredFile
{
    public int ComplaintId { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string? OriginalFileName { get; set; }
    public Complaint Complaint { get; set; } = null!;
}
