using System.Text.Json;
using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Service.DebtCollection.Engine;

namespace Finnova.Service.Mappers;

public static class DebtCollectionMapper
{
    public static string? CodeOf(IReadOnlyDictionary<Guid, DebtCollectorMaster> map, Guid? id) =>
        id is { } g && map.TryGetValue(g, out var e) ? e.Code : null;

    private static string NameOf(IReadOnlyDictionary<Guid, DebtCollectorMaster> map, Guid id) =>
        map.TryGetValue(id, out var e) ? e.Name : string.Empty;

    public static AllocationRuleResponse ToResponse(
        this DebtCollectorAllocationRule r, IReadOnlyDictionary<Guid, DebtCollectorMaster> collectors) => new(
        r.Id, r.Code, r.DebtCollectorId, CodeOf(collectors, r.DebtCollectorId) ?? string.Empty,
        NameOf(collectors, r.DebtCollectorId), r.DaySlabCode, r.Severity, r.LineOfBusinessId, r.BranchId,
        r.Priority, r.MaxActiveAccounts, r.IsActive, r.CreatedAtUtc, r.UpdatedAtUtc, r.RegionId);

    public static AllocationRuleAuditResponse ToResponse(this DebtCollectorRuleAuditEntry e) => new(
        e.Id, e.RuleId, e.Action.ToString(), e.OldValues, e.NewValues, e.Summary, e.ChangedBy, e.ChangedAtUtc);

    public static AssignmentRunResponse ToResponse(this DebtCollectorAssignmentRun r, bool dryRun = false) => new(
        r.Id, r.IdempotencyKey, r.Trigger.ToString(), dryRun ? "DryRun" : r.Status.ToString(), dryRun,
        r.LineOfBusinessId, r.BranchId, r.PeriodYear, r.PeriodMonth, r.AsOfDate, r.DemandSourceKey, r.BucketConfigVersion,
        r.Evaluated, r.Assigned, r.Reassigned, r.Unchanged, r.Released, r.Unassigned,
        r.ActorId, r.CorrelationId, r.StartedAtUtc, r.CompletedAtUtc, r.FailureReason);

    public static AssignmentResponse ToResponse(
        this DebtCollectorAssignment a, IReadOnlyDictionary<Guid, DebtCollectorMaster> collectors) => new(
        a.Id, a.AccountId, a.CustomerId, a.BranchId, a.LineOfBusinessId, a.DebtCollectorId,
        CodeOf(collectors, a.DebtCollectorId) ?? string.Empty, NameOf(collectors, a.DebtCollectorId),
        a.DaySlabCode, a.Severity, a.OverdueDays, a.OverdueAmount, a.DemandPeriodYear, a.DemandPeriodMonth,
        a.Status.ToString(), a.Source.ToString(), a.AssignedAtUtc, a.ReleasedAtUtc, a.CategoryOverride);

    public static AssignmentHistoryResponse ToResponse(
        this DebtCollectorAssignmentHistory h, IReadOnlyDictionary<Guid, DebtCollectorMaster> collectors) => new(
        h.Id, h.AccountId, h.PreviousDebtCollectorId, CodeOf(collectors, h.PreviousDebtCollectorId),
        h.NewDebtCollectorId, CodeOf(collectors, h.NewDebtCollectorId), h.Action.ToString(), h.Source.ToString(),
        h.ReasonCode, h.Remarks, h.RunId, h.ActorId, h.OccurredAtUtc, h.DaySlabCode, h.OverdueDays, h.TransferId, h.OverdueAmount);

    public static AssignmentDecisionResponse ToResponse(
        this AllocationDecision d, IReadOnlyDictionary<Guid, DebtCollectorMaster> collectors) => new(
        d.Account.AccountId, d.Action.ToString(), d.DebtCollectorId, CodeOf(collectors, d.DebtCollectorId),
        d.RuleCode, d.DaySlabCode, d.Severity, d.ReasonCode, d.Account.OverdueDays, d.Account.OverdueAmount);

    /// <summary>Compact JSON of the editable rule fields for the audit trail.</summary>
    public static string AuditSnapshot(DebtCollectorAllocationRule r) => JsonSerializer.Serialize(new
    {
        r.Code, r.DebtCollectorId, r.DaySlabCode, Severity = r.Severity?.ToString(),
        r.LineOfBusinessId, r.BranchId, r.RegionId, r.Priority, r.MaxActiveAccounts, r.IsActive,
    });
}
