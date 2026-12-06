using Finnova.Models.Domain.ValueObjects;
using Xunit;

namespace Finnova.Tests.Unit;

public class OverdueAgeCalculatorTests
{
    private static readonly DateOnly AsOf = new(2026, 12, 2);        // the day after the Demand Run Date
    private static readonly DateOnly CurrentRun = new(2026, 12, 1);
    private static readonly int Idx = OverdueAgeCalculator.PeriodIndex(2026, 12);

    [Fact]
    public void NoEarlierArrears_CountsFromCurrentDemandRunDate()
        => Assert.Equal(1, OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, new Dictionary<int, DateOnly>(), AsOf));

    [Fact]
    public void UnbrokenChain_CountsFromOldestDemandRunDate()
    {
        var earlier = new Dictionary<int, DateOnly> { [Idx - 1] = new(2026, 11, 1), [Idx - 2] = new(2026, 10, 1) };
        Assert.Equal(AsOf.DayNumber - new DateOnly(2026, 10, 1).DayNumber,
            OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, earlier, AsOf));
    }

    [Fact]
    public void BrokenChain_StopsAtTheGap()
    {
        var earlier = new Dictionary<int, DateOnly> { [Idx - 1] = new(2026, 11, 1), [Idx - 3] = new(2026, 9, 1) };
        Assert.Equal(AsOf.DayNumber - new DateOnly(2026, 11, 1).DayNumber,
            OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, earlier, AsOf));
    }

    [Fact]
    public void LookBackIsLimited()
    {
        var earlier = Enumerable.Range(1, 100).ToDictionary(i => Idx - i, i => new DateOnly(2026, 12, 1).AddMonths(-i));
        var expected = AsOf.DayNumber - new DateOnly(2026, 12, 1).AddMonths(-OverdueAgeCalculator.LookBackPeriods).DayNumber;
        Assert.Equal(expected, OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, earlier, AsOf));
    }

    [Fact]
    public void AsOfBeforeRunDate_IsZero()
        => Assert.Equal(0, OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, new Dictionary<int, DateOnly>(), new DateOnly(2026, 11, 30)));
}
