using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

/// <summary>All reads are set-based; no per-account queries (R16).</summary>
public class CollectionsReportRepository(FinnovaDbContext db) : ICollectionsReportRepository
{
    // ---- snapshots ----
    public Task<OdSnapshot?> GetSnapshotAsync(Guid lineOfBusinessId, int year, int month, CancellationToken ct) =>
        db.OdSnapshots.AsNoTracking().FirstOrDefaultAsync(
            x => x.LineOfBusinessId == lineOfBusinessId && x.PeriodYear == year && x.PeriodMonth == month, ct);

    public async Task<IReadOnlyDictionary<Guid, DemandAccountExtras>> ReadDemandExtrasAsync(
        IReadOnlyCollection<Guid> revisionIds, CancellationToken ct)
    {
        var ids = revisionIds.ToList();
        var rows = await db.DemandRows.AsNoTracking()
            .Where(x => ids.Contains(x.DemandRunRevisionId) && x.Status == DemandRowStatus.Completed && x.Arrears > 0)
            .GroupBy(x => x.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                AccountNumber = g.Max(x => x.AccountDisplay),
                CustomerName = g.Max(x => x.CustomerDisplay),
                CurrentDue = g.Sum(x => x.CurrentDue),
                Odi = g.Sum(x => x.Odi),
                OtherCharges = g.Sum(x => x.OtherCharges)
            })
            .ToListAsync(ct);
        return rows.ToDictionary(
            x => x.AccountId,
            x => new DemandAccountExtras(x.AccountId, x.AccountNumber, x.CustomerName, x.CurrentDue, x.Odi, x.OtherCharges));
    }

    public async Task ReplaceSnapshotAsync(OdSnapshot header, IReadOnlyList<OdSnapshotRow> rows, int batchSize, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var oldIds = await db.OdSnapshots
            .Where(x => x.LineOfBusinessId == header.LineOfBusinessId
                        && x.PeriodYear == header.PeriodYear && x.PeriodMonth == header.PeriodMonth)
            .Select(x => x.Id).ToListAsync(ct);
        if (oldIds.Count > 0)
        {
            if (db.Database.IsRelational())
            {
                await db.OdSnapshotRows.Where(x => oldIds.Contains(x.SnapshotId)).ExecuteDeleteAsync(ct);
                await db.OdSnapshots.Where(x => oldIds.Contains(x.Id)).ExecuteDeleteAsync(ct);
            }
            else   // EF InMemory (tests) has no set-based delete
            {
                db.OdSnapshotRows.RemoveRange(db.OdSnapshotRows.Where(x => oldIds.Contains(x.SnapshotId)));
                db.OdSnapshots.RemoveRange(db.OdSnapshots.Where(x => oldIds.Contains(x.Id)));
                await db.SaveChangesAsync(ct);
            }
        }

        db.OdSnapshots.Add(header);
        await db.SaveChangesAsync(ct);
        foreach (var chunk in rows.Chunk(Math.Max(1, batchSize)))
        {
            db.OdSnapshotRows.AddRange(chunk);
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<OdSnapshot>> GetSnapshotsInEffectAsync(DateOnly asOn, Guid? lineOfBusinessId, CancellationToken ct)
    {
        var q = db.OdSnapshots.AsNoTracking().Where(x => x.AsOfDate <= asOn);
        if (lineOfBusinessId is { } lob) q = q.Where(x => x.LineOfBusinessId == lob);
        var list = await q.ToListAsync(ct);   // headers only: periods x LOBs
        return list.GroupBy(x => x.LineOfBusinessId)
            .Select(g => g.OrderByDescending(x => x.AsOfDate).First()).ToList();
    }

    public async Task<IReadOnlyList<OdSnapshot>> GetSnapshotsByRunDateAsync(
        DateOnly from, DateOnly to, Guid? lineOfBusinessId, CancellationToken ct)
    {
        var q = db.OdSnapshots.AsNoTracking().Where(x => x.RunDate >= from && x.RunDate <= to);
        if (lineOfBusinessId is { } lob) q = q.Where(x => x.LineOfBusinessId == lob);
        return await q.OrderBy(x => x.PeriodYear).ThenBy(x => x.PeriodMonth).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OdRow>> ReadRowsAsync(IReadOnlyCollection<Guid> snapshotIds, Guid? branchId, CancellationToken ct)
    {
        var ids = snapshotIds.ToList();
        if (ids.Count == 0) return Array.Empty<OdRow>();
        var q = from r in db.OdSnapshotRows.AsNoTracking()
                join s in db.OdSnapshots.AsNoTracking() on r.SnapshotId equals s.Id
                where ids.Contains(r.SnapshotId)
                select new { r, s };
        if (branchId is { } b) q = q.Where(x => x.r.BranchId == b);
        return await q.Select(x => new OdRow(
                x.r.AccountId, x.r.BranchId, x.r.LineOfBusinessId, x.r.AccountNumber, x.r.CustomerName,
                x.r.OverdueSinceDate, x.r.CurrentDue, x.r.OverdueAmount, x.r.Odi, x.r.OtherCharges,
                x.s.AsOfDate, x.s.PeriodYear, x.s.PeriodMonth))
            .ToListAsync(ct);
    }

    // ---- names and collectors ----
    public async Task<ReportNames> GetNamesAsync(CancellationToken ct)
    {
        var lobs = await db.LinesOfBusiness.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.LOB_Name, ct);
        var branches = await db.Locations.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Code + " - " + x.Name, ct);
        var collectors = await db.DebtCollectorMasters.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Code + " - " + x.Name, ct);
        return new ReportNames(lobs, branches, collectors);
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> GetActiveCollectorByAccountAsync(CancellationToken ct) =>
        await db.DebtCollectorAssignments.AsNoTracking()
            .Where(x => x.Status == AssignmentStatus.Active)
            .ToDictionaryAsync(x => x.AccountId, x => x.DebtCollectorId, ct);

    // ---- cheque returns ----
    public Task<Receipt?> GetReceiptForReturnAsync(Guid receiptId, CancellationToken ct) =>
        db.Receipts.Include(x => x.Lines).Include(x => x.Cheque).FirstOrDefaultAsync(x => x.Id == receiptId, ct);

    public Task<int> CountPriorChequeReturnsAsync(Guid receiptId, Guid accountId, string instrumentNo, Guid draweeBankId, CancellationToken ct) =>
        db.ChequeReturnEvents.AsNoTracking().CountAsync(
            x => x.ReceiptId == receiptId
                 || (x.AccountId == accountId && x.InstrumentNo == instrumentNo && x.DraweeBankId == draweeBankId), ct);

    public Task<bool> ChequeReturnExistsAsync(Guid receiptId, DateOnly returnDate, CancellationToken ct) =>
        db.ChequeReturnEvents.AsNoTracking().AnyAsync(x => x.ReceiptId == receiptId && x.ReturnDate == returnDate, ct);

    public async Task<Guid?> GetActiveCollectorOfAccountAsync(Guid accountId, CancellationToken ct) =>
        await db.DebtCollectorAssignments.AsNoTracking()
            .Where(x => x.AccountId == accountId && x.Status == AssignmentStatus.Active)
            .Select(x => (Guid?)x.DebtCollectorId).FirstOrDefaultAsync(ct);

    public void AddChequeReturn(ChequeReturnEvent chequeReturn) => db.ChequeReturnEvents.Add(chequeReturn);

    public async Task<IReadOnlyList<ChequeReturnEvent>> SearchChequeReturnsAsync(
        DateOnly from, DateOnly to, Guid? lineOfBusinessId, Guid? branchId, Guid? debtCollectorId,
        bool firstTimeOnly, int limit, CancellationToken ct)
    {
        var q = db.ChequeReturnEvents.AsNoTracking().Where(x => x.ReturnDate >= from && x.ReturnDate <= to);
        if (lineOfBusinessId is { } lob) q = q.Where(x => x.LineOfBusinessId == lob);
        if (branchId is { } b) q = q.Where(x => x.BranchId == b);
        if (debtCollectorId is { } dc) q = q.Where(x => x.DebtCollectorId == dc);
        if (firstTimeOnly) q = q.Where(x => x.ReturnSequence == 1);
        return await q.OrderBy(x => x.ReturnDate).ThenBy(x => x.ReceiptDocNo).Take(limit).ToListAsync(ct);
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
