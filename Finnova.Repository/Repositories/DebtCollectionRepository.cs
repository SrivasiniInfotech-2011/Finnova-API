using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Finnova.Repository.Repositories;

public class DebtCollectionRepository(FinnovaDbContext db) : IDebtCollectionRepository
{
    // ---- collectors ----
    public Task<DebtCollectorMaster?> GetCollectorAsync(Guid id, CancellationToken ct) =>
        db.DebtCollectorMasters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    /// <summary>Active collectors whose Entity Master Debt Collector is also active.</summary>
    public Task<List<DebtCollectorMaster>> GetActiveCollectorsAsync(CancellationToken ct) =>
        (from c in db.DebtCollectorMasters.AsNoTracking()
         join e in db.Entities.AsNoTracking() on c.EntityId equals e.Id
         where c.IsActive && e.IsActive && e.EntityType == EntityType.DebtCollector
         orderby c.Name, c.Code
         select c).ToListAsync(ct);

    public async Task<Dictionary<Guid, DebtCollectorMaster>> GetCollectorsByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        if (list.Count == 0) return new();
        return await db.DebtCollectorMasters.AsNoTracking().Where(x => list.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
    }

    // ---- rules ----
    public Task<DebtCollectorAllocationRule?> GetRuleAsync(Guid id, CancellationToken ct) =>
        db.DebtCollectorAllocationRules.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<bool> RuleCodeExistsAsync(string code, Guid? excludeId, CancellationToken ct)
    {
        var c = code.Trim();
        return db.DebtCollectorAllocationRules.AsNoTracking()
            .AnyAsync(x => x.Code == c && (excludeId == null || x.Id != excludeId), ct);
    }

    public Task<bool> RuleCriteriaExistsAsync(Guid collectorId, string daySlabCode, ValueSeverity? severity,
        Guid? lineOfBusinessId, Guid? branchId, Guid? regionId, Guid? excludeId, CancellationToken ct) =>
        db.DebtCollectorAllocationRules.AsNoTracking().AnyAsync(x =>
            x.DebtCollectorId == collectorId && x.DaySlabCode == daySlabCode && x.Severity == severity
            && x.LineOfBusinessId == lineOfBusinessId && x.BranchId == branchId && x.RegionId == regionId
            && (excludeId == null || x.Id != excludeId), ct);

