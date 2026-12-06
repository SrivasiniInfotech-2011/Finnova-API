using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public class DebtCollectorTransferRepository(FinnovaDbContext db) : IDebtCollectorTransferRepository
{
    private IQueryable<DebtCollectorAssignment> ActiveOf(
        Guid lob, Guid? branch, Guid collector, int year, int month, bool tracked)
    {
        var q = tracked ? db.DebtCollectorAssignments.AsQueryable() : db.DebtCollectorAssignments.AsNoTracking();
        q = q.Where(x => x.Status == AssignmentStatus.Active && x.LineOfBusinessId == lob
                         && x.DebtCollectorId == collector && x.DemandPeriodYear == year && x.DemandPeriodMonth == month);
        if (branch is { } b) q = q.Where(x => x.BranchId == b);
        return q;
    }

    public async Task<List<DebtCollectorAssignment>> GetActiveForTransferAsync(
        Guid lineOfBusinessId, Guid? branchId, Guid fromCollectorId, int year, int month,
        IReadOnlyCollection<Guid>? accountIds, CancellationToken ct)
    {
        var q = ActiveOf(lineOfBusinessId, branchId, fromCollectorId, year, month, tracked: true);
        if (accountIds is null) return await q.OrderBy(x => x.AccountId).ToListAsync(ct);

        var result = new List<DebtCollectorAssignment>();
        foreach (var chunk in accountIds.Chunk(2000))          // keep the IN list small
            result.AddRange(await q.Where(x => chunk.Contains(x.AccountId)).ToListAsync(ct));
        return result.OrderBy(x => x.AccountId).ToList();
    }

    public async Task<(List<DebtCollectorAssignment> Items, int Total, decimal TotalAmount)> SearchCandidatesAsync(
        Guid lineOfBusinessId, Guid? branchId, Guid collectorId, int year, int month,
        int page, int pageSize, CancellationToken ct)
    {
        var q = ActiveOf(lineOfBusinessId, branchId, collectorId, year, month, tracked: false);
        var total = await q.CountAsync(ct);
        var sum = total == 0 ? 0m : await q.SumAsync(x => x.OverdueAmount, ct);
        var items = await q.OrderByDescending(x => x.OverdueDays).ThenBy(x => x.AccountId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total, sum);
    }

    public async Task<Dictionary<Guid, string>> GetAccountDisplaysAsync(
        IReadOnlyCollection<Guid> revisionIds, IReadOnlyCollection<Guid> accountIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, string>();
        if (revisionIds.Count == 0) return result;
        var revisions = revisionIds.ToList();
        foreach (var chunk in accountIds.Distinct().Chunk(2000))
        {
            var rows = await db.DemandRows.AsNoTracking()
                .Where(x => revisions.Contains(x.DemandRunRevisionId) && chunk.Contains(x.AccountId))
                .Select(x => new { x.AccountId, x.AccountDisplay }).Distinct().ToListAsync(ct);
            foreach (var r in rows) result.TryAdd(r.AccountId, r.AccountDisplay);
        }
        return result;
    }

    public Task<DebtCollectorDueTransfer?> GetByKeyAsync(string idempotencyKey, CancellationToken ct) =>
        db.DebtCollectorDueTransfers.AsNoTracking().FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);

    public Task<DebtCollectorDueTransfer?> GetAsync(Guid id, CancellationToken ct) =>
        db.DebtCollectorDueTransfers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<bool> TryAddAsync(DebtCollectorDueTransfer transfer, CancellationToken ct)
    {
        db.DebtCollectorDueTransfers.Add(transfer);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.Entry(transfer).State = EntityState.Detached;   // lost the race on the unique key
            return false;
        }
    }

    public async Task<(List<DebtCollectorDueTransfer> Items, int Total)> SearchAsync(
        TransferFilter f, int page, int pageSize, CancellationToken ct)
    {
        var q = db.DebtCollectorDueTransfers.AsNoTracking().AsQueryable();
        if (f.LineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
        if (f.BranchId is { } b) q = q.Where(x => x.BranchId == b);
        if (f.FromDebtCollectorId is { } from) q = q.Where(x => x.FromDebtCollectorId == from);
        if (f.ToDebtCollectorId is { } to) q = q.Where(x => x.ToDebtCollectorId == to);
        if (f.FromUtc is { } fu) q = q.Where(x => x.CreatedAtUtc >= fu);
        if (f.ToUtc is { } tu) q = q.Where(x => x.CreatedAtUtc < tu);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<List<DebtCollectorAssignmentHistory>> GetHistoryAsync(Guid transferId, CancellationToken ct) =>
        db.DebtCollectorAssignmentHistory.AsNoTracking().Where(x => x.TransferId == transferId)
            .OrderBy(x => x.AccountId).ToListAsync(ct);
}
