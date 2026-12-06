using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

/// <summary>One collector (a person) tied to an Entity Master Debt Collector. Table "debt_collector_masters".</summary>
public class DebtCollectorMaster
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;            // max 10, upper case, unique
    public Guid EntityId { get; set; }                          // EntityMaster.Id, type DebtCollector
    public DebtCollectorType CollectorType { get; set; }
    public Guid? UserAccountId { get; set; }                    // set for Employee; unique when set
    public string Name { get; set; } = string.Empty;            // max 100
    public string? Address { get; set; }                        // max 200 (required for ThirdParty)
    public Guid? LineOfBusinessId { get; set; }                 // null = all
    public Guid? BranchId { get; set; }                         // null = all
    public Guid? NextLevelUserId { get; set; }                  // UserAccount, escalation
    public Guid? SuperLevelUserId { get; set; }                 // UserAccount, escalation
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = string.Empty;
    public string UpdatedBy { get; set; } = string.Empty;
    public List<DebtCollectorTarget> Targets { get; set; } = new();
}

public class DebtCollectorTarget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CollectorId { get; set; }
    public int Period { get; set; }                             // YYYYMM
    public Guid? LineOfBusinessId { get; set; }
    public decimal TargetAmount { get; set; }                   // decimal(19,2)
    public decimal CommissionPercent { get; set; }              // decimal(5,2)
    public decimal? SpecialCommissionPercent { get; set; }      // decimal(5,2)
}

public class DebtCollectorAuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CollectorId { get; set; }
    public DebtCollectorAuditAction Action { get; set; }
    public string? OldValues { get; set; }                      // max 2000
    public string? NewValues { get; set; }                      // max 2000
    public string Summary { get; set; } = string.Empty;         // max 300
    public string ChangedBy { get; set; } = string.Empty;       // max 100
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}
