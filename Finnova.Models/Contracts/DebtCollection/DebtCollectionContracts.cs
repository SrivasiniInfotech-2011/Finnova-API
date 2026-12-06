using System.Security.Cryptography;
using System.Text;
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.DebtCollection;

// ---- Source records (shared by the repository and the engine) ----

/// <summary>The completed Demand run revisions of one LOB and period.</summary>
public sealed record DemandPeriodRef(
    Guid LineOfBusinessId, int Year, int Month, bool IsFullyCompleted, IReadOnlyList<Guid> RevisionIds,
    DateOnly RunDate)   // Demand Run Date: business date (Asia/Kolkata) the monthly Demand run was requested
{
    public string SourceKey => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        string.Join("|", RevisionIds.OrderBy(x => x)))))[..16];

    /// <summary>One assignment run per LOB, period, and set of Demand revisions.</summary>
    public string IdempotencyKey => $"demand:{LineOfBusinessId:N}:{Year:D4}{Month:D2}:{SourceKey}";
}

public sealed record OverdueAccount(
    Guid AccountId, Guid CustomerId, Guid BranchId, Guid LineOfBusinessId,
    int OverdueDays, decimal OverdueAmount, int PeriodYear, int PeriodMonth, Guid? RegionId = null);

// ---- Rules ----

public sealed record CreateAllocationRuleRequest(
    string Code, Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
    Guid? LineOfBusinessId, Guid? BranchId, int? Priority, int? MaxActiveAccounts, bool? IsActive, Guid? RegionId = null);

public sealed record UpdateAllocationRuleRequest(
    Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
    Guid? LineOfBusinessId, Guid? BranchId, int Priority, int? MaxActiveAccounts, bool IsActive, Guid? RegionId = null);

public sealed record AllocationRuleResponse(
    Guid Id, string Code, Guid DebtCollectorId, string DebtCollectorCode, string DebtCollectorName,
    string DaySlabCode, ValueSeverity? Severity, Guid? LineOfBusinessId, Guid? BranchId,
    int Priority, int? MaxActiveAccounts, bool IsActive, DateTime CreatedAtUtc, DateTime UpdatedAtUtc, Guid? RegionId);

public sealed record AllocationRuleAuditResponse(
    Guid Id, Guid RuleId, string Action, string? OldValues, string? NewValues,
    string Summary, string ChangedBy, DateTime ChangedAtUtc);

// ---- Runs ----

public sealed record StartAssignmentRunRequest(
    Guid LineOfBusinessId, int? PeriodYear, int? PeriodMonth, Guid? BranchId, bool DryRun);

public sealed record AssignmentRunResponse(
    Guid Id, string IdempotencyKey, string Trigger, string Status, bool IsDryRun,
    Guid LineOfBusinessId, Guid? BranchId, int PeriodYear, int PeriodMonth, DateOnly AsOfDate, string DemandSourceKey,
    int BucketConfigVersion, int Evaluated, int Assigned, int Reassigned, int Unchanged,
    int Released, int Unassigned, string ActorId, string CorrelationId,
    DateTime StartedAtUtc, DateTime? CompletedAtUtc, string? FailureReason);

public sealed record AssignmentDecisionResponse(
    Guid AccountId, string Action, Guid? DebtCollectorId, string? DebtCollectorCode, string? RuleCode,
    string? DaySlabCode, ValueSeverity? Severity, string ReasonCode, int OverdueDays, decimal OverdueAmount);

public sealed record AssignmentRunResultResponse(AssignmentRunResponse Run, List<AssignmentDecisionResponse> Decisions);

public sealed record AssignmentRunDetailResponse(AssignmentRunResponse Run, List<AssignmentHistoryResponse> Exceptions);

// ---- Assignments ----

public sealed record AssignmentResponse(
    Guid Id, Guid AccountId, Guid CustomerId, Guid BranchId, Guid LineOfBusinessId,
    Guid DebtCollectorId, string DebtCollectorCode, string DebtCollectorName,
    string DaySlabCode, ValueSeverity Severity, int OverdueDays, decimal OverdueAmount,
    int DemandPeriodYear, int DemandPeriodMonth, string Status, string Source,
    DateTime AssignedAtUtc, DateTime? ReleasedAtUtc, BucketCategory? CategoryOverride = null);

public sealed record AssignmentHistoryResponse(
    Guid Id, Guid AccountId, Guid? PreviousDebtCollectorId, string? PreviousDebtCollectorCode,
    Guid? NewDebtCollectorId, string? NewDebtCollectorCode, string Action, string Source,
    string ReasonCode, string? Remarks, Guid? RunId, string ActorId, DateTime OccurredAtUtc,
    string? DaySlabCode, int? OverdueDays, Guid? TransferId = null, decimal? OverdueAmount = null);

// ---- References for the UI ----

public sealed record CollectorOption(Guid Id, string Code, string Name);
public sealed record ReferenceOption(Guid Id, string Code, string Label);
public sealed record DebtCollectionReferencesResponse(
    List<CollectorOption> Collectors, List<string> DaySlabCodes,
    List<ReferenceOption> LinesOfBusiness, List<ReferenceOption> Branches, List<string> Severities, List<ReferenceOption> Regions);
