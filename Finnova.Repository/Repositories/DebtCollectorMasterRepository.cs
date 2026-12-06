using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public class DebtCollectorMasterRepository(FinnovaDbContext db) : IDebtCollectorMasterRepository
{
    public Task<DebtCollectorMaster?> GetAsync(Guid id, CancellationToken ct) =>
        db.DebtCollectorMasters.Include(x => x.Targets).FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<DebtCollectorMaster?> GetReadOnlyAsync(Guid id, CancellationToken ct) =>
        db.DebtCollectorMasters.AsNoTracking().Include(x => x.Targets).FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken ct)
    {
        var c = code.Trim();
        return db.DebtCollectorMasters.AsNoTracking().AnyAsync(x => x.Code == c && (excludeId == null || x.Id != excludeId), ct);
    }

    public Task<bool> UserIsCollectorAsync(Guid userId, Guid? excludeId, CancellationToken ct) =>
        db.DebtCollectorMasters.AsNoTracking().AnyAsync(x => x.UserAccountId == userId && (excludeId == null || x.Id != excludeId), ct);

    public async Task AddAsync(DebtCollectorMaster collector, CancellationToken ct)
    {
        db.DebtCollectorMasters.Add(collector);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task ReplaceTargetsAsync(DebtCollectorMaster collector, IEnumerable<DebtCollectorTarget> targets, CancellationToken ct)
    {
        db.DebtCollectorTargets.RemoveRange(collector.Targets);
        collector.Targets.Clear();
        foreach (var t in targets)
        {
            t.CollectorId = collector.Id;
            // Add through the DbSet: the Guid key is preset, so adding to the tracked collection alone
            // would make EF treat the row as an existing one (UPDATE instead of INSERT).
            db.DebtCollectorTargets.Add(t);   // EF fix-up adds it to collector.Targets
        }
        if (collector.Targets.Count == 0)
            foreach (var t in db.DebtCollectorTargets.Local.Where(x => x.CollectorId == collector.Id))
                collector.Targets.Add(t);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddAuditAsync(DebtCollectorAuditEntry entry, CancellationToken ct)
    {
        db.DebtCollectorAuditEntries.Add(entry);
        await db.SaveChangesAsync(ct);
    }

    public Task<List<DebtCollectorAuditEntry>> GetAuditAsync(Guid collectorId, CancellationToken ct) =>
        db.DebtCollectorAuditEntries.AsNoTracking().Where(x => x.CollectorId == collectorId)
            .OrderByDescending(x => x.ChangedAtUtc).ToListAsync(ct);

    public async Task<(List<DebtCollectorMaster> Items, int Total)> SearchAsync(
        DebtCollectorFilter f, int page, int pageSize, CancellationToken ct)
    {
        var q = db.DebtCollectorMasters.AsNoTracking().Include(x => x.Targets).AsQueryable();
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var term = f.Search.Trim();
            q = q.Where(x => x.Code.Contains(term) || x.Name.Contains(term));
        }
        if (f.Type is { } t) q = q.Where(x => x.CollectorType == t);
        if (f.EntityId is { } e) q = q.Where(x => x.EntityId == e);
        if (f.LineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
        if (f.BranchId is { } b) q = q.Where(x => x.BranchId == b);
        if (f.IsActive is { } a) q = q.Where(x => x.IsActive == a);

        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(x => x.Name).ThenBy(x => x.Code)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<EntityMaster?> GetEntityAsync(Guid id, CancellationToken ct) =>
        db.Entities.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.EntityType == EntityType.DebtCollector, ct);

    public async Task<Dictionary<Guid, EntityMaster>> GetEntitiesByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        return list.Count == 0 ? new() : await db.Entities.AsNoTracking().Where(x => list.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
    }

    public Task<List<EntityMaster>> GetActiveEntitiesAsync(CancellationToken ct) =>
        db.Entities.AsNoTracking().Where(x => x.EntityType == EntityType.DebtCollector && x.IsActive)
            .OrderBy(x => x.Name).ThenBy(x => x.Code).ToListAsync(ct);

    public Task<UserLookup?> GetUserAsync(Guid id, CancellationToken ct) =>
        db.Set<UserAccount>().AsNoTracking().Where(x => x.Id == id)
            .Select(x => new UserLookup(x.Id, x.UserCode, x.Name, x.IsActive)).FirstOrDefaultAsync(ct);

    public Task<List<UserLookup>> GetActiveUsersAsync(CancellationToken ct) =>
        db.Set<UserAccount>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new UserLookup(x.Id, x.UserCode, x.Name, x.IsActive)).ToListAsync(ct);
}
