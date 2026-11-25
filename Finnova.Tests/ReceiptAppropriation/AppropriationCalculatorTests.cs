using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Domain.Enums;
using Finnova.Service.ReceiptAppropriation.Ports;
using Finnova.Service.ReceiptAppropriation.Rules;
using Xunit;

namespace Finnova.Tests.ReceiptAppropriation;

public sealed class AppropriationCalculatorTests
{
    [Property(MaxTest = 100)]
    public Property AllocationsAreCappedAndReconciled(NonNegativeInt amount)
    {
        var receipt = Math.Max(1, amount.Get % 100000);
        var due = Due(CashFlowDueType.Installment, receipt / 2m, "ACC-1");
        var rule = Rule((CashFlowDueType.Installment, 100m));
        var result = AppropriationCalculator.Calculate(receipt, new[] { due }, rule);
        return (result.Lines.All(x => x.AllocatedAmount >= 0m && x.AllocatedAmount <= x.OutstandingAmount) && result.Reconciles).ToProperty();
    }

    // Feature: receipt-appropriation-engine, Property 2: Exact monetary reconciliation
    [Property(MaxTest = 100)]
    public Property CalculationsReconcileToTheReceipt(PositiveInt amount)
    {
        var receipt = amount.Get % 100000 + 1m;
        var result = AppropriationCalculator.Calculate(receipt,
            new[] { Due(CashFlowDueType.Installment, Math.Round(receipt / 3m, 2), "ACC-1") },
            Rule((CashFlowDueType.Installment, 100m)));
        return (result.Reconciles && result.DueTotal + result.Residual == receipt).ToProperty();
    }

    // Feature: receipt-appropriation-engine, Property 3: Stable deterministic ordering
    [Property(MaxTest = 100)]
    public Property OrderingIsStable(NonNegativeInt seed)
    {
        var first = Due(CashFlowDueType.Installment, 10m, "ACC-1");
        var second = Due(CashFlowDueType.ODI, 10m, "ACC-2");
        var ordered = AppropriationCalculator.Order(seed.Get % 2 == 0 ? new[] { second, first } : new[] { first, second });
        return (ordered[0].AccountNumber == "ACC-1" && ordered[1].AccountNumber == "ACC-2").ToProperty();
    }

    // Feature: receipt-appropriation-engine, Property 4: Direction and detail-order conformance
    [Property(MaxTest = 100)]
    public Property AppliedDetailOrdersAreConfigured(NonNegativeInt amount)
    {
        var receipt = amount.Get % 1000 + 1m;
        var result = AppropriationCalculator.Calculate(receipt,
            new[] { Due(CashFlowDueType.Installment, receipt, "ACC-1"), Due(CashFlowDueType.ODI, receipt, "ACC-2") },
            Rule((CashFlowDueType.Installment, 50m), (CashFlowDueType.ODI, 50m)));
        return result.Lines.Select(x => x.RuleOrder ?? 0).SequenceEqual(result.Lines.Select(x => x.RuleOrder ?? 0).Order()).ToProperty();
    }

    // Feature: receipt-appropriation-engine, Property 5: Suggest repeatability
    [Property(MaxTest = 100)]
    public Property CalculationIsRepeatable(PositiveInt amount)
    {
        var receipt = amount.Get % 100000 + 1m;
        var dues = new[] { Due(CashFlowDueType.Installment, receipt, "ACC-1") };
        var rule = Rule((CashFlowDueType.Installment, 75m));
        var first = AppropriationCalculator.Calculate(receipt, dues, rule);
        var second = AppropriationCalculator.Calculate(receipt, dues, rule);
        return (first.Lines.SequenceEqual(second.Lines) && first.DueTotal == second.DueTotal && first.Residual == second.Residual).ToProperty();
    }

    // Feature: receipt-appropriation-engine, Property 6: Percentage rounding remains bounded
    [Property(MaxTest = 100)]
    public Property RoundedAllocationsRemainBounded(PositiveInt amount)
    {
        var receipt = amount.Get % 100000 + 1m;
        var due = Due(CashFlowDueType.Installment, receipt, "ACC-1");
        var result = AppropriationCalculator.Calculate(receipt, new[] { due }, Rule((CashFlowDueType.Installment, 33.33m)));
        return (result.Lines.All(x => x.AllocatedAmount <= x.OutstandingAmount) && result.DueTotal <= receipt).ToProperty();
    }

    [Fact]
    public void OrdersByAccountTypeDateAndId()
    {
        var account = Guid.NewGuid();
        var first = Due(CashFlowDueType.ODI, 1m, "A", account);
        var second = Due(CashFlowDueType.Installment, 1m, "A", account);
        Assert.Equal(CashFlowDueType.Installment, AppropriationCalculator.Order(new[] { first, second })[0].DueType);
    }

    [Fact]
    public void UsesTheThirtyFiveThousandExample()
    {
        var customer = Guid.NewGuid();
        var dues = new[]
        {
            Due(CashFlowDueType.Installment, 30000m, "ACC-889021", customerId: customer),
            Due(CashFlowDueType.ODI, 15000m, "ACC-889021", customerId: customer)
        };
        var result = AppropriationCalculator.Calculate(35000m, dues, Rule(
            (CashFlowDueType.Installment, 80m),
            (CashFlowDueType.ODI, 20m)));
        Assert.Equal(28000m, result.Lines.Single(x => x.DueType == CashFlowDueType.Installment).AllocatedAmount);
        Assert.Equal(7000m, result.Lines.Single(x => x.DueType == CashFlowDueType.ODI).AllocatedAmount);
        Assert.Equal(0m, result.Residual);
    }

