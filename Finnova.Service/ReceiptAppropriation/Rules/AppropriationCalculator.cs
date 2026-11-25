using Finnova.Models.Domain.Enums;
using Finnova.Service.ReceiptAppropriation.Ports;

namespace Finnova.Service.ReceiptAppropriation.Rules;

public sealed record AllocationLine(Guid DueId, Guid AccountId, string AccountNumber, CashFlowDueType DueType, DateOnly DueDate, decimal OutstandingAmount, decimal AllocatedAmount, Guid? RuleDetailId, int? RuleOrder, decimal? TargetAmount, string DueVersion);
public sealed record CalculationResult(IReadOnlyList<AllocationLine> Lines, decimal DueTotal, decimal Residual, bool Reconciles);

public static class AppropriationCalculator
{
    private static readonly IReadOnlyDictionary<CashFlowDueType, int> Ranks = new Dictionary<CashFlowDueType, int>
    {
        [CashFlowDueType.Installment] = 0,
        [CashFlowDueType.Principal] = 1,
        [CashFlowDueType.Interest] = 2,
        [CashFlowDueType.Insurance] = 3,
        [CashFlowDueType.ODI] = 4,
        [CashFlowDueType.OtherCharges] = 5
    };

    public static decimal Money(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static IReadOnlyList<PendingDueProjection> Order(IEnumerable<PendingDueProjection> dues)
    {
        ArgumentNullException.ThrowIfNull(dues);

        var source = dues.ToArray();
        ValidateDueTypes(source);
        return source
            .Where(x => x.OutstandingAmount > 0m)
            .OrderBy(x => x.AccountNumber, StringComparer.Ordinal)
            .ThenBy(x => Ranks[x.DueType])
            .ThenBy(x => x.DueDate)
            .ThenBy(x => x.Id)
            .ToArray();
    }

    public static CalculationResult Calculate(decimal receiptAmount, IReadOnlyList<PendingDueProjection> source, AppropriationRuleProjection rule)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rule);

        ValidateMoney(receiptAmount, nameof(receiptAmount));
        if (receiptAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(receiptAmount), "Receipt Document Amount must be positive.");

        ValidateRule(rule);
        var ordered = Order(source);
        var lines = ordered.ToDictionary(
            x => x.Id,
            x => new AllocationLine(x.Id, x.AccountId, x.AccountNumber, x.DueType, x.DueDate,
                ValidateMoney(x.OutstandingAmount, nameof(source)), 0m, null, null, null, x.Version));
        var details = rule.Details.OrderBy(x => x.Order).ToArray();
        var remainingReceipt = Money(receiptAmount);
        var detailTargets = new Dictionary<Guid, decimal>(details.Length);
        var roundedTargetTotal = 0m;
        var percentagesTotal = details.Sum(x => x.Percentage);
        for (var index = 0; index < details.Length; index++)
        {
            var detail = details[index];
            var target = index == details.Length - 1 && percentagesTotal == 100m
                ? Math.Max(0m, Money(receiptAmount - roundedTargetTotal))
                : Money(receiptAmount * detail.Percentage / 100m);
            detailTargets[detail.Id] = target;
            roundedTargetTotal = Money(roundedTargetTotal + target);
        }
        var remainingTargets = detailTargets.ToDictionary(x => x.Key, x => x.Value);

        if (!rule.FullDue)
        {
            // Disabled Full Due is a due-date-first pass across all eligible contracts.
            // The rule detail still selects the due type, but Contract is not an outer group.
            foreach (var detail in details)
            {
                AllocateDetail(detail, ordered, lines, detailTargets, remainingTargets, ref remainingReceipt, fullDue: false);
                if (remainingReceipt == 0m)
                    break;
            }
        }
        else if (rule.Direction == AppropriationDirection.Horizontal)
        {
            foreach (var detail in details)
            {
                AllocateDetail(detail, ordered.Where(x => x.DueType == detail.DueType), lines, detailTargets, remainingTargets, ref remainingReceipt, fullDue: true);
                if (remainingReceipt == 0m)
                    break;
            }
        }
        else
        {
            // Full Due Vertical traversal is Contract-first. Each contract receives
            // the complete configured detail sequence before the next contract.
            foreach (var accountGroup in ordered.GroupBy(x => x.AccountNumber, StringComparer.Ordinal))
            {
                foreach (var detail in details)
                {
                    AllocateDetail(detail, accountGroup, lines, detailTargets, remainingTargets, ref remainingReceipt, fullDue: true);
                    if (remainingReceipt == 0m)
                        break;
                }

                if (remainingReceipt == 0m)
                    break;
            }
        }

