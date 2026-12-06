using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Service.CollectorMaster.Rules;

namespace Finnova.Service.DueTransfer;

public sealed record TransferAccount(
    Guid AssignmentId, Guid AccountId, Guid LobId, Guid BranchId, Guid? RegionId, Guid FromCollectorId,
    string DaySlabCode, decimal Amount);

public sealed record TransferCollector(Guid Id, Guid? LobId, Guid? BranchId);

public sealed record TransferRule(
    Guid Id, string Code, Guid CollectorId, string DaySlabCode, Guid? LobId, Guid? BranchId, Guid? RegionId, int Priority);

public sealed record TransferMove(TransferAccount Account, Guid ToCollectorId, Guid? RuleId, string ReasonCode);

public sealed record TransferPlan(IReadOnlyList<TransferMove> Moves, IReadOnlyList<string> Errors, bool CategoryNotPossible)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>Pure planner for manual dues moves (requirements R2, R3). No I/O.</summary>
public static class ManualTransferPlanner
{
    public const string CategoryNotPossibleMessage =
        "Category-wise transfer is not possible for this Line of Business and Branch.";

    public static TransferPlan PlanToCollector(
        IReadOnlyList<TransferAccount> accounts, Guid targetId, IReadOnlyDictionary<Guid, TransferCollector> activeCollectors)
    {
        var errors = new List<string>();
        if (!activeCollectors.TryGetValue(targetId, out var target))
            return new TransferPlan(Array.Empty<TransferMove>(), new[] { "Target Debt Collector was not found or is inactive." }, false);

        if (accounts.Any(a => a.FromCollectorId == targetId))
            errors.Add("The target Debt Collector must differ from the source Debt Collector.");

        var uncovered = accounts
            .Where(a => !DebtCollectorScope.Covers(target.LobId, target.BranchId, a.LobId, a.BranchId))
            .OrderBy(a => a.AccountId).Take(10).ToList();
        if (uncovered.Count > 0)
            errors.Add("The target Debt Collector does not cover the Line of Business and Branch of these accounts: "
                       + string.Join(", ", uncovered.Select(a => a.AccountId)));

        if (errors.Count > 0) return new TransferPlan(Array.Empty<TransferMove>(), errors, false);

        var moves = accounts.OrderBy(a => a.AccountId)
            .Select(a => new TransferMove(a, targetId, null, AssignmentReasonCodes.ManualTransfer)).ToList();
        return new TransferPlan(moves, Array.Empty<string>(), false);
    }

    public static TransferPlan PlanToCategory(
        IReadOnlyList<TransferAccount> accounts, BucketCategory category,
        IReadOnlyList<TransferRule> rules, IReadOnlyDictionary<string, BucketCategory> slabCategory,
        IReadOnlyDictionary<Guid, TransferCollector> activeCollectors, IReadOnlyDictionary<Guid, int> startingLoad)
    {
        var load = new Dictionary<Guid, int>(startingLoad);
        var moves = new List<TransferMove>(accounts.Count);

        foreach (var a in accounts.OrderBy(x => x.AccountId))
        {
            var best = rules
                .Where(r => slabCategory.TryGetValue(r.DaySlabCode, out var c) && c == category
                            && r.CollectorId != a.FromCollectorId
                            && activeCollectors.TryGetValue(r.CollectorId, out var col)
                            && DebtCollectorScope.Covers(col.LobId, col.BranchId, a.LobId, a.BranchId)
                            && (r.LobId is null || r.LobId == a.LobId)
                            && (r.BranchId is null || r.BranchId == a.BranchId)
                            && (r.RegionId is null || r.RegionId == a.RegionId))
                .OrderBy(r => load.GetValueOrDefault(r.CollectorId))
                .ThenBy(r => r.Priority)
                .ThenBy(r => r.Code, StringComparer.Ordinal)
                .FirstOrDefault();

            if (best is null)
                return new TransferPlan(Array.Empty<TransferMove>(), new[] { CategoryNotPossibleMessage }, true);

            load[best.CollectorId] = load.GetValueOrDefault(best.CollectorId) + 1;
            load[a.FromCollectorId] = Math.Max(0, load.GetValueOrDefault(a.FromCollectorId) - 1);
            moves.Add(new TransferMove(a, best.CollectorId, best.Id, AssignmentReasonCodes.ManualCategory));
        }

        return new TransferPlan(moves, Array.Empty<string>(), false);
    }
}
