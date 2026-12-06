using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Repository.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectionsReports.Snapshots;

public sealed record SnapshotBuildResult(string Outcome, int AccountCount, decimal TotalOverdue, DateOnly AsOfDate);

/// <summary>
/// Builds the Overdue Snapshot of one LOB and monthly Demand period (Assumptions A2, A3). The overdue days come from
/// IOverdueAccountSource (OverdueAgeCalculator), so reports and debt collector assignment always agree.
/// </summary>
public sealed class OdSnapshotBuilder(
    IOverdueAccountSource source, ICollectionsReportRepository repository,
    IOptions<CollectionsReportOptions> options, ILogger<OdSnapshotBuilder> logger)
{
    public async Task<SnapshotBuildResult> BuildAsync(DemandPeriodRef period, string actor, CancellationToken ct)
    {
        var started = DateTime.UtcNow;
        var asOf = period.RunDate.AddDays(1);
        var existing = await repository.GetSnapshotAsync(period.LineOfBusinessId, period.Year, period.Month, ct);
        if (existing is not null && existing.DemandSourceKey == period.SourceKey)
            return new SnapshotBuildResult("Unchanged", existing.AccountCount, existing.TotalOverdue, existing.AsOfDate);

        var accounts = await source.ReadAsync(period, null, asOf, ct);
        var extras = await repository.ReadDemandExtrasAsync(period.RevisionIds.ToList(), ct);

        var header = new OdSnapshot
        {
            LineOfBusinessId = period.LineOfBusinessId,
            PeriodYear = period.Year,
            PeriodMonth = period.Month,
            DemandSourceKey = period.SourceKey,
            RunDate = period.RunDate,
            AsOfDate = asOf,
            IsComplete = period.IsFullyCompleted,
            BuiltBy = actor,
            BuiltAtUtc = DateTime.UtcNow
        };

        var rows = new List<OdSnapshotRow>(accounts.Count);
        foreach (var a in accounts)
        {
            extras.TryGetValue(a.AccountId, out var x);
            rows.Add(new OdSnapshotRow
            {
                SnapshotId = header.Id,
                AccountId = a.AccountId,
                CustomerId = a.CustomerId,
                BranchId = a.BranchId,
                LineOfBusinessId = a.LineOfBusinessId,
                AccountNumber = x?.AccountNumber ?? a.AccountId.ToString("N"),
                CustomerName = x?.CustomerName ?? string.Empty,
                OverdueSinceDate = asOf.AddDays(-a.OverdueDays),
                CurrentDue = x?.CurrentDue ?? 0m,
                OverdueAmount = a.OverdueAmount,
                Odi = x?.Odi ?? 0m,
                OtherCharges = x?.OtherCharges ?? 0m
            });
        }
        header.AccountCount = rows.Count;
        header.TotalOverdue = rows.Sum(r => r.OverdueAmount);

        await repository.ReplaceSnapshotAsync(header, rows, Math.Max(100, options.Value.SnapshotBatchSize), ct);

        var elapsed = DateTime.UtcNow - started;
        if (elapsed > TimeSpan.FromMinutes(options.Value.SlowBuildWarnMinutes))
            logger.LogWarning("Overdue snapshot build took {Minutes:N1} minutes for LOB {Lob} period {Year}-{Month}.",
                elapsed.TotalMinutes, period.LineOfBusinessId, period.Year, period.Month);
        return new SnapshotBuildResult(existing is null ? "Created" : "Rebuilt", header.AccountCount, header.TotalOverdue, asOf);
    }
}
