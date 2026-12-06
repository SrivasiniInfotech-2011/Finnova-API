using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

/// <summary>Maps criteria (day slab, optional severity, LOB, branch) to one Debt Collector.</summary>
public class DebtCollectorAllocationRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;              // max 30, unique, trimmed
    public Guid DebtCollectorId { get; set; }                     // EntityMaster.Id (type DebtCollector)
    public string DaySlabCode { get; set; } = string.Empty;       // max 20, from the Aging Bucket configuration
    public ValueSeverity? Severity { get; set; }
    public Guid? LineOfBusinessId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? RegionId { get; set; }                           // Location Master node at RegionLevel
    public int Priority { get; set; } = 100;                      // lower wins ties
    public int? MaxActiveAccounts { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = string.Empty;
    public string UpdatedBy { get; set; } = string.Empty;
}

public class DebtCollectorRuleAuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RuleId { get; set; }
    public AllocationRuleAuditAction Action { get; set; }
    public string? OldValues { get; set; }                        // JSON, max 2000
    public string? NewValues { get; set; }                        // JSON, max 2000
    public string Summary { get; set; } = string.Empty;           // max 300
    public string ChangedBy { get; set; } = string.Empty;         // max 100
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Account to Debt Collector link. At most one Active row per account.</summary>
public class DebtCollectorAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccountId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid BranchId { get; set; }
    public Guid LineOfBusinessId { get; set; }
    public Guid DebtCollectorId { get; set; }
    public string DaySlabCode { get; set; } = string.Empty;
    public ValueSeverity Severity { get; set; }
    public int OverdueDays { get; set; }
    public decimal OverdueAmount { get; set; }
    public int DemandPeriodYear { get; set; }
    public int DemandPeriodMonth { get; set; }
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Active;
    public AssignmentSource Source { get; set; } = AssignmentSource.Auto;
    public Guid? RuleId { get; set; }
    public Guid? AssignmentRunId { get; set; }
    public int BucketConfigVersion { get; set; }
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReleasedAtUtc { get; set; }
    public string AssignedBy { get; set; } = string.Empty;
    public BucketCategory? CategoryOverride { get; set; }         // set by a manual Category move (FINNOVA-69)
}

/// <summary>Append-only log of every assignment change (shared with FINNOVA-69).</summary>
public class DebtCollectorAssignmentHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? AssignmentId { get; set; }
    public Guid AccountId { get; set; }
    public Guid? PreviousDebtCollectorId { get; set; }
    public Guid? NewDebtCollectorId { get; set; }
    public AssignmentAction Action { get; set; }
    public AssignmentSource Source { get; set; } = AssignmentSource.Auto;
    public string ReasonCode { get; set; } = string.Empty;       // max 40
    public string? Remarks { get; set; }                          // max 500
    public Guid? RunId { get; set; }
    public string ActorId { get; set; } = string.Empty;           // max 100
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public string? DaySlabCode { get; set; }
    public int? OverdueDays { get; set; }
    public Guid? TransferId { get; set; }                         // manual transfer header (FINNOVA-69)
    public DateOnly? EffectiveDate { get; set; }
    public decimal? OverdueAmount { get; set; }
}

public class DebtCollectorAssignmentRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string IdempotencyKey { get; set; } = string.Empty;    // max 200, unique
    public AssignmentRunTrigger Trigger { get; set; }
    public AssignmentRunStatus Status { get; set; } = AssignmentRunStatus.Running;
    public Guid LineOfBusinessId { get; set; }
    public Guid? BranchId { get; set; }
    public int PeriodYear { get; set; }
    public int PeriodMonth { get; set; }
    public DateOnly AsOfDate { get; set; }                        // business date overdue days were counted to
    public string DemandSourceKey { get; set; } = string.Empty;   // max 64
    public int BucketConfigVersion { get; set; }
    public int Evaluated { get; set; }
    public int Assigned { get; set; }
    public int Reassigned { get; set; }
    public int Unchanged { get; set; }
    public int Released { get; set; }
    public int Unassigned { get; set; }
    public string ActorId { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public string? FailureReason { get; set; }                    // max 300
}

/// <summary>One saved manual dues move (append only). Table "debt_collector_due_transfers".</summary>
public class DebtCollectorDueTransfer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string IdempotencyKey { get; set; } = string.Empty;    // max 200, unique
    public Guid LineOfBusinessId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid FromDebtCollectorId { get; set; }
    public Guid? ToDebtCollectorId { get; set; }                  // exactly one of ToDebtCollectorId / ToCategory
    public BucketCategory? ToCategory { get; set; }
    public int DemandPeriodYear { get; set; }
    public int DemandPeriodMonth { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string Remarks { get; set; } = string.Empty;           // max 500
    public int AccountCount { get; set; }
    public decimal TotalAmount { get; set; }
    public string ActorId { get; set; } = string.Empty;           // max 100
    public string CorrelationId { get; set; } = string.Empty;     // max 100
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
