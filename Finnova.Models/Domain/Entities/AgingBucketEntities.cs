using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

/// <summary>
/// One immutable, numbered version of the aging bucket parameters for one scope
/// (LOB and Branch; blank = all). Exactly one version per scope is Current.
/// </summary>
public class AgingBucketConfig
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LineOfBusinessId { get; set; }                // null = all LOBs
    public Guid? BranchId { get; set; }                        // null = all branches
    public int VersionNumber { get; set; }                     // 1, 2, 3 ... per scope
    public bool IsCurrent { get; set; }
    public string? Remarks { get; set; }                       // max 500
    public string CreatedBy { get; set; } = string.Empty;      // max 100
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public List<AgingDaySlab> DaySlabs { get; set; } = new();
    public List<AgingValueSlab> ValueSlabs { get; set; } = new();
}

public class AgingDaySlab
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConfigId { get; set; }
    public string Code { get; set; } = string.Empty;           // max 20, unique per config
    public string Description { get; set; } = string.Empty;    // max 50, English display text (FRS 5.5 item 5)
    public int FromDay { get; set; }
    public int ToDay { get; set; }
    public BucketCategory Category { get; set; }
    public int SortOrder { get; set; }
}

public class AgingValueSlab
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConfigId { get; set; }
    public ValueSeverity Severity { get; set; }
    public long FromValue { get; set; }
    public long? ToValue { get; set; }                         // null only for VeryHigh
    public int SortOrder { get; set; }
}
