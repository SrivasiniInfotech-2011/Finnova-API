using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

/// <summary>
/// Default overdue source: Demand rows with arrears (A1), ageing from the Demand Run Date (A2),
/// monthly runs only (A16). All reads are set-based; there are no per-account queries (R12).
/// </summary>
public class OverdueAccountSource(FinnovaDbContext db) : IOverdueAccountSource
{
    private static readonly TimeZoneInfo BusinessZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    private static DateOnly RunDateOf(DateTime requestedAtUtc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(requestedAtUtc, DateTimeKind.Utc), BusinessZone));

    private IQueryable<DemandRun> CompletedRuns() => db.DemandRuns.AsNoTracking()
        .Where(r => r.Frequency == "Monthly"
                    && (r.Status == DemandRunStatus.Completed || r.Status == DemandRunStatus.PartiallyFailed));

    public async Task<DemandPeriodRef?> GetLatestCompletedAsync(Guid lineOfBusinessId, CancellationToken ct)
    {
        var latest = await CompletedRuns().Where(r => r.LineOfBusinessId == lineOfBusinessId)
            .OrderByDescending(r => r.PeriodYear).ThenByDescending(r => r.PeriodMonth)
            .Select(r => new { r.PeriodYear, r.PeriodMonth })
            .FirstOrDefaultAsync(ct);
        return latest is null ? null : await FindCompletedAsync(lineOfBusinessId, latest.PeriodYear, latest.PeriodMonth, ct);
    }

    public async Task<DemandPeriodRef?> FindCompletedAsync(Guid lineOfBusinessId, int year, int month, CancellationToken ct)
    {
        var runs = await (
            from r in CompletedRuns()
            join v in db.DemandRunRevisions.AsNoTracking()
                on new { RunId = r.Id, Rev = r.CurrentRevisionNumber }
                equals new { RunId = v.DemandRunId, Rev = v.RevisionNumber }
            where r.LineOfBusinessId == lineOfBusinessId && r.PeriodYear == year && r.PeriodMonth == month
            select new { RevisionId = v.Id, r.Status, r.RequestedAtUtc }).ToListAsync(ct);
        if (runs.Count == 0) return null;

        // Demand Run Date: earliest run date of the period (a period can hold several branch-scoped runs).
        var runDate = runs.Min(r => RunDateOf(r.RequestedAtUtc));
        return new DemandPeriodRef(lineOfBusinessId, year, month,
            runs.All(r => r.Status == DemandRunStatus.Completed),
            runs.Select(r => r.RevisionId).ToList(), runDate);
    }

    public async Task<IReadOnlyList<DemandPeriodRef>> ListLatestCompletedPerLobAsync(CancellationToken ct)
    {
        var lobIds = await CompletedRuns().Select(r => r.LineOfBusinessId).Distinct().ToListAsync(ct);
        var result = new List<DemandPeriodRef>();
        foreach (var lob in lobIds)   // few LOBs; each call is set-based
        {
            var period = await GetLatestCompletedAsync(lob, ct);
            if (period is not null) result.Add(period);
        }
        return result;
    }

    public async Task<IReadOnlyList<OverdueAccount>> ReadAsync(
        DemandPeriodRef period, Guid? branchId, DateOnly asOf, CancellationToken ct)
    {
        var revisionIds = period.RevisionIds.ToList();
        var rows = db.DemandRows.AsNoTracking().Where(x =>
            revisionIds.Contains(x.DemandRunRevisionId) && x.Status == DemandRowStatus.Completed && x.Arrears > 0);
        if (branchId is { } b) rows = rows.Where(x => x.BranchId == b);

        // One grouped query: one row per account crosses the wire.
        var current = await rows
            .GroupBy(x => new { x.AccountId, x.CustomerId, x.BranchId, x.LineOfBusinessId })
            .Select(g => new { g.Key.AccountId, g.Key.CustomerId, g.Key.BranchId, g.Key.LineOfBusinessId, Arrears = g.Sum(x => x.Arrears) })
            .ToListAsync(ct);
        if (current.Count == 0) return Array.Empty<OverdueAccount>();

        var currentIndex = OverdueAgeCalculator.PeriodIndex(period.Year, period.Month);
        var minIndex = currentIndex - OverdueAgeCalculator.LookBackPeriods;

        // Earlier monthly periods of this LOB inside the look-back window, with their Demand Run Dates.
        var earlier = await (
            from r in CompletedRuns()
            join v in db.DemandRunRevisions.AsNoTracking()
                on new { RunId = r.Id, Rev = r.CurrentRevisionNumber }
                equals new { RunId = v.DemandRunId, Rev = v.RevisionNumber }
            where r.LineOfBusinessId == period.LineOfBusinessId
                  && r.PeriodYear * 12 + (r.PeriodMonth - 1) >= minIndex
                  && r.PeriodYear * 12 + (r.PeriodMonth - 1) < currentIndex
            select new { RevisionId = v.Id, r.PeriodYear, r.PeriodMonth, r.RequestedAtUtc }).ToListAsync(ct);

        var periodOfRevision = earlier.ToDictionary(
            x => x.RevisionId, x => OverdueAgeCalculator.PeriodIndex(x.PeriodYear, x.PeriodMonth));
        var runDateOfPeriod = earlier
            .GroupBy(x => OverdueAgeCalculator.PeriodIndex(x.PeriodYear, x.PeriodMonth))
            .ToDictionary(g => g.Key, g => g.Min(x => RunDateOf(x.RequestedAtUtc)));

        var priorByAccount = new Dictionary<Guid, Dictionary<int, DateOnly>>();
        if (periodOfRevision.Count > 0)
        {
            var earlierIds = periodOfRevision.Keys.ToList();
            // Chunk the account ids so the IN list stays small and the plan stays an index seek.
            foreach (var chunk in current.Select(x => x.AccountId).Chunk(2000))
            {
                var prior = await db.DemandRows.AsNoTracking()
                    .Where(x => earlierIds.Contains(x.DemandRunRevisionId)
                                && x.Status == DemandRowStatus.Completed && x.Arrears > 0
                                && chunk.Contains(x.AccountId))
                    .Select(x => new { x.AccountId, x.DemandRunRevisionId })
                    .Distinct()
                    .ToListAsync(ct);
                foreach (var p in prior)
                {
                    var idx = periodOfRevision[p.DemandRunRevisionId];
                    if (!priorByAccount.TryGetValue(p.AccountId, out var map))
                        priorByAccount[p.AccountId] = map = new Dictionary<int, DateOnly>();
                    map[idx] = runDateOfPeriod[idx];
                }
            }
        }

        var empty = new Dictionary<int, DateOnly>();
        return current
            .Select(x => new OverdueAccount(
                x.AccountId, x.CustomerId, x.BranchId, x.LineOfBusinessId,
                OverdueAgeCalculator.ComputeDays(currentIndex, period.RunDate,
                    priorByAccount.TryGetValue(x.AccountId, out var m) ? m : empty, asOf),
                x.Arrears, period.Year, period.Month))
            .OrderBy(x => x.AccountId)
            .ToList();
    }
}
