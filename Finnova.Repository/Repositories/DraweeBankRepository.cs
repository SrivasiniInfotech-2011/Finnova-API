using Microsoft.EntityFrameworkCore;
using Finnova.Models.Domain.Entities;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;

namespace Finnova.Repository.Repositories;

public class DraweeBankRepository : RepositoryBase<DraweeBank>, IDraweeBankRepository
{
    public DraweeBankRepository(FinnovaDbContext context) : base(context) { }

    public async Task<(List<DraweeBank> Items, int Total)> GetPagedAsync(
        string? searchTerm, int page, int pageSize, CancellationToken ct = default)
    {
        var query = DbSet
            .AsNoTracking()
            .Include(x => x.Branches)
            .Include(x => x.Restriction)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            // EF Core translates Contains to SQL LIKE; default CI collation => case-insensitive (R8.1).
            query = query.Where(x => x.BankCode.Contains(term) || x.BankName.Contains(term));
        }

        var total = await query.CountAsync(ct);                       // total before paging (R8.4)

        var items = await query
            .OrderBy(x => x.BankName).ThenBy(x => x.BankCode)         // deterministic order (R8.10)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<DraweeBank?> GetAggregateByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await DbSet
            .Include(x => x.Branches)
            .Include(x => x.Restriction)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public override async Task UpdateAsync(DraweeBank entity, CancellationToken cancellationToken = default)
    {
        // The update handler loads a tracked aggregate; Update() would mark new children as Modified.
        if (Context.Entry(entity).State == EntityState.Detached)
            DbSet.Update(entity);

        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> ExistsByBankCodeAsync(
        string bankCode, Guid? excludeId = null, CancellationToken ct = default)
    {
        var c = bankCode.Trim();
        return await DbSet.AsNoTracking().AnyAsync(
            x => x.BankCode == c && (excludeId == null || x.Id != excludeId), ct);   // CI via collation (R2.1)
    }
}
