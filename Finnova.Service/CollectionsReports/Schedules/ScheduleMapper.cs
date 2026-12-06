using System.Text.Json;
using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.CollectionsReports.Schedules;

public static class ScheduleMapper
{
    public const string TimeFormat = "HH:mm";

    public static string WriteFilters(ReportFilters f) =>
        JsonSerializer.Serialize(new ReportFilters(null, null, null, f.LineOfBusinessId, f.BranchId, f.DebtCollectorId, f.GroupBy));

    public static ReportFilters ReadFilters(string json) =>
        string.IsNullOrWhiteSpace(json) ? new ReportFilters() : JsonSerializer.Deserialize<ReportFilters>(json) ?? new ReportFilters();

    public static ReportFormats ParseFormats(IEnumerable<string> names) =>
        names.Aggregate(ReportFormats.None, (acc, n) => acc | Enum.Parse<ReportFormats>(n.Trim(), true));

    public static List<string> FormatNames(ReportFormats formats) =>
        new[] { ReportFormats.Excel, ReportFormats.Pdf, ReportFormats.Csv }
            .Where(f => formats.HasFlag(f)).Select(f => f.ToString()).ToList();

    public static ReportScheduleResponse ToResponse(ReportSchedule s) => new(
        s.Id, s.Name, s.ReportKey, ReadFilters(s.FiltersJson), s.DatePreset, s.Frequency, s.StartDate,
        s.TimeOfDay.ToString(TimeFormat), FormatNames(s.Formats), s.IsActive,
        s.NextRunUtc, s.LastRunUtc, s.LastStatus?.ToString(), s.CreatedAtUtc, s.UpdatedAtUtc);

    public static ReportScheduleRunResponse ToResponse(ReportScheduleRun r, IReadOnlyList<ReportRunFileInfo>? files = null) => new(
        r.Id, r.ScheduleId, r.ScheduledForUtc, r.Trigger.ToString(), r.Status.ToString(), r.StartedAtUtc,
        r.CompletedAtUtc, r.RowCount, r.Formats, r.FailureReason, r.Actor, files ?? Array.Empty<ReportRunFileInfo>());
}
