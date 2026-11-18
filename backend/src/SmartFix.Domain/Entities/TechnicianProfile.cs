using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

public class TechnicianVerificationDoc : BaseEntity, IStoredFile
{
    public int TechnicianId { get; set; }
    public VerificationDocType DocType { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string? OriginalFileName { get; set; }
    public Technician Technician { get; set; } = null!;
}

public class TechnicianArea : BaseEntity
{
    public int TechnicianId { get; set; }
    public int AreaId { get; set; }
    public Technician Technician { get; set; } = null!;
    public Area Area { get; set; } = null!;
}

public class TechnicianSkill : BaseEntity
{
    public int TechnicianId { get; set; }
    public int ServiceCategoryId { get; set; }
    public Technician Technician { get; set; } = null!;
    public ServiceCategory ServiceCategory { get; set; } = null!;
}

public class AvailabilitySlot : BaseEntity
{
    public int TechnicianId { get; set; }
    /// <summary>0 = Sunday ... 6 = Saturday (System.DayOfWeek numbering).</summary>
    public int DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public Technician Technician { get; set; } = null!;
}
