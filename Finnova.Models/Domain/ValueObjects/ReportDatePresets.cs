using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.ValueObjects;

public static class ReportDatePresets
{
    /// <summary>From and To for a preset, given today's Asia/Kolkata date. The financial year starts on 1 April.</summary>
    public static (DateOnly From, DateOnly To) Resolve(ReportDatePreset preset, DateOnly today)
    {
        switch (preset)
        {
            case ReportDatePreset.Today:
                return (today, today);
            case ReportDatePreset.Yesterday:
                return (today.AddDays(-1), today.AddDays(-1));
            case ReportDatePreset.MonthToDate:
                return (new DateOnly(today.Year, today.Month, 1), today);
            case ReportDatePreset.PreviousMonth:
                var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
                return (first, first.AddMonths(1).AddDays(-1));
            case ReportDatePreset.FinancialYearToDate:
                return (new DateOnly(today.Month >= 4 ? today.Year : today.Year - 1, 4, 1), today);
            default:
                throw new ArgumentOutOfRangeException(nameof(preset));
        }
    }
}
