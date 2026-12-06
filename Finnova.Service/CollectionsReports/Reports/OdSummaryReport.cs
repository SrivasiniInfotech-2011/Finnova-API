using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;

namespace Finnova.Service.CollectionsReports.Reports;

/// <summary>R4: overdue balances per Line of Business across the ageing slabs, one block per Demand period in the range.</summary>
public sealed class OdSummaryReport(OdReportData data, ICollectionsReportRepository repository) : IReportDefinition
{
    public string Key => ReportKeys.OdSummary;
    public string Name => "Consolidated OD Summary";
    public string Description => "Overdue accounts and balances per Line of Business across the ageing slabs, for each Demand period in a date range.";
    public IReadOnlyList<string> Parameters => new[] { "from", "to", "lineOfBusinessId", "branchId" };
    public bool UsesSnapshots => true;

    public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
    {
        var (from, to) = ReportRules.Range(filters, today, required: true);
        var aging = await data.LoadAgingAsync(ct);
        var snapshots = await repository.GetSnapshotsByRunDateAsync(from, to, filters.LineOfBusinessId, ct);
        var rows = await repository.ReadRowsAsync(snapshots.Select(s => s.Id).ToList(), filters.BranchId, ct);
        var names = await repository.GetNamesAsync(ct);
        var classified = data.Classify(rows, r => r.SnapshotAsOf, aging, new Dictionary<Guid, Guid>(), null);

        var codes = OdMatrix.Codes(aging, classified);
        var columns = new List<ReportColumn>
        {
            new("period", "Demand Period", "text"),
            new("lob", "Line of Business", "text"),
        };
        columns.AddRange(OdMatrix.Columns(aging, codes));

        var tableRows = new List<object?[]>();
        foreach (var s in snapshots.OrderBy(x => x.PeriodYear).ThenBy(x => x.PeriodMonth)
                     .ThenBy(x => ReportRules.Lob(names, x.LineOfBusinessId), StringComparer.Ordinal))
        {
            var group = classified.Where(x => x.Row.LineOfBusinessId == s.LineOfBusinessId
                                              && x.Row.PeriodYear == s.PeriodYear && x.Row.PeriodMonth == s.PeriodMonth).ToList();
            var row = new List<object?> { $"{s.PeriodYear}-{s.PeriodMonth:D2}", ReportRules.Lob(names, s.LineOfBusinessId) };
            row.AddRange(OdMatrix.Values(group, codes));
            tableRows.Add(row.ToArray());
        }

        var periods = snapshots.Select(s => (s.PeriodYear, s.PeriodMonth)).Distinct().Count();
        var parameters = new List<string> { $"From: {from:yyyy-MM-dd}", $"To: {to:yyyy-MM-dd}" };
        parameters.AddRange(ReportRules.FilterLines(filters, names));

        var notes = new List<string>
        {
            "One block per monthly Demand period whose Demand Run Date is in the range. Each period is aged as of its snapshot date (Demand Run Date + 1 day).",
            "Slabs are the Current Aging Bucket Master. Amounts are overdue Arrears in INR.",
        };
        notes.AddRange(snapshots.Where(s => !s.IsComplete).Select(s =>
            $"Warning: the Demand run of {ReportRules.Lob(names, s.LineOfBusinessId)} {s.PeriodYear}-{s.PeriodMonth:D2} was only partly completed; figures can be incomplete."));
        if (snapshots.Count == 0) notes.Add("No overdue snapshot exists for a Demand Run Date in this range.");

        return ReportRules.Make(Key, Name, parameters, columns, tableRows,
            periods == 1 ? ReportRules.Totals(columns, tableRows, "Total") : null, notes);
    }
}
