using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Repository.Interfaces;

public sealed record AllocationRuleFilter(
    Guid? DebtCollectorId, string? DaySlabCode, Guid? BranchId, Guid? LineOfBusinessId, bool? IsActive, Guid? RegionId = null);

public sealed record AssignmentFilter(
    Guid? DebtCollectorId, Guid? BranchId, Guid? LineOfBusinessId, string? DaySlabCode,
    AssignmentStatus Status, AssignmentSource? Source, Guid? AccountId);

public interface IDebtCollectionTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
}

/// <summary>Reads overdue accounts of completed Demand runs (read only).</summary>
public interface IOverdueAccountSource
{
    Task<DemandPeriodRef?> GetLatestCompletedAsync(Guid lineOfBusinessId, CancellationToken ct);
    Task<DemandPeriodRef?> FindCompletedAsync(Guid lineOfBusinessId, int year, int month, CancellationToken ct);
    /// <summary>The latest completed period of every LOB that has one.</summary>
    Task<IReadOnlyList<DemandPeriodRef>> ListLatestCompletedPerLobAsync(CancellationToken ct);
    Task<IReadOnlyList<OverdueAccount>> ReadAsync(DemandPeriodRef period, Guid? branchId, DateOnly asOf, CancellationToken ct);
}

public interface IDebtCollectionRepository
{
    // collectors (Debt Collector Master; the collector's Entity Master party must also be active)
    Task<DebtCollectorMaster?> GetCollectorAsync(Guid id, CancellationToken ct);
    Task<List<DebtCollectorMaster>> GetActiveCollectorsAsync(CancellationToken ct);
    Task<Dictionary<Guid, DebtCollectorMaster>> GetCollectorsByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct);

    // rules
    Task<DebtCollectorAllocationRule?> GetRuleAsync(Guid id, CancellationToken ct);   // tracked
    Task<bool> RuleCodeExistsAsync(string code, Guid? excludeId, CancellationToken ct);
    Task<bool> RuleCriteriaExistsAsync(Guid collectorId, string daySlabCode, ValueSeverity? severity,
        Guid? lineOfBusinessId, Guid? branchId, Guid? regionId, Guid? excludeId, CancellationToken ct);
    Task AddRuleAsync(DebtCollectorAllocationRule rule, CancellationToken ct);
    Task AddRuleAuditAsync(DebtCollectorRuleAuditEntry entry, CancellationToken ct);
    Task<(List<DebtCollectorAllocationRule> Items, int Total)> SearchRulesAsync(
        AllocationRuleFilter filter, int page, int pageSize, CancellationToken ct);
    Task<List<DebtCollectorAllocationRule>> GetActiveRulesAsync(CancellationToken ct);
    Task<List<DebtCollectorRuleAuditEntry>> GetRuleAuditAsync(Guid ruleId, CancellationToken ct);

    // assignments
    Task<List<DebtCollectorAssignment>> GetActiveAssignmentsAsync(Guid lineOfBusinessId, Guid? branchId, CancellationToken ct); // tracked
    Task<Dictionary<Guid, int>> GetActiveLoadByCollectorAsync(CancellationToken ct);
    Task<(List<DebtCollectorAssignment> Items, int Total)> SearchAssignmentsAsync(
        AssignmentFilter filter, int page, int pageSize, CancellationToken ct);
    Task<List<DebtCollectorAssignmentHistory>> GetHistoryAsync(Guid accountId, CancellationToken ct);
    Task<List<DebtCollectorAssignmentHistory>> GetRunExceptionsAsync(Guid runId, CancellationToken ct);
    void AddAssignment(DebtCollectorAssignment assignment);
    void AddHistory(DebtCollectorAssignmentHistory history);

    // runs
    Task<DebtCollectorAssignmentRun?> GetRunByKeyAsync(string idempotencyKey, CancellationToken ct);   // tracked
    Task<DebtCollectorAssignmentRun?> GetRunAsync(Guid id, CancellationToken ct);
    Task<(List<DebtCollectorAssignmentRun> Items, int Total)> SearchRunsAsync(
        Guid? lineOfBusinessId, int page, int pageSize, CancellationToken ct);
    /// <summary>Inserts the run and saves. Returns false when the idempotency key already exists.</summary>
    Task<bool> TryAddRunAsync(DebtCollectorAssignmentRun run, CancellationToken ct);
    Task MarkRunFailedAsync(Guid runId, string reason, CancellationToken ct);

    Task SaveChangesAsync(CancellationToken ct);
    Task<IDebtCollectionTransaction> BeginTransactionAsync(CancellationToken ct);
}