    public async Task AddRuleAsync(DebtCollectorAllocationRule rule, CancellationToken ct)
    {
        db.DebtCollectorAllocationRules.Add(rule);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddRuleAuditAsync(DebtCollectorRuleAuditEntry entry, CancellationToken ct)
    {
        db.DebtCollectorRuleAuditEntries.Add(entry);
        await db.SaveChangesAsync(ct);
    }

    public async Task<(List<DebtCollectorAllocationRule> Items, int Total)> SearchRulesAsync(
        AllocationRuleFilter f, int page, int pageSize, CancellationToken ct)
    {
        var q = db.DebtCollectorAllocationRules.AsNoTracking().AsQueryable();
        if (f.DebtCollectorId is { } c) q = q.Where(x => x.DebtCollectorId == c);
        if (!string.IsNullOrWhiteSpace(f.DaySlabCode)) { var s = f.DaySlabCode.Trim(); q = q.Where(x => x.DaySlabCode == s); }
        if (f.BranchId is { } b) q = q.Where(x => x.BranchId == b);
        if (f.LineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
        if (f.RegionId is { } rg) q = q.Where(x => x.RegionId == rg);
        if (f.IsActive is { } a) q = q.Where(x => x.IsActive == a);

        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(x => x.DaySlabCode).ThenBy(x => x.Priority).ThenBy(x => x.Code)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<List<DebtCollectorAllocationRule>> GetActiveRulesAsync(CancellationToken ct) =>
        db.DebtCollectorAllocationRules.AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);

    public Task<List<DebtCollectorRuleAuditEntry>> GetRuleAuditAsync(Guid ruleId, CancellationToken ct) =>
        db.DebtCollectorRuleAuditEntries.AsNoTracking().Where(x => x.RuleId == ruleId)
            .OrderByDescending(x => x.ChangedAtUtc).ToListAsync(ct);

    // ---- assignments ----
    public Task<List<DebtCollectorAssignment>> GetActiveAssignmentsAsync(Guid lineOfBusinessId, Guid? branchId, CancellationToken ct)
    {
        var q = db.DebtCollectorAssignments
            .Where(x => x.Status == AssignmentStatus.Active && x.LineOfBusinessId == lineOfBusinessId);
        if (branchId is { } b) q = q.Where(x => x.BranchId == b);
        return q.ToListAsync(ct);
    }

    public async Task<Dictionary<Guid, int>> GetActiveLoadByCollectorAsync(CancellationToken ct) =>
        await db.DebtCollectorAssignments.AsNoTracking()
            .Where(x => x.Status == AssignmentStatus.Active)
            .GroupBy(x => x.DebtCollectorId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public async Task<(List<DebtCollectorAssignment> Items, int Total)> SearchAssignmentsAsync(
        AssignmentFilter f, int page, int pageSize, CancellationToken ct)
    {
        var q = db.DebtCollectorAssignments.AsNoTracking().Where(x => x.Status == f.Status);
        if (f.DebtCollectorId is { } c) q = q.Where(x => x.DebtCollectorId == c);
        if (f.BranchId is { } b) q = q.Where(x => x.BranchId == b);
        if (f.LineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
        if (!string.IsNullOrWhiteSpace(f.DaySlabCode)) { var s = f.DaySlabCode.Trim(); q = q.Where(x => x.DaySlabCode == s); }
        if (f.Source is { } src) q = q.Where(x => x.Source == src);
        if (f.AccountId is { } a) q = q.Where(x => x.AccountId == a);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.OverdueDays).ThenBy(x => x.AccountId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<List<DebtCollectorAssignmentHistory>> GetHistoryAsync(Guid accountId, CancellationToken ct) =>
        db.DebtCollectorAssignmentHistory.AsNoTracking().Where(x => x.AccountId == accountId)
            .OrderByDescending(x => x.OccurredAtUtc).ToListAsync(ct);

    public Task<List<DebtCollectorAssignmentHistory>> GetRunExceptionsAsync(Guid runId, CancellationToken ct) =>
        db.DebtCollectorAssignmentHistory.AsNoTracking()
            .Where(x => x.RunId == runId && x.Action == AssignmentAction.Unassigned)
            .OrderBy(x => x.AccountId).Take(5000).ToListAsync(ct);

    public void AddAssignment(DebtCollectorAssignment assignment) => db.DebtCollectorAssignments.Add(assignment);
    public void AddHistory(DebtCollectorAssignmentHistory history) => db.DebtCollectorAssignmentHistory.Add(history);

    // ---- runs ----
    public Task<DebtCollectorAssignmentRun?> GetRunByKeyAsync(string idempotencyKey, CancellationToken ct) =>
        db.DebtCollectorAssignmentRuns.FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);

    public Task<DebtCollectorAssignmentRun?> GetRunAsync(Guid id, CancellationToken ct) =>
        db.DebtCollectorAssignmentRuns.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<(List<DebtCollectorAssignmentRun> Items, int Total)> SearchRunsAsync(
        Guid? lineOfBusinessId, int page, int pageSize, CancellationToken ct)
    {
        var q = db.DebtCollectorAssignmentRuns.AsNoTracking().AsQueryable();
        if (lineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.StartedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public async Task<bool> TryAddRunAsync(DebtCollectorAssignmentRun run, CancellationToken ct)
    {
        db.DebtCollectorAssignmentRuns.Add(run);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.Entry(run).State = EntityState.Detached;   // lost the race on the unique key
            return false;
        }
    }

    public async Task MarkRunFailedAsync(Guid runId, string reason, CancellationToken ct)
    {
        db.ChangeTracker.Clear();   // drop the rolled-back work
        var run = await db.DebtCollectorAssignmentRuns.FirstOrDefaultAsync(x => x.Id == runId, ct);
        if (run is null) return;
        run.Status = AssignmentRunStatus.Failed;
        run.FailureReason = reason.Length > 300 ? reason[..300] : reason;
        run.CompletedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<IDebtCollectionTransaction> BeginTransactionAsync(CancellationToken ct) =>
        new EfTransaction(await db.Database.BeginTransactionAsync(ct));

    private sealed class EfTransaction(IDbContextTransaction inner) : IDebtCollectionTransaction
    {
        public Task CommitAsync(CancellationToken ct) => inner.CommitAsync(ct);
        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
