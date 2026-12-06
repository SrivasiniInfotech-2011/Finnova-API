using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Service.CollectionsReports;
using Xunit;

namespace Finnova.Tests.Unit;

public class CollectionsReportsPureTests
{
    private static readonly TimeOnly Eight = new(8, 0);
    private static DateTime Utc(int y, int m, int d, int h, int min) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

    // ---- schedule calculator (08:00 India time is 02:30 UTC) ----
    [Fact]
    public void Daily_NextRun_IsTodayWhenBeforeTime_AndTomorrowWhenAfter()
    {
        var start = new DateOnly(2026, 1, 1);
        Assert.Equal(Utc(2026, 12, 7, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Daily, start, Eight, Utc(2026, 12, 6, 20, 0)));
        Assert.Equal(Utc(2026, 12, 8, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Daily, start, Eight, Utc(2026, 12, 7, 2, 30)));
    }

    [Fact]
    public void Weekly_And_Fortnightly_StepFromTheStartDate()
    {
        var start = new DateOnly(2026, 12, 7);   // a Monday
        Assert.Equal(Utc(2026, 12, 14, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Weekly, start, Eight, Utc(2026, 12, 7, 2, 30)));
        Assert.Equal(Utc(2026, 12, 21, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Fortnightly, start, Eight, Utc(2026, 12, 7, 2, 30)));
    }

    [Fact]
    public void Monthly_StartOnThe31st_ClampsToMonthEnd_WithoutDrift()
    {
        var start = new DateOnly(2026, 1, 31);
        Assert.Equal(new DateOnly(2026, 2, 28), ReportScheduleCalculator.Occurrence(ReportFrequency.Monthly, start, 1));
        Assert.Equal(new DateOnly(2026, 3, 31), ReportScheduleCalculator.Occurrence(ReportFrequency.Monthly, start, 2));
        Assert.Equal(Utc(2026, 2, 28, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Monthly, start, Eight, Utc(2026, 1, 31, 3, 0)));
    }

    [Fact]
    public void Quarterly_And_Annually_Step()
    {
        Assert.Equal(new DateOnly(2026, 10, 15), ReportScheduleCalculator.Occurrence(ReportFrequency.Quarterly, new DateOnly(2026, 1, 15), 3));
        Assert.Equal(new DateOnly(2025, 2, 28), ReportScheduleCalculator.Occurrence(ReportFrequency.Annually, new DateOnly(2024, 2, 29), 1));
    }

    [Fact]
    public void StartInTheFuture_FirstRunIsTheStartDate()
    {
        Assert.Equal(Utc(2027, 1, 1, 2, 30),
            ReportScheduleCalculator.NextRunUtc(ReportFrequency.Daily, new DateOnly(2027, 1, 1), Eight, Utc(2026, 12, 6, 0, 0)));
    }

    [Property(MaxTest = 200)]
    public bool NextRun_IsAfterAndIsTheFirstOccurrenceAfter(byte freq, NonNegativeInt startOffset, NonNegativeInt afterOffset, byte hour)
    {
        var frequency = (ReportFrequency)(freq % 6);
        var start = new DateOnly(2024, 1, 31).AddDays(startOffset.Get % 800);
        var time = new TimeOnly(hour % 24, 0);
        var after = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(afterOffset.Get % 20000);
        var next = ReportScheduleCalculator.NextRunUtc(frequency, start, time, after);
        if (next <= after) return false;
        for (var k = 0; k < 400; k++)
        {
            var c = ReportScheduleCalculator.ToUtc(ReportScheduleCalculator.Occurrence(frequency, start, k), time);
            if (c > after) return c == next;   // the first occurrence after "after" is the answer
        }
        return true;
    }

    // ---- date presets ----
    [Theory]
    [InlineData(ReportDatePreset.Today, "2026-12-06", "2026-12-06")]
    [InlineData(ReportDatePreset.Yesterday, "2026-12-05", "2026-12-05")]
    [InlineData(ReportDatePreset.MonthToDate, "2026-12-01", "2026-12-06")]
    [InlineData(ReportDatePreset.PreviousMonth, "2026-11-01", "2026-11-30")]
    [InlineData(ReportDatePreset.FinancialYearToDate, "2026-04-01", "2026-12-06")]
    public void Presets_Resolve(ReportDatePreset preset, string from, string to)
    {
        var (f, t) = ReportDatePresets.Resolve(preset, new DateOnly(2026, 12, 6));
        Assert.Equal(DateOnly.Parse(from), f);
        Assert.Equal(DateOnly.Parse(to), t);
    }

    [Fact]
    public void FinancialYear_InFebruary_StartsLastApril()
    {
        Assert.Equal(new DateOnly(2025, 4, 1), ReportDatePresets.Resolve(ReportDatePreset.FinancialYearToDate, new DateOnly(2026, 2, 10)).From);
    }

    // ---- NPA movement ----
    private static Guid Acc(int i) => new(i, 0, 0, new byte[8]);
    private static readonly Guid Lob = Guid.NewGuid();

    [Fact]
    public void Movement_Example()
    {
        var opening = new[] { new NpaPosition(Acc(1), Lob, 100m), new NpaPosition(Acc(2), Lob, 50m), new NpaPosition(Acc(3), Lob, 30m) };
        var closing = new[] { new NpaPosition(Acc(1), Lob, 120m), new NpaPosition(Acc(2), Lob, 20m), new NpaPosition(Acc(4), Lob, 70m) };
        var m = Assert.Single(NpaMovementCalculator.Compute(opening, closing));
        Assert.Equal(180m, m.Opening);
        Assert.Equal(70m, m.Additions);    // account 4
        Assert.Equal(20m, m.Increase);     // account 1
        Assert.Equal(30m, m.Recoveries);   // account 2
        Assert.Equal(30m, m.Exits);        // account 3
        Assert.Equal(210m, m.Closing);
        Assert.Equal(0m, m.Difference);
    }

    [Fact]
    public void Movement_IgnoresZeroAmounts_AndHandlesEmpty()
    {
        Assert.Empty(NpaMovementCalculator.Compute(Array.Empty<NpaPosition>(), new[] { new NpaPosition(Acc(1), Lob, 0m) }));
    }

    [Property(MaxTest = 200)]
    public bool Movement_IdentityHolds(NonNegativeInt[] open, NonNegativeInt[] close)
    {
        var o = open.Select((x, i) => new NpaPosition(Acc(i), Lob, x.Get % 1000)).ToList();
        var c = close.Select((x, i) => new NpaPosition(Acc(i), Lob, x.Get % 1000)).ToList();
        var lines = NpaMovementCalculator.Compute(o, c);
        return lines.All(l => l.Difference == 0m)
               && lines.Sum(l => l.Opening) == o.Sum(p => p.Amount)
               && lines.Sum(l => l.Closing) == c.Sum(p => p.Amount);
    }

    // ---- export text guard ----
    [Theory]
    [InlineData("=SUM(A1)", "'=SUM(A1)")]
    [InlineData("+1", "'+1")]
    [InlineData("-1", "'-1")]
    [InlineData("@x", "'@x")]
    [InlineData("Safe", "Safe")]
    public void Safe_NeutralizesFormulas(string input, string expected) => Assert.Equal(expected, ReportText.Safe(input));
}
