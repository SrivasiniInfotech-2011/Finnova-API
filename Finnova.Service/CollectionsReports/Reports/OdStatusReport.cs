using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;

namespace Finnova.Service.CollectionsReports.Reports;

/// <summary>R3: contract-level overdue register.</summary>
public sealed class OdStatusReport(
    OdReportData data, ICollectionsReportRepository repository) : IReportDefinition
{
    public string Key => ReportKeys.OdStatus;
    public string Name => "OD Status Report";
    public string Description => "Contract-level overdue register with ageing bucket, ODI, charges and Debt Collector.";
    public IReadOnlyList<string> Parameters => new[] { "asOn", "lineOfBusinessId", "branchId", "debtCollectorId" };
    public bool UsesSnapshots => true;

    private static readonly IReadOnlyList<ReportColumn> Columns = new[]
    {
        new ReportColumn("account", "Account No", "text"),
        new ReportColumn("customer", "Customer", "text"),
        new ReportColumn("lob", "Line of Business", "text"),
        new ReportColumn("branch", "Branch", "text"),
        new ReportColumn("collector", "Debt Collector", "text"),
        new ReportColumn("since", "Overdue Since", "date"),
        new ReportColumn("dpd", "Days Past Due", "integer"),
        new ReportColumn("bucket", "Ageing Bucket", "text"),
        new ReportColumn("category", "Category", "text"),
        new ReportColumn("severity", "Severity", "text"),
        new ReportColumn("currentDue", "Current Due (INR)", "amount"),
        new ReportColumn("overdue", "Overdue - Arrears (INR)", "amount"),
        new ReportColumn("odi", "ODI (INR)", "amount"),
        new ReportColumn("other", "Other Charges (INR)", "amount"),
        new ReportColumn("total", "Total Overdue (INR)", "amount"),
    };

    public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
    {
        var asOn = ReportRules.AsOn(filters, today);
        var aging = await data.LoadAgingAsync(ct);
        var load = await data.LoadAsync(asOn, filters, aging, ct);
        var names = await repository.GetNamesAsync(ct);

        var rows = load.Rows
            .OrderByDescending(x => x.Days).ThenBy(x => x.Row.AccountNumber, StringComparer.Ordinal)
            .Select(x =>
                new object?[]
                {
                    x.Row.AccountNumber, x.Row.CustomerName,
                    ReportRules.Lob(names, x.Row.LineOfBusinessId), ReportRules.Branch(names, x.Row.BranchId),
                    ReportRules.Collector(names, x.CollectorId),
                    x.Row.OverdueSince, x.Days, x.SlabCode, x.Category?.ToString(), x.Severity?.ToString(),
                    x.Row.CurrentDue, x.Row.OverdueAmount, x.Row.Odi, x.Row.OtherCharges,
                    x.Row.OverdueAmount + x.Row.Odi + x.Row.OtherCharges
                })
            .ToList();

        var parameters = new List<string> { $"As on: {asOn:yyyy-MM-dd}" };
        parameters.AddRange(ReportRules.FilterLines(filters, names));

        var notes = ReportRules.SnapshotNotes(load.Snapshots, names, filters.LineOfBusinessId).ToList();

        return ReportRules.Make(Key, Name, parameters, Columns, rows,
            ReportRules.Totals(Columns, rows, $"Total ({rows.Count:N0} accounts)"), notes);
    }
}
