using Finnova.Models.Domain.Entities;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public sealed class ChallanRuleSetRepository(FinnovaDbContext db) : IChallanRuleSetRepository
{
    public async Task<(IReadOnlyList<ChallanRuleSet> Items, int Total)> GetPagedAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken ct)
    {
        var query = db.ChallanRuleSets.AsNoTracking().Include(x => x.DraweeBankRows).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.DepositBankCode.Contains(term) || x.DepositBankNameSnapshot.Contains(term) || x.DraweeBankRows.Any(r => r.DraweeBankKey.Contains(term)));
        }
        if (isActive.HasValue) query = query.Where(x => x.IsActive == isActive.Value);
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.LineOfBusinessId).ThenBy(x => x.BranchId).ThenBy(x => x.DepositBankCode).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<ChallanRuleSet?> GetDetailAsync(Guid id, CancellationToken ct) => db.ChallanRuleSets.Include(x => x.DraweeBankRows).SingleOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<ChallanRuleSet>> GetActiveForResolutionAsync(Guid lobId, Guid branchId, Guid depositBankAccountId, DateOnly date, CancellationToken ct)
        => await db.ChallanRuleSets.AsNoTracking().Include(x => x.DraweeBankRows)
            .Where(x => x.LineOfBusinessId == lobId && x.BranchId == branchId && x.DepositBankAccountId == depositBankAccountId && x.IsActive && x.EffectiveFrom <= date && (x.EffectiveTo == null || x.EffectiveTo >= date))
            .ToListAsync(ct);

    public async Task AcquireScopeAsync(Guid lobId, Guid branchId, CancellationToken cancellationToken)
    {
        if (!db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) ?? true)
            return;

        var resource = $"challan-rule-scope:{lobId:N}:{branchId:N}";
        var result = await db.Database.SqlQueryRaw<int>(
            "EXEC @result = sp_getapplock @Resource = {0}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000",
            resource).SingleAsync(cancellationToken);
        if (result < 0)
            throw new InvalidOperationException("The Challan Rule Set scope could not be locked.");
    }

    public Task<bool> ActiveSetExistsAsync(Guid lobId, Guid branchId, string code, Guid? excludingId, CancellationToken ct) => db.ChallanRuleSets.AnyAsync(x => x.IsActive && x.LineOfBusinessId == lobId && x.BranchId == branchId && x.DepositBankCode == code && (!excludingId.HasValue || x.Id != excludingId.Value), ct);
    public Task<bool> ActiveConcreteKeyExistsAsync(Guid lobId, Guid branchId, string key, Guid? excludingSetId, CancellationToken ct) => db.ChallanRuleSets.AnyAsync(x => x.IsActive && x.LineOfBusinessId == lobId && x.BranchId == branchId && (!excludingSetId.HasValue || x.Id != excludingSetId.Value) && x.DraweeBankRows.Any(r => r.IsActive && !r.IsOthers && r.DraweeBankKey == key), ct);
    public Task<bool> ActiveOthersExistsAsync(Guid lobId, Guid branchId, Guid? excludingSetId, CancellationToken ct) => db.ChallanRuleSets.AnyAsync(x => x.IsActive && x.LineOfBusinessId == lobId && x.BranchId == branchId && (!excludingSetId.HasValue || x.Id != excludingSetId.Value) && x.DraweeBankRows.Any(r => r.IsActive && r.IsOthers), ct);
    public async Task AddAsync(ChallanRuleSet set, CancellationToken ct) => await db.ChallanRuleSets.AddAsync(set, ct);
}
