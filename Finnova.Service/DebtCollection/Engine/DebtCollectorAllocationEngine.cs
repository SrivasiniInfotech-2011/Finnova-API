using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Service.AgingBucket.Resolution;

namespace Finnova.Service.DebtCollection.Engine;

public sealed record AllocationRuleView(
    Guid Id, string Code, Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
    Guid? LineOfBusinessId, Guid? BranchId, int Priority, int? MaxActiveAccounts, Guid? RegionId = null);

public sealed record CurrentAssignmentView(
    Guid AssignmentId, Guid AccountId, Guid DebtCollectorId, AssignmentSource Source,
    string DaySlabCode, int PeriodIndex);

public sealed record AllocationDecision(
    OverdueAccount Account, AssignmentAction Action, Guid? DebtCollectorId, Guid? RuleId, string? RuleCode,
    string ReasonCode, string? DaySlabCode, ValueSeverity? Severity, int? ConfigVersion,
    Guid? PreviousAssignmentId, Guid? PreviousDebtCollectorId);

public sealed record ReleaseDecision(Guid AssignmentId, Guid AccountId, Guid DebtCollectorId);

/// <summary>
/// Pure allocation engine (requirements R2, R3, R4). No I/O. Deterministic: accounts are processed
/// in a total order and all ties break on ordinal keys.
/// </summary>
public sealed class DebtCollectorAllocationEngine
{
    /// <summary>Single company-level snapshot (tests and single-scope setups).</summary>
    public IReadOnlyList<AllocationDecision> Decide(
        IReadOnlyList<OverdueAccount> accounts,
        AgingBucketSnapshot snapshot,
        IReadOnlyList<AllocationRuleView> rules,
        IReadOnlyDictionary<Guid, CurrentAssignmentView> currentByAccount,
        IReadOnlySet<Guid> activeCollectorIds,
        IReadOnlyDictionary<Guid, int> startingLoad)
        => Decide(accounts, AgingBucketResolver.Single(snapshot), rules, currentByAccount, activeCollectorIds, startingLoad);

    public IReadOnlyList<AllocationDecision> Decide(
        IReadOnlyList<OverdueAccount> accounts,
        AgingBucketResolver buckets,
        IReadOnlyList<AllocationRuleView> rules,
        IReadOnlyDictionary<Guid, CurrentAssignmentView> currentByAccount,
        IReadOnlySet<Guid> activeCollectorIds,
        IReadOnlyDictionary<Guid, int> startingLoad)
    {
        var load = new Dictionary<Guid, int>(startingLoad);
        int LoadOf(Guid id) => load.GetValueOrDefault(id);
        var decisions = new List<AllocationDecision>(accounts.Count);

        foreach (var account in accounts.OrderByDescending(a => a.OverdueDays).ThenBy(a => a.AccountId))
        {
            currentByAccount.TryGetValue(account.AccountId, out var current);
            var cls = buckets.Classify(account.LineOfBusinessId, account.BranchId, account.OverdueDays, account.OverdueAmount);

            if (cls is null)
            {
                decisions.Add(Unassign(account, null, current, AssignmentReasonCodes.NotClassifiable, load));
                continue;
            }

            // Manual assignments are never changed while their collector is active (A9).
            if (current is { Source: AssignmentSource.Manual } && activeCollectorIds.Contains(current.DebtCollectorId))
            {
                decisions.Add(Make(account, AssignmentAction.Unchanged, current.DebtCollectorId, null,
                    AssignmentReasonCodes.ManualLock, cls, current));
                continue;
            }

            var pool = BuildPool(account, cls, rules, activeCollectorIds);
            if (pool.Count == 0)
            {
                decisions.Add(Unassign(account, cls, current, AssignmentReasonCodes.NoMatchingRule, load));
                continue;
            }

            // Sticky: same slab and the current collector is still in the winning pool (A7).
            if (current is not null && current.DaySlabCode == cls.DaySlabCode)
            {
                var keep = pool.FirstOrDefault(p => p.DebtCollectorId == current.DebtCollectorId);
                if (keep is not null)
                {
                    decisions.Add(Make(account, AssignmentAction.Unchanged, current.DebtCollectorId, keep,
                        AssignmentReasonCodes.Sticky, cls, current));
                    continue;
                }
            }

            var open = pool.Where(r => r.MaxActiveAccounts is null || LoadOf(r.DebtCollectorId) < r.MaxActiveAccounts).ToList();
            if (open.Count == 0)
            {
                decisions.Add(Unassign(account, cls, current, AssignmentReasonCodes.CapacityExhausted, load));
                continue;
            }

            var pick = open
                .OrderBy(r => LoadOf(r.DebtCollectorId))
                .ThenBy(r => r.Priority)
                .ThenBy(r => r.Code, StringComparer.Ordinal)
                .First();

            if (current is not null && current.DebtCollectorId == pick.DebtCollectorId)
            {
                decisions.Add(Make(account, AssignmentAction.Unchanged, pick.DebtCollectorId, pick,
                    AssignmentReasonCodes.SameCollector, cls, current));
                continue;
            }

            if (current is not null)
                load[current.DebtCollectorId] = Math.Max(0, LoadOf(current.DebtCollectorId) - 1);
            load[pick.DebtCollectorId] = LoadOf(pick.DebtCollectorId) + 1;

            if (current is null)
            {
                decisions.Add(Make(account, AssignmentAction.Assigned, pick.DebtCollectorId, pick,
                    AssignmentReasonCodes.RuleMatch, cls, null));
            }
            else
            {
                var reason = current.DaySlabCode != cls.DaySlabCode ? AssignmentReasonCodes.BucketChanged
                    : activeCollectorIds.Contains(current.DebtCollectorId) ? AssignmentReasonCodes.CollectorNotInPool
                    : AssignmentReasonCodes.CollectorInactive;
                decisions.Add(Make(account, AssignmentAction.Reassigned, pick.DebtCollectorId, pick, reason, cls, current));
            }
        }

        return decisions;
    }

