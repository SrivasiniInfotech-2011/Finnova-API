using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public class DebtCollectorDiaryRepository(FinnovaDbContext db) : IDebtCollectorDiaryRepository
{
    private const int BranchLevel = 5;
    private const int MaxAppendAttempts = 5;

    public Task<LoanAccount?> GetAccountAsync(Guid accountId, CancellationToken ct) =>
        db.LoanAccounts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == accountId, ct);

    public Task<DebtCollectorMaster?> GetCollectorByUserAsync(Guid userId, CancellationToken ct) =>
        db.DebtCollectorMasters.AsNoTracking().FirstOrDefaultAsync(x => x.UserAccountId == userId && x.IsActive, ct);

    public Task<bool> IsAssignedToCollectorAsync(Guid accountId, Guid collectorId, CancellationToken ct) =>
        db.DebtCollectorAssignments.AsNoTracking().AnyAsync(
            x => x.AccountId == accountId && x.DebtCollectorId == collectorId && x.Status == AssignmentStatus.Active, ct);

    public async Task<List<DiaryAccountOption>> SearchAccountsAsync(
        string? search, Guid? branchId, Guid? collectorId, int take, CancellationToken ct)
    {
        var q = db.LoanAccounts.AsNoTracking().Where(a => a.Status == AccountStatus.Active);
        if (branchId is { } b) q = q.Where(a => a.BranchId == b);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(a => a.AccountNumber.Contains(s) || (a.CustomerNameSnapshot != null && a.CustomerNameSnapshot.Contains(s))
                             || a.AccountName.Contains(s));
        }

        // A collector sees only the accounts assigned to them.
        if (collectorId is { } c)
        {
            var mine = db.DebtCollectorAssignments.AsNoTracking()
                .Where(x => x.DebtCollectorId == c && x.Status == AssignmentStatus.Active).Select(x => x.AccountId);
            q = q.Where(a => mine.Contains(a.Id));
        }

        var rows = await q.OrderBy(a => a.AccountNumber).Take(take).ToListAsync(ct);
        var branchIds = rows.Where(r => r.BranchId.HasValue).Select(r => r.BranchId!.Value).Distinct().ToList();
        var lobIds = rows.Where(r => r.LineOfBusinessId.HasValue).Select(r => r.LineOfBusinessId!.Value).Distinct().ToList();
        var branches = await GetBranchNamesAsync(branchIds, ct);
        var lobs = await db.LinesOfBusiness.AsNoTracking().Where(l => lobIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.LOB_Name, ct);
        var assigned = collectorId is { } cc
            ? (await db.DebtCollectorAssignments.AsNoTracking()
                .Where(x => x.DebtCollectorId == cc && x.Status == AssignmentStatus.Active && rows.Select(r => r.Id).Contains(x.AccountId))
                .Select(x => x.AccountId).ToListAsync(ct)).ToHashSet()
            : new HashSet<Guid>();

        return rows.Select(a => new DiaryAccountOption(
            a.Id, a.AccountNumber, a.CustomerNameSnapshot ?? a.AccountName, a.BranchId,
            a.BranchId is { } bi && branches.TryGetValue(bi, out var bn) ? bn : null,
            a.LineOfBusinessId, a.LineOfBusinessId is { } li && lobs.TryGetValue(li, out var ln) ? ln : null,
            assigned.Contains(a.Id))).ToList();
    }

    public async Task<DiaryAccountContext?> GetAccountContextAsync(Guid accountId, CancellationToken ct)
    {
        var a = await GetAccountAsync(accountId, ct);
        if (a is null) return null;
        var branchName = a.BranchId is { } bi ? (await GetBranchNamesAsync(new[] { bi }, ct)).GetValueOrDefault(bi) : null;
        var lobName = a.LineOfBusinessId is { } li
            ? await db.LinesOfBusiness.AsNoTracking().Where(l => l.Id == li).Select(l => l.LOB_Name).FirstOrDefaultAsync(ct) : null;
        var diary = await db.DebtCollectorDiaries.AsNoTracking().FirstOrDefaultAsync(d => d.AccountId == accountId, ct);
        var pending = diary is null ? 0 : await db.DebtCollectorRemarks.AsNoTracking()
            .CountAsync(r => r.DiaryId == diary.Id && r.TaskStatus == RemarkTaskStatus.Pending, ct);
        var collector = await (from asg in db.DebtCollectorAssignments.AsNoTracking()
                               join c in db.DebtCollectorMasters.AsNoTracking() on asg.DebtCollectorId equals c.Id
                               where asg.AccountId == accountId && asg.Status == AssignmentStatus.Active
                               select new { c.Code, c.Name }).FirstOrDefaultAsync(ct);

        // Cheque returns: bounced receipts that paid this account.
        var cheques = await (from line in db.ReceiptLines.AsNoTracking()
                             join r in db.Receipts.AsNoTracking() on line.ReceiptId equals r.Id
                             join c in db.ReceiptChequeDetails.AsNoTracking() on r.Id equals c.ReceiptId
                             where line.LoanAccountId == accountId && r.IsBounced
                             select new { c.InstrumentNo, c.InstrumentDate, c.DraweeBankName, r.DocNo, line.Amount, line.ReceiptId })
            .ToListAsync(ct);
        var returns = cheques.GroupBy(x => new { x.ReceiptId, x.InstrumentNo, x.InstrumentDate, x.DraweeBankName, x.DocNo })
            .Select(g => new ChequeReturnItem(g.Key.InstrumentNo, g.Key.InstrumentDate, g.Key.DraweeBankName, g.Sum(x => x.Amount), g.Key.DocNo))
            .OrderByDescending(x => x.InstrumentDate).ToList();

        var count = diary is null ? 0 : await db.DebtCollectorRemarks.AsNoTracking().CountAsync(r => r.DiaryId == diary.Id, ct);
        return new DiaryAccountContext(
            a.Id, a.AccountNumber, a.CustomerNameSnapshot ?? a.AccountName, a.BranchId, branchName, a.LineOfBusinessId, lobName,
            a.Status.ToString(), diary?.Id, diary?.DiaryNumber, count, pending, collector?.Code, collector?.Name, returns);
    }

    public Task<List<IdName>> GetBranchesAsync(CancellationToken ct) =>
        db.Locations.AsNoTracking().Where(l => l.IsActive && l.Level == BranchLevel).OrderBy(l => l.Name)
            .Select(l => new IdName(l.Id, l.Name)).ToListAsync(ct);

    public Task<bool> BranchExistsAsync(Guid branchId, CancellationToken ct) =>
        db.Locations.AsNoTracking().AnyAsync(l => l.Id == branchId && l.IsActive && l.Level == BranchLevel, ct);

    public async Task<List<DiaryUserOption>> GetUsersForBranchAsync(Guid branchId, CancellationToken ct)
    {
        var ids = db.UserBranchAssociations.AsNoTracking()
            .Where(x => x.UserAccountId != null && (x.IsAll || x.LocationId == branchId)).Select(x => x.UserAccountId!.Value);
        return await db.UserAccounts.AsNoTracking().Where(u => u.IsActive && ids.Contains(u.Id)).OrderBy(u => u.Name)
            .Select(u => new DiaryUserOption(u.Id, u.UserCode, u.Name)).ToListAsync(ct);
    }

    public Task<bool> IsUserEligibleForBranchAsync(Guid userId, Guid branchId, CancellationToken ct) =>
        (from u in db.UserAccounts.AsNoTracking()
         join a in db.UserBranchAssociations.AsNoTracking() on u.Id equals a.UserAccountId
         where u.Id == userId && u.IsActive && (a.IsAll || a.LocationId == branchId)
         select u.Id).AnyAsync(ct);

    public async Task<Dictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        return list.Count == 0 ? new() : await db.UserAccounts.AsNoTracking().Where(u => list.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);
    }

    public async Task<Dictionary<Guid, string>> GetBranchNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        return list.Count == 0 ? new() : await db.Locations.AsNoTracking().Where(l => list.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.Name, ct);
    }

    public Task<DebtCollectorDiary?> GetDiaryByAccountAsync(Guid accountId, CancellationToken ct) =>
        db.DebtCollectorDiaries.AsNoTracking().FirstOrDefaultAsync(x => x.AccountId == accountId, ct);

    public Task<DebtCollectorDiary?> GetDiaryAsync(Guid diaryId, CancellationToken ct) =>
        db.DebtCollectorDiaries.AsNoTracking().FirstOrDefaultAsync(x => x.Id == diaryId, ct);

    public async Task<bool> TryAddDiaryAsync(DebtCollectorDiary diary, CancellationToken ct)
    {
        db.DebtCollectorDiaries.Add(diary);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.Entry(diary).State = EntityState.Detached;      // lost the race on the unique account index
            return false;
        }
    }

    public Task<DebtCollectorRemark?> GetRemarkByKeyAsync(Guid sender, string idempotencyKey, CancellationToken ct) =>
        db.DebtCollectorRemarks.AsNoTracking().Include(x => x.Diary)
            .FirstOrDefaultAsync(x => x.SenderUserId == sender && x.IdempotencyKey == idempotencyKey, ct);

    public Task<DebtCollectorRemark?> GetRemarkAsync(Guid remarkId, CancellationToken ct) =>
        db.DebtCollectorRemarks.Include(x => x.Diary).FirstOrDefaultAsync(x => x.Id == remarkId, ct);

    public async Task AppendRemarkAsync(
        Guid diaryId, DebtCollectorRemark remark, DebtCollectorRemarkEvent ev,
        DebtCollectorRemark? parent, DebtCollectorRemarkEvent? parentEvent, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var diary = await db.DebtCollectorDiaries.FirstAsync(x => x.Id == diaryId, ct);
            remark.DiaryId = diaryId;
            remark.Sequence = diary.LastRemarkSequence + 1;
            remark.ReferenceNumber = Finnova.Models.Domain.ValueObjects.DiaryRules.FormatReference(diary.DiaryNumber, remark.Sequence);
            diary.LastRemarkSequence = remark.Sequence;
            diary.UpdatedAtUtc = DateTime.UtcNow;
            ev.RemarkId = remark.Id;
            ev.DiaryId = diaryId;
            db.DebtCollectorRemarks.Add(remark);
            db.DebtCollectorRemarkEvents.Add(ev);
            if (parentEvent is not null) db.DebtCollectorRemarkEvents.Add(parentEvent);
            try
            {
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (Exception ex) when ((ex is DbUpdateConcurrencyException or DbUpdateException) && attempt < MaxAppendAttempts)
            {
                // Another remark took this sequence. Drop our pending rows, reload the diary and try again.
                db.Entry(remark).State = EntityState.Detached;
                db.Entry(ev).State = EntityState.Detached;
                if (parentEvent is not null) db.Entry(parentEvent).State = EntityState.Detached;
                db.Entry(diary).State = EntityState.Detached;
                if (parent is not null) await db.Entry(parent).ReloadAsync(ct);
            }
        }
    }

    public void SetExpectedRowVersion(DebtCollectorRemark remark, byte[] version) =>
        db.Entry(remark).Property(x => x.RowVersion).OriginalValue = version;

    public void AddEdit(DebtCollectorRemarkEdit edit) => db.DebtCollectorRemarkEdits.Add(edit);

    public async Task<Dictionary<Guid, int>> GetEditCountsAsync(IReadOnlyCollection<Guid> remarkIds, CancellationToken ct)
    {
        var ids = remarkIds.Distinct().ToList();
        if (ids.Count == 0) return new();
        var rows = await db.DebtCollectorRemarkEdits.AsNoTracking().Where(e => ids.Contains(e.RemarkId))
            .GroupBy(e => e.RemarkId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return rows.ToDictionary(x => x.Key, x => x.Count);
    }

    public async Task<Dictionary<Guid, int>> GetImageCountsAsync(IReadOnlyCollection<Guid> remarkIds, CancellationToken ct)
    {
        var ids = remarkIds.Distinct().ToList();
        if (ids.Count == 0) return new();
        var rows = await db.DebtCollectorRemarkImages.AsNoTracking().Where(i => !i.IsDeleted && ids.Contains(i.RemarkId))
            .GroupBy(i => i.RemarkId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return rows.ToDictionary(x => x.Key, x => x.Count);
    }

    public Task<List<DebtCollectorRemarkEdit>> GetEditsAsync(Guid remarkId, CancellationToken ct) =>
        db.DebtCollectorRemarkEdits.AsNoTracking().Where(e => e.RemarkId == remarkId).OrderBy(e => e.EditedAtUtc).ToListAsync(ct);

    public Task<List<DebtCollectorRemarkImage>> GetImagesAsync(Guid remarkId, CancellationToken ct) =>
        db.DebtCollectorRemarkImages.AsNoTracking().Where(i => i.RemarkId == remarkId && !i.IsDeleted)
            .OrderBy(i => i.UploadedAtUtc).ThenBy(i => i.Id).ToListAsync(ct);

    public Task<DebtCollectorRemarkImage?> GetImageAsync(Guid remarkId, Guid imageId, CancellationToken ct) =>
        db.DebtCollectorRemarkImages.FirstOrDefaultAsync(i => i.Id == imageId && i.RemarkId == remarkId && !i.IsDeleted, ct);

    public void AddImage(DebtCollectorRemarkImage image) => db.DebtCollectorRemarkImages.Add(image);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public void AddEvent(DebtCollectorRemarkEvent ev) => db.DebtCollectorRemarkEvents.Add(ev);

    private IQueryable<DebtCollectorRemark> Visible(Guid actor) =>
        db.DebtCollectorRemarks.AsNoTracking().Include(x => x.Diary)
            .Where(r => r.Visibility == RemarkVisibility.General || r.SenderUserId == actor || r.AssignedUserId == actor);

    public async Task<(List<DebtCollectorRemark> Items, int Total)> SearchRemarksAsync(
        RemarkFilter f, int page, int pageSize, CancellationToken ct)
    {
        var q = Visible(f.Actor);
        q = f.Mode switch
        {
            RemarkListMode.Inbox => q.Where(r => r.AssignedUserId == f.Actor),
            RemarkListMode.Outbox => q.Where(r => r.SenderUserId == f.Actor),
            _ => q,
        };
        if (f.AccountId is { } aid) q = q.Where(r => r.AccountId == aid);
        if (!string.IsNullOrWhiteSpace(f.AccountNumber)) { var s = f.AccountNumber.Trim(); q = q.Where(r => r.Diary.AccountNumber.Contains(s)); }
        if (!string.IsNullOrWhiteSpace(f.DiaryNumber)) { var s = f.DiaryNumber.Trim(); q = q.Where(r => r.Diary.DiaryNumber == s || r.ReferenceNumber == s); }
        if (!string.IsNullOrWhiteSpace(f.CustomerName)) { var s = f.CustomerName.Trim(); q = q.Where(r => r.Diary.CustomerName.Contains(s)); }
        if (f.FromDate is { } from) q = q.Where(r => r.NextActionDate >= from);
        if (f.ToDate is { } to) q = q.Where(r => r.NextActionDate <= to);
        if (f.PendingOnly) q = q.Where(r => r.TaskStatus == RemarkTaskStatus.Pending);

        var total = await q.CountAsync(ct);
        var items = f.PendingOnly || f.Mode == RemarkListMode.Inbox
            ? await q.OrderBy(r => r.NextActionDate == null).ThenBy(r => r.NextActionDate).ThenByDescending(r => r.CreatedAtUtc).ThenBy(r => r.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct)
            : await q.OrderByDescending(r => r.CreatedAtUtc).ThenByDescending(r => r.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<List<DebtCollectorRemark>> GetVisibleRemarksOfDiaryAsync(Guid diaryId, Guid actor, CancellationToken ct) =>
        Visible(actor).Where(r => r.DiaryId == diaryId).OrderBy(r => r.Sequence).ToListAsync(ct);

    public Task<List<DebtCollectorRemarkEvent>> GetEventsAsync(Guid remarkId, CancellationToken ct) =>
        db.DebtCollectorRemarkEvents.AsNoTracking().Where(e => e.RemarkId == remarkId).OrderBy(e => e.OccurredAtUtc).ToListAsync(ct);

    public async Task<List<DemandPeriodRow>> GetDemandRowsAsync(Guid accountId, int take, CancellationToken ct)
    {
        var rows = await (from r in db.DemandRows.AsNoTracking()
                          join b in db.DemandBatches.AsNoTracking() on r.DemandBatchId equals b.Id
                          where r.AccountId == accountId && b.Frequency == "Monthly"
                          orderby b.PeriodYear descending, b.PeriodMonth descending, b.RevisionNumber descending
                          select new { b.PeriodYear, b.PeriodMonth, r.CurrentDue, r.Arrears, r.Odi, r.OtherCharges, r.TotalCharges, r.TotalDemand })
            .Take(take * 3).ToListAsync(ct);
        // Several revisions of one period: keep the newest per period (rows are already newest-first).
        return rows.GroupBy(x => (x.PeriodYear, x.PeriodMonth)).Select(g => g.First()).Take(take)
            .Select(x => new DemandPeriodRow(x.PeriodYear, x.PeriodMonth, x.CurrentDue, x.Arrears, x.Odi, x.OtherCharges, x.TotalCharges, x.TotalDemand))
            .ToList();
    }

    public async Task<List<ReceiptCredit>> GetReceiptCreditsAsync(Guid accountId, CancellationToken ct)
    {
        var rows = await (from l in db.ReceiptLines.AsNoTracking()
                          join r in db.Receipts.AsNoTracking() on l.ReceiptId equals r.Id
                          where l.LoanAccountId == accountId && !r.IsCancelled && !r.IsBounced && r.Status != ReceiptStatus.Revoked
                          orderby r.DocDate, r.DocNo
                          select new { r.DocDate, r.DocNo, l.ComponentCode, l.Amount }).ToListAsync(ct);
        return rows.Select(x => new ReceiptCredit(x.DocDate, x.DocNo, x.ComponentCode, x.Amount)).ToList();
    }
}
