using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

public class CommunityPost : BaseEntity
{
    public int TechnicianId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    /// <summary>Comma separated, lower-cased tags.</summary>
    public string Tags { get; set; } = string.Empty;
    public ContentStatus Status { get; set; } = ContentStatus.Visible;
    public int? ModeratedByAdminId { get; set; }
    public string? ModerationReason { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Technician Technician { get; set; } = null!;
    public ICollection<CommunityComment> Comments { get; set; } = new List<CommunityComment>();
}

public class CommunityComment : BaseEntity
{
    public int PostId { get; set; }
    public int TechnicianId { get; set; }
    public string Content { get; set; } = string.Empty;
    public ContentStatus Status { get; set; } = ContentStatus.Visible;
    public int? ModeratedByAdminId { get; set; }
    public string? ModerationReason { get; set; }
    public CommunityPost Post { get; set; } = null!;
    public Technician Technician { get; set; } = null!;
}