        var result = lines.Values
            .Where(x => x.AllocatedAmount > 0m)
            .OrderBy(x => x.AccountNumber, StringComparer.Ordinal)
            .ThenBy(x => Ranks[x.DueType])
            .ThenBy(x => x.DueDate)
            .ThenBy(x => x.DueId)
            .ToArray();
        var dueTotal = Money(result.Sum(x => x.AllocatedAmount));
        var residual = Money(receiptAmount - dueTotal);
        return new(result, dueTotal, residual, Money(dueTotal + residual) == Money(receiptAmount));
    }

    private static void AllocateDetail(
        RuleDetailProjection detail,
        IEnumerable<PendingDueProjection> candidates,
        IDictionary<Guid, AllocationLine> lines,
        IReadOnlyDictionary<Guid, decimal> detailTargets,
        IDictionary<Guid, decimal> remainingTargets,
        ref decimal remainingReceipt,
        bool fullDue)
    {
        var target = Math.Min(remainingTargets[detail.Id], remainingReceipt);
        if (target <= 0m)
            return;

        // Full Due fills each matching due in the configured traversal order. When
        // disabled, date is the primary key across contracts as required by the rule.
        var dueOrder = fullDue
            ? candidates.Where(x => x.DueType == detail.DueType)
                .OrderBy(x => x.AccountNumber, StringComparer.Ordinal)
                .ThenBy(x => x.DueDate)
                .ThenBy(x => x.Id)
            : candidates.Where(x => x.DueType == detail.DueType)
                .OrderBy(x => x.DueDate)
                .ThenBy(x => x.AccountNumber, StringComparer.Ordinal)
                .ThenBy(x => x.Id);

        foreach (var due in dueOrder)
        {
            if (target == 0m || remainingReceipt == 0m)
                break;

            var line = lines[due.Id];
            var available = Money(line.OutstandingAmount - line.AllocatedAmount);
            var take = Money(Math.Min(target, Math.Min(remainingReceipt, available)));
            if (take <= 0m)
                continue;

            lines[due.Id] = line with
            {
                AllocatedAmount = Money(line.AllocatedAmount + take),
                RuleDetailId = detail.Id,
                RuleOrder = detail.Order,
                TargetAmount = detailTargets[detail.Id]
            };
            target = Money(target - take);
            remainingTargets[detail.Id] = target;
            remainingReceipt = Money(remainingReceipt - take);
        }
    }

    private static void ValidateRule(AppropriationRuleProjection rule)
    {
        if (!rule.IsActive || rule.Details.Count == 0)
            throw new InvalidOperationException("The active FINNOVA-67 appropriation rule is invalid.");
        if (!Enum.IsDefined(rule.Direction))
            throw new InvalidOperationException("The active FINNOVA-67 appropriation rule has an unsupported direction.");
        if (rule.Details.Any(x => x.Percentage < 0m || x.Percentage > 100m || Money(x.Percentage) != x.Percentage))
            throw new InvalidOperationException("The active FINNOVA-67 appropriation rule contains an invalid percentage.");
        if (rule.Details.Sum(x => x.Percentage) > 100m)
            throw new InvalidOperationException("The active FINNOVA-67 appropriation rule exceeds 100 percent.");
        if (rule.Details.Select(x => x.DueType).Distinct().Count() != rule.Details.Count)
            throw new InvalidOperationException("The active FINNOVA-67 appropriation rule contains duplicate due types.");
        if (rule.Details.Select(x => x.Order).Distinct().Count() != rule.Details.Count)
            throw new InvalidOperationException("The active FINNOVA-67 appropriation rule contains duplicate detail orders.");
        ValidateDueTypes(rule.Details.Select(x => new PendingDueProjection(Guid.Empty, Guid.Empty, string.Empty, Guid.Empty, x.DueType, default, 0m, string.Empty, string.Empty)));
    }

    private static void ValidateDueTypes(IEnumerable<PendingDueProjection> dues)
    {
        foreach (var due in dues)
        {
            if (!Ranks.ContainsKey(due.DueType))
                throw new InvalidOperationException($"Cash Flow Due Type '{(int)due.DueType}' is not supported.");
        }
    }

    private static decimal ValidateMoney(decimal value, string parameterName)
    {
        if (Money(value) != value)
            throw new ArgumentOutOfRangeException(parameterName, "Monetary values must have no more than two fractional digits.");
        return value;
    }
}
