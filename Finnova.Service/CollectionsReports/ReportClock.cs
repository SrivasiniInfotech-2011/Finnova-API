using Finnova.Service.DemandProcessing.Ports;

namespace Finnova.Service.CollectionsReports;

/// <summary>The Asia/Kolkata business date. India has no daylight saving time.</summary>
public static class ReportClock
{
    private static readonly TimeZoneInfo Ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    public static DateTime LocalNow(IClock clock) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(clock.UtcNow, DateTimeKind.Utc), Ist);

    public static DateOnly Today(IClock clock) => DateOnly.FromDateTime(LocalNow(clock));
}
