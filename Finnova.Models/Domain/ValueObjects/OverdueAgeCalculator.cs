namespace Finnova.Models.Domain.ValueObjects;

/// <summary>
/// Pure overdue-days rule (Assumption A2): days from the Demand Run Date of the oldest period in the
/// account's unbroken chain of monthly periods with arrears, up to the as-of date. The Days Past Due
/// report must call this same function so both always agree.
/// </summary>
public static class OverdueAgeCalculator
{
    public const int LookBackPeriods = 36;

    public static int PeriodIndex(int year, int month) => year * 12 + (month - 1);

    /// <param name="currentPeriodIndex">Index of the period being assigned (the account has arrears in it).</param>
    /// <param name="currentRunDate">Demand Run Date (business date) of the current period.</param>
    /// <param name="earlierArrearsRunDates">Earlier periods with arrears: period index to Demand Run Date.</param>
    /// <param name="asOf">Business date the days are counted to.</param>
    public static int ComputeDays(
        int currentPeriodIndex, DateOnly currentRunDate,
        IReadOnlyDictionary<int, DateOnly> earlierArrearsRunDates, DateOnly asOf)
    {
        var start = currentPeriodIndex;
        var startDate = currentRunDate;
        while (currentPeriodIndex - (start - 1) <= LookBackPeriods
               && earlierArrearsRunDates.TryGetValue(start - 1, out var earlier))
        {
            start--;
            startDate = earlier;
        }
        return Math.Max(0, asOf.DayNumber - startDate.DayNumber);
    }
}