    /// <summary>
    /// Assignments in scope whose account is no longer overdue (A10). Only for assignments from
    /// the run period or earlier.
    /// </summary>
    public IReadOnlyList<ReleaseDecision> DecideReleases(
        IEnumerable<CurrentAssignmentView> current, IReadOnlySet<Guid> overdueAccountIds, int runPeriodIndex) =>
        current.Where(c => !overdueAccountIds.Contains(c.AccountId) && c.PeriodIndex <= runPeriodIndex)
            .OrderBy(c => c.AccountId)
            .Select(c => new ReleaseDecision(c.AssignmentId, c.AccountId, c.DebtCollectorId))
            .ToList();

    public static int Specificity(AllocationRuleView r) =>
        (r.BranchId is null ? 0 : 8) + (r.RegionId is null ? 0 : 4)
        + (r.LineOfBusinessId is null ? 0 : 2) + (r.Severity is null ? 0 : 1);

    private static List<AllocationRuleView> BuildPool(
        OverdueAccount a, AgingClassification cls, IReadOnlyList<AllocationRuleView> rules, IReadOnlySet<Guid> activeCollectors)
    {
        var matching = rules.Where(r =>
                activeCollectors.Contains(r.DebtCollectorId)
                && r.DaySlabCode == cls.DaySlabCode
                && (r.Severity is null || r.Severity == cls.Severity)
                && (r.LineOfBusinessId is null || r.LineOfBusinessId == a.LineOfBusinessId)
                && (r.BranchId is null || r.BranchId == a.BranchId)
                && (r.RegionId is null || r.RegionId == a.RegionId))
            .ToList();
        if (matching.Count == 0) return matching;

        var top = matching.Max(Specificity);
        return matching.Where(r => Specificity(r) == top)
            .GroupBy(r => r.DebtCollectorId)
            .Select(g => g.OrderBy(r => r.Priority).ThenBy(r => r.Code, StringComparer.Ordinal).First())
            .ToList();
    }

    private static AllocationDecision Make(
        OverdueAccount a, AssignmentAction action, Guid? collectorId, AllocationRuleView? rule, string reason,
        AgingClassification? cls, CurrentAssignmentView? current) =>
        new(a, action, collectorId, rule?.Id, rule?.Code, reason, cls?.DaySlabCode, cls?.Severity,
            cls?.ConfigVersion, current?.AssignmentId, current?.DebtCollectorId);

    private static AllocationDecision Unassign(
        OverdueAccount a, AgingClassification? cls, CurrentAssignmentView? current, string reason,
        Dictionary<Guid, int> load)
    {
        if (current is not null)
            load[current.DebtCollectorId] = Math.Max(0, load.GetValueOrDefault(current.DebtCollectorId) - 1);
        return Make(a, AssignmentAction.Unassigned, null, null, reason, cls, current);
    }
}
