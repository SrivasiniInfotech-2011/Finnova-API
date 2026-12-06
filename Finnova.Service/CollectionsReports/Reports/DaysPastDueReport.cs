using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;

namespace Finnova.Service.CollectionsReports.Reports;

/// <summary>R5: the bucket matrix by the preset days of the Aging Bucket Master, as on a date.</summary>
public sealed class DaysPastDueReport(OdReportData data, ICollectionsReportRepository repository) : IReportDefinition
{
    public string Key => ReportKeys.DaysPastDue;
    public string Name => "Days Past Due";
    public string Description => "Accounts and overdue amounts per ageing slab of the Aging Bucket Master, grouped by Line of Business, Branch or Debt Collector.";
    public IReadOnlyList<string> Parameters => new[] { "asOn", "groupBy", "lineOfBusinessId", "branchId", "debtCollectorId" };
    public bool UsesSnapshots => true;

    public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
    {
        var asOn = ReportRules.AsOn(filters, today);
        var groupBy = ReportRules.GroupBy(filters.GroupBy);
        var aging = await data.LoadAgingAsync(ct);
        var load = await data.LoadAsync(asOn, filters, aging, ct);
        var names = await repository.GetNamesAsync(ct);

        Func<ClassifiedOd, string> label = groupBy switch
        {
            "Branch" => x => ReportRules.Branch(names, x.Row.BranchId),
            "DebtCollector" => x => ReportRules.Collector(names, x.CollectorId),
            _ => x => ReportRules.Lob(names, x.Row.LineOfBusinessId)
        };

        var codes = OdMatrix.Codes(aging, load.Rows);
        var groupHeader = groupBy switch { "Branch" => "Branch", "DebtCollector" => "Debt Collector", _ => "Line of Business" };
        var columns = new List<ReportColumn> { new("group", groupHeader, "text") };
        columns.AddRange(OdMatrix.Columns(aging, codes));
        columns.Add(new ReportColumn("avg_dpd", "Average DPD", "integer"));

        var tableRows = new List<object?[]>();
        foreach (var g in load.Rows.GroupBy(label).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var list = g.ToList();
            var row = new List<object?> { g.Key };
            row.AddRange(OdMatrix.Values(list, codes));
            row.Add((int)Math.Round(list.Average(x => (double)x.Days)));
            tableRows.Add(row.ToArray());
        }

        var totals = ReportRules.Totals(columns, tableRows, "Total");
        totals[^1] = load.Rows.Count == 0 ? 0 : (int)Math.Round(load.Rows.Average(x => (double)x.Days));

        var parameters = new List<string> { $"As on: {asOn:yyyy-MM-dd}", $"Group by: {groupHeader}" };
        parameters.AddRange(ReportRules.FilterLines(filters, names));

        var notes = ReportRules.SnapshotNotes(load.Snapshots, names, filters.LineOfBusinessId).ToList();
        notes.Add("Days Past Due = as-on date minus the Demand Run Date of the oldest period in the account's unbroken chain of monthly arrears (the rule debt collector assignment uses).");
        return ReportRules.Make(Key, Name, parameters, columns, tableRows, totals, notes);
    }
}