    [Fact]
    public void CarriesPercentageRoundingRemainderToTheFinalConfiguredDetail()
    {
        var dues = new[]
        {
            Due(CashFlowDueType.Installment, 1m, "ACC-1"),
            Due(CashFlowDueType.Principal, 1m, "ACC-1"),
            Due(CashFlowDueType.Interest, 1m, "ACC-1")
        };

        var result = AppropriationCalculator.Calculate(0.01m, dues, Rule(
            (CashFlowDueType.Installment, 33.33m),
            (CashFlowDueType.Principal, 33.33m),
            (CashFlowDueType.Interest, 33.34m)));

        Assert.Equal(0.01m, result.DueTotal);
        Assert.Equal(0m, result.Residual);
        Assert.Equal(CashFlowDueType.Interest, Assert.Single(result.Lines).DueType);
        Assert.Equal(0.01m, result.Lines[0].AllocatedAmount);
    }

    [Fact]
    public void EmptyDueCollectionLeavesTheFullReceiptAsResidual()
    {
        var result = AppropriationCalculator.Calculate(1000m, Array.Empty<PendingDueProjection>(), Rule((CashFlowDueType.Installment, 100m)));
        Assert.Empty(result.Lines);
        Assert.Equal(0m, result.DueTotal);
        Assert.Equal(1000m, result.Residual);
        Assert.True(result.Reconciles);
    }

    [Fact]
    public void RejectsUnsupportedDueTypeAndExtraPrecision()
    {
        var unsupported = Due((CashFlowDueType)99, 1m, "ACC-1");
        Assert.Throws<InvalidOperationException>(() => AppropriationCalculator.Order(new[] { unsupported }));
        Assert.Throws<ArgumentOutOfRangeException>(() => AppropriationCalculator.Calculate(100.001m, Array.Empty<PendingDueProjection>(), Rule((CashFlowDueType.Installment, 100m))));
        Assert.Throws<ArgumentOutOfRangeException>(() => AppropriationCalculator.Calculate(100m, new[] { Due(CashFlowDueType.Installment, 1.001m, "ACC-1") }, Rule((CashFlowDueType.Installment, 100m))));
    }

    [Fact]
    public void HorizontalProcessesEachConfiguredDueTypeAcrossAccounts()
    {
        var accountA = Guid.NewGuid();
        var accountB = Guid.NewGuid();
        var dues = new[]
        {
            Due(CashFlowDueType.ODI, 10m, "A", accountA),
            Due(CashFlowDueType.Installment, 10m, "B", accountB)
        };
        var result = AppropriationCalculator.Calculate(10m, dues, Rule(
            AppropriationDirection.Horizontal,
            (CashFlowDueType.Installment, 50m),
            (CashFlowDueType.ODI, 50m)));
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(1, result.Lines.Single(x => x.DueType == CashFlowDueType.Installment).RuleOrder);
        Assert.Equal(2, result.Lines.Single(x => x.DueType == CashFlowDueType.ODI).RuleOrder);
    }

    [Fact]
    public void VerticalProcessesTheCompleteConfiguredSequencePerAccount()
    {
        var accountA = Guid.NewGuid();
        var accountB = Guid.NewGuid();
        var dues = new[]
        {
            Due(CashFlowDueType.ODI, 10m, "A", accountA),
            Due(CashFlowDueType.Installment, 10m, "B", accountB)
        };
        var result = AppropriationCalculator.Calculate(10m, dues, Rule(
            AppropriationDirection.Vertical,
            (CashFlowDueType.Installment, 50m),
            (CashFlowDueType.ODI, 50m)));
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(1, result.Lines.Single(x => x.DueType == CashFlowDueType.Installment).RuleOrder);
        Assert.Equal(2, result.Lines.Single(x => x.DueType == CashFlowDueType.ODI).RuleOrder);
    }

    [Fact]
    public void DisabledFullDueUsesOldestDueAcrossContracts()
    {
        var dues = new[]
        {
            Due(CashFlowDueType.Installment, 100m, "Z", dueDate: new DateOnly(2026, 2, 1)),
            Due(CashFlowDueType.Installment, 100m, "A", dueDate: new DateOnly(2026, 1, 1))
        };
        var result = AppropriationCalculator.Calculate(100m, dues, Rule(
            AppropriationDirection.Vertical, false, (CashFlowDueType.Installment, 100m)));
        Assert.Single(result.Lines);
        Assert.Equal(new DateOnly(2026, 1, 1), result.Lines.Single().DueDate);
    }

    private static PendingDueProjection Due(
        CashFlowDueType type,
        decimal amount,
        string accountNumber,
        Guid? accountId = null,
        Guid? customerId = null,
        DateOnly? dueDate = null)
        => new(Guid.NewGuid(), accountId ?? Guid.NewGuid(), accountNumber, customerId ?? Guid.NewGuid(), type,
            dueDate ?? new DateOnly(2026, 1, 1), amount, "Collectible", "v1");

    private static AppropriationRuleProjection Rule(
        params (CashFlowDueType Type, decimal Percentage)[] details)
        => Rule(AppropriationDirection.Vertical, true, details);

    private static AppropriationRuleProjection Rule(
        AppropriationDirection direction,
        params (CashFlowDueType Type, decimal Percentage)[] details)
        => Rule(direction, true, details);

    private static AppropriationRuleProjection Rule(
        AppropriationDirection direction,
        bool fullDue,
        params (CashFlowDueType Type, decimal Percentage)[] details)
        => new(Guid.NewGuid(), "v1", Guid.NewGuid(), Guid.NewGuid(), direction, fullDue, true,
            details.Select((x, i) => new RuleDetailProjection(Guid.NewGuid(), x.Type, x.Percentage, i + 1)).ToArray());
}
