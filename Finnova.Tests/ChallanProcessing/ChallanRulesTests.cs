using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Contracts.ChallanProcessing;
using Finnova.Service.ChallanProcessing.Domain;
using Finnova.Service.ChallanProcessing.Ports;
using Xunit;

namespace Finnova.Tests.ChallanProcessing;

public sealed class ChallanRulesTests
{
    [Property(MaxTest = 100)]
    public Property TotalUsesSelectedServerAmounts(NonNegativeInt first, NonNegativeInt second)
    {
        var context = new ChallanListingRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2025, 6, 15), Guid.NewGuid(), "All", "All", false, 1, 10);
        var rows = new[]
        {
            Receipt(first.Get, Guid.NewGuid(), context.ChallanDate),
            Receipt(second.Get, Guid.NewGuid(), context.ChallanDate)
        };
        var expected = decimal.Round(rows.Sum(x => x.AmountInr), 2, MidpointRounding.ToEven);
        return (ChallanRules.CalculateTotal(rows) == expected).ToProperty();
    }

    [Property(MaxTest = 100)]
    public Property FingerprintIsOrderIndependent(NonEmptyArray<Guid> ids)
    {
        var context = new GenerateChallanRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2025, 6, 15), Guid.NewGuid(), "All", "All", false, ids.Get, "key");
        var reverse = context with { ReceiptIds = context.ReceiptIds.Reverse().ToArray() };
        return (ChallanRules.Fingerprint(context) == ChallanRules.Fingerprint(reverse)).ToProperty();
    }

    [Fact]
    public void PastReceiptsUseStrictlyBeforeDate()
    {
        var request = new ChallanListingRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2025, 6, 15), Guid.NewGuid(), "All", "All", true, 1, 10);
        Assert.False(ChallanRules.IsEligible(Receipt(100, Guid.NewGuid(), request.ChallanDate), request));
    }

    [Fact]
    public void ApprovedCannotReturnToDraft()
    {
        Assert.Throws<InvalidOperationException>(() => ChallanRules.EnsureTransition(Finnova.Models.Domain.Enums.ChallanStatus.Approved, Finnova.Models.Domain.Enums.ChallanStatus.Draft));
    }

    private static ReceiptForChallan Receipt(int amount, Guid id, DateOnly date)
        => new(id, date, date, $"RCP-{id:N}", "CUST-1001", "Asha Finance", "HDFC", "Mumbai", amount, "Cheque", "Local", true, false, false, false);
}