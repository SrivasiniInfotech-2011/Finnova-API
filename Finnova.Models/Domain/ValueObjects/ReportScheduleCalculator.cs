using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.ValueObjects;

/// <summary>
/// Pure schedule arithmetic (Assumption A21). Occurrence k is StartDate + k x step, always counted from
/// the original start date so month-end clamping never drifts. Times are Asia/Kolkata wall-clock times.
/// </summary>
public static class ReportScheduleCalculator
{
    private const int MaxIterations = 1000;
    private static readonly TimeZoneInfo Ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    public static DateOnly Occurrence(ReportFrequency frequency, DateOnly start, int k) => frequency switch
    {
        ReportFrequency.Daily => start.AddDays(k),
        ReportFrequency.Weekly => start.AddDays(7 * k),
        ReportFrequency.Fortnightly => start.AddDays(14 * k),
        ReportFrequency.Monthly => start.AddMonths(k),
        ReportFrequency.Quarterly => start.AddMonths(3 * k),
        ReportFrequency.Annually => start.AddYears(k),
        _ => throw new ArgumentOutOfRangeException(nameof(frequency))
    };

    public static DateTime ToUtc(DateOnly date, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), Ist);

    /// <summary>The first occurrence strictly after <paramref name="afterUtc"/>.</summary>
    public static DateTime NextRunUtc(ReportFrequency frequency, DateOnly start, TimeOnly time, DateTime afterUtc)
    {
        var k = EstimateIndex(frequency, start, afterUtc);
        for (var i = 0; i < MaxIterations; i++, k++)
        {
            var candidate = ToUtc(Occurrence(frequency, start, k), time);
            if (candidate > afterUtc) return candidate;
        }
        throw new InvalidOperationException("No next run time was found.");
    }

    // A lower bound of the answer index; the loop above walks forward from it.
    private static int EstimateIndex(ReportFrequency frequency, DateOnly start, DateTime afterUtc)
    {
        var local = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(afterUtc, Ist));
        var days = local.DayNumber - start.DayNumber;
        var months = (local.Year - start.Year) * 12 + local.Month - start.Month;
        var estimate = frequency switch
        {
            ReportFrequency.Daily => days,
            ReportFrequency.Weekly => days / 7,
            ReportFrequency.Fortnightly => days / 14,
            ReportFrequency.Monthly => months,
            ReportFrequency.Quarterly => months / 3,
            ReportFrequency.Annually => months / 12,
            _ => 0
        };
        return Math.Max(0, estimate - 1);
    }
}
