using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.AgingBucket.Resolution;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectionsReports.Reports;

public sealed record SlabInfo(string Code, string Description, int FromDay, int ToDay)
{
    public string Label => string.IsNullOrWhiteSpace(Description) ? Code : $"{Code} ({Description})";
}

public sealed record AgingContext(AgingBucketResolver Resolver, IReadOnlyList<SlabInfo> Slabs);

public sealed record ClassifiedOd(OdRow Row, int Days, string SlabCode, BucketCategory? Category, ValueSeverity? Severity, Guid? CollectorId);

public sealed record OdLoad(IReadOnlyList<OdSnapshot> Snapshots, IReadOnlyList<ClassifiedOd> Rows);

/// <summary>
/// Loads snapshot rows and classifies them in memory with the Current Aging Bucket Master. The same
/// resolver and the same overdue-since dates as debt collector assignment, so buckets always agree (R5.3).
/// </summary>
public sealed class OdReportData(
    ICollectionsReportRepository repository, IAgingBucketRepository aging, IOptions<CollectionsReportOptions> options)
{
    public const string Unclassified = "UNCLASSIFIED";

    public async Task<AgingContext> LoadAgingAsync(CancellationToken ct)
    {
        var configs = await aging.GetAllCurrentAsync(ct);
        var resolver = AgingBucketResolver.From(configs);
        if (resolver.IsEmpty)
            throw new CollectionsReportConflictException("Aging buckets are not configured. Publish them in the Aging Bucket Master first.");
        var slabs = configs.SelectMany(c => c.DaySlabs)
            .GroupBy(s => s.Code, StringComparer.Ordinal)
            .Select(g => g.OrderBy(s => s.FromDay).First())
            .OrderBy(s => s.FromDay).ThenBy(s => s.Code, StringComparer.Ordinal)
            .Select(s => new SlabInfo(s.Code, s.Description, s.FromDay, s.ToDay))
            .ToList();
        return new AgingContext(resolver, slabs);
    }

    /// <summary>Latest snapshot per LOB on or before <paramref name="asOn"/>, classified as of that date.</summary>
    public async Task<OdLoad> LoadAsync(DateOnly asOn, ReportFilters filters, AgingContext ctx, CancellationToken ct)
    {
        var snapshots = await repository.GetSnapshotsInEffectAsync(asOn, filters.LineOfBusinessId, ct);
        var rows = await repository.ReadRowsAsync(snapshots.Select(s => s.Id).ToList(), filters.BranchId, ct);
        var collectors = await repository.GetActiveCollectorByAccountAsync(ct);
        return new OdLoad(snapshots, Classify(rows, _ => asOn, ctx, collectors, filters.DebtCollectorId));
    }

    public IReadOnlyList<ClassifiedOd> Classify(
        IEnumerable<OdRow> rows, Func<OdRow, DateOnly> asOf, AgingContext ctx,
        IReadOnlyDictionary<Guid, Guid> collectors, Guid? collectorFilter)
    {
        var max = options.Value.MaxReportRows;
        var result = new List<ClassifiedOd>();
        foreach (var r in rows)
        {
            Guid? collector = collectors.TryGetValue(r.AccountId, out var c) ? c : null;
            if (collectorFilter is { } wanted && collector != wanted) continue;
            var days = Math.Max(0, asOf(r).DayNumber - r.OverdueSince.DayNumber);
            var cls = ctx.Resolver.Classify(r.LineOfBusinessId, r.BranchId, days, r.OverdueAmount);
            result.Add(new ClassifiedOd(r, days, cls?.DaySlabCode ?? Unclassified, cls?.Category, cls?.Severity, collector));
            if (result.Count > max)
                throw new CollectionsReportValidationException(
                    $"The report has more than {max:N0} rows. Narrow the filters (Line of Business, Branch, Debt Collector).");
        }
        return result;
    }
}

/// <summary>Ageing slab columns shared by the summary and the Days Past Due report.</summary>
public static class OdMatrix
{
    public static List<string> Codes(AgingContext ctx, IReadOnlyCollection<ClassifiedOd> rows)
    {
        var codes = ctx.Slabs.Select(s => s.Code).ToList();
        if (rows.Any(r => r.SlabCode == OdReportData.Unclassified)) codes.Add(OdReportData.Unclassified);
        return codes;
    }

    /// <summary>Two columns per slab (accounts, overdue amount), then total accounts and total overdue.</summary>
    public static List<ReportColumn> Columns(AgingContext ctx, IReadOnlyList<string> codes)
    {
        var columns = new List<ReportColumn>();
        foreach (var code in codes)
        {
            var label = code == OdReportData.Unclassified ? "Unclassified" : ctx.Slabs.First(s => s.Code == code).Label;
            columns.Add(new ReportColumn($"{code}_count", $"{label} - Accounts", "count"));
            columns.Add(new ReportColumn($"{code}_amount", $"{label} - Overdue (INR)", "amount"));
        }
        columns.Add(new ReportColumn("total_count", "Total Accounts", "count"));
        columns.Add(new ReportColumn("total_amount", "Total Overdue (INR)", "amount"));
        return columns;
    }

    public static List<object?> Values(IReadOnlyCollection<ClassifiedOd> group, IReadOnlyList<string> codes)
    {
        var values = new List<object?>();
        foreach (var code in codes)
        {
            var slab = group.Where(x => x.SlabCode == code).ToList();
            values.Add(slab.Count);
            values.Add(slab.Sum(x => x.Row.OverdueAmount));
        }
        values.Add(group.Count);
        values.Add(group.Sum(x => x.Row.OverdueAmount));
        return values;
    }
}
