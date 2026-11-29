using Finnova.Models.Domain.Entities;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public sealed class ChallanRuleSetAuditRepository(FinnovaDbContext db) : IChallanRuleSetAuditRepository
{
    public async Task<IReadOnlyList<ChallanRuleSetAuditEntry>> GetAsync(Guid setId, CancellationToken ct) => await db.ChallanRuleSetAuditEntries.AsNoTracking().Where(x => x.ChallanRuleSetId == setId).OrderByDescending(x => x.ChangedAtUtc).ThenByDescending(x => x.Id).ToListAsync(ct);
    public async Task AddAsync(ChallanRuleSetAuditEntry entry, CancellationToken ct) => await db.ChallanRuleSetAuditEntries.AddAsync(entry, ct);
}

public sealed class ChallanRuleSetIdempotencyRepository(FinnovaDbContext db) : IChallanRuleSetIdempotencyRepository
{
    public Task<ChallanRuleSetIdempotency?> FindAsync(string operation, string key, CancellationToken ct) => db.ChallanRuleSetIdempotencies.SingleOrDefaultAsync(x => x.Operation == operation && x.Key == key, ct);
    public async Task AddAsync(ChallanRuleSetIdempotency entry, CancellationToken ct) => await db.ChallanRuleSetIdempotencies.AddAsync(entry, ct);
}
