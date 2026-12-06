using Finnova.Models.Contracts.CollectionsReports;

namespace Finnova.Service.CollectionsReports.Reports;

public interface IReportDefinition
{
    string Key { get; }
    string Name { get; }
    string Description { get; }
    /// <summary>The filters the UI shows: asOn, from, to, lineOfBusinessId, branchId, debtCollectorId, groupBy.</summary>
    IReadOnlyList<string> Parameters { get; }
    /// <summary>True when the report reads the Overdue Snapshot (the scheduler waits for it).</summary>
    bool UsesSnapshots { get; }
    Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct);
}
