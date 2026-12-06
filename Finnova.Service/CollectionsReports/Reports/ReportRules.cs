using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Exceptions;

namespace Finnova.Service.CollectionsReports.Reports;

/// <summary>Date rules, names, notes, and table helpers shared by the report definitions.</summary>
public static class ReportRules
{
    public const int MaxRangeDays = 400;
    public static readonly string[] GroupByOptions = { "LineOfBusiness", "Branch", "DebtCollector" };

    public static DateOnly AsOn(ReportFilters f, DateOnly today)
    {
        var d = f.AsOn ?? f.To ?? today;
        if (d > today) throw new CollectionsReportValidationException("The 'as on' date cannot be in the future.");
        return d;
    }

    /// <summary>From and To of a range report. Missing dates default to today unless <paramref name="required"/>.</summary>
    public static (DateOnly From, DateOnly To) Range(ReportFilters f, DateOnly today, bool required, bool clampToToday = false)
    {
        if (required && (f.From is null || f.To is null))
            throw new CollectionsReportValidationException("From and To dates are required.");
        var from = f.From ?? today;
        var to = f.To ?? today;
        if (from > to) throw new CollectionsReportValidationException("From date must not be after To date.");
        if (clampToToday && to > today) to = today;
        if (to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
            throw new CollectionsReportValidationException($"The date range must not exceed {MaxRangeDays} days.");
        return (from, to);
    }

    public static string GroupBy(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return GroupByOptions[0];
        var match = GroupByOptions.FirstOrDefault(x => string.Equals(x, value.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? throw new CollectionsReportValidationException("Group by must be LineOfBusiness, Branch, or DebtCollector.");
    }

    // ---- names ----
    public static string Lob(ReportNames n, Guid id) => n.LinesOfBusiness.TryGetValue(id, out var v) ? v : id.ToString("N");
    public static string Branch(ReportNames n, Guid id) => n.Branches.TryGetValue(id, out var v) ? v : id.ToString("N");
    public static string Collector(ReportNames n, Guid? id) =>
        id is { } g ? (n.Collectors.TryGetValue(g, out var v) ? v : g.ToString("N")) : "Unassigned";

    public static List<string> FilterLines(ReportFilters f, ReportNames n)
    {
        var lines = new List<string>();
        if (f.LineOfBusinessId is { } lob) lines.Add("Line of Business: " + Lob(n, lob));
        if (f.BranchId is { } b) lines.Add("Branch: " + Branch(n, b));
        if (f.DebtCollectorId is { } dc) lines.Add("Debt Collector: " + Collector(n, dc));
        return lines;
    }

    public static IEnumerable<string> SnapshotNotes(IReadOnlyList<OdSnapshot> snapshots, ReportNames names, Guid? lineOfBusinessId)
    {
        foreach (var s in snapshots.OrderBy(x => Lob(names, x.LineOfBusinessId), StringComparer.Ordinal))
        {
            var lob = Lob(names, s.LineOfBusinessId);
            yield return $"{lob}: Demand period {s.PeriodYear}-{s.PeriodMonth:D2}, Demand Run Date {s.RunDate:yyyy-MM-dd}, snapshot valid from {s.AsOfDate:yyyy-MM-dd}.";
            if (!s.IsComplete)
                yield return $"Warning: the Demand run of {lob} {s.PeriodYear}-{s.PeriodMonth:D2} was only partly completed; figures can be incomplete.";
        }
        if (snapshots.Count == 0)
            yield return "No overdue snapshot exists on or before this date" + (lineOfBusinessId is null ? "." : " for the selected Line of Business.");
    }

    // ---- table helpers ----
    public static object?[] Totals(IReadOnlyList<ReportColumn> columns, IReadOnlyCollection<object?[]> rows, string label)
    {
        var totals = new object?[columns.Count];
        totals[0] = label;
        for (var i = 1; i < columns.Count; i++)
        {
            if (columns[i].Type == "amount") totals[i] = rows.Sum(r => r[i] is decimal d ? d : 0m);
            else if (columns[i].Type == "count") totals[i] = rows.Sum(r => r[i] is int n ? n : 0);
        }
        return totals;
    }

    public static ReportTable Make(
        string key, string title, IReadOnlyList<string> parameters, IReadOnlyList<ReportColumn> columns,
        IReadOnlyList<object?[]> rows, object?[]? totals, IReadOnlyList<string> notes) =>
        new(key, title, parameters, columns, rows, totals, notes, rows.Count, false);
}
