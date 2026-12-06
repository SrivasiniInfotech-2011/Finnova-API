using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.DemandProcessing.Ports;

namespace Finnova.Service.CollectionsReports.Reports;

public interface IReportGenerator
{
    IReadOnlyList<ReportCatalogItem> Catalog();
    bool UsesSnapshots(string reportKey);
    Task<ReportTable> BuildAsync(string reportKey, ReportFilters filters, CancellationToken ct);
    /// <summary>True when every completed monthly Demand period older than today has its snapshot.</summary>
    Task<bool> IsSnapshotReadyAsync(CancellationToken ct);
}

public sealed class ReportGenerator(
    IEnumerable<IReportDefinition> definitions, IClock clock, IOverdueAccountSource source,
    ICollectionsReportRepository repository) : IReportGenerator
{
    private readonly Dictionary<string, IReportDefinition> _byKey = definitions.ToDictionary(d => d.Key, StringComparer.Ordinal);

    public IReadOnlyList<ReportCatalogItem> Catalog() =>
        _byKey.Values.OrderBy(d => d.Name, StringComparer.Ordinal)
            .Select(d => new ReportCatalogItem(d.Key, d.Name, d.Description, d.Parameters)).ToList();

    public bool UsesSnapshots(string reportKey) => _byKey.TryGetValue(reportKey, out var d) && d.UsesSnapshots;

    public Task<ReportTable> BuildAsync(string reportKey, ReportFilters filters, CancellationToken ct)
    {
        if (!_byKey.TryGetValue(reportKey, out var definition))
            throw new CollectionsReportNotFoundException($"Report '{reportKey}' was not found.");
        return definition.BuildAsync(filters, ReportClock.Today(clock), ct);
    }

    public async Task<bool> IsSnapshotReadyAsync(CancellationToken ct)
    {
        var today = ReportClock.Today(clock);
        foreach (var period in await source.ListLatestCompletedPerLobAsync(ct))
        {
            if (period.RunDate >= today) continue;   // its snapshot is not due yet
            var snapshot = await repository.GetSnapshotAsync(period.LineOfBusinessId, period.Year, period.Month, ct);
            if (snapshot is null || snapshot.DemandSourceKey != period.SourceKey) return false;
        }
        return true;
    }
}
