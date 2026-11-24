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

    private static PendingDueProjection Due(
        CashFlowDueType type,
        decimal amount,
        string accountNumber,
        Guid? accountId = null,
        Guid? customerId = null)
        => new(Guid.NewGuid(), accountId ?? Guid.NewGuid(), accountNumber, customerId ?? Guid.NewGuid(), type,
            new DateOnly(2026, 1, 1), amount, "Collectible", "v1");

    private static AppropriationRuleProjection Rule(
        params (CashFlowDueType Type, decimal Percentage)[] details)
        => Rule(AppropriationDirection.Vertical, details);

    private static AppropriationRuleProjection Rule(
        AppropriationDirection direction,
        params (CashFlowDueType Type, decimal Percentage)[] details)
        => new(Guid.NewGuid(), "v1", Guid.NewGuid(), Guid.NewGuid(), direction, true, true,
            details.Select((x, i) => new RuleDetailProjection(Guid.NewGuid(), x.Type, x.Percentage, i + 1)).ToArray());
}
