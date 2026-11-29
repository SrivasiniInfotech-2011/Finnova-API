using Finnova.Models.Domain.Entities;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;

namespace Finnova.Repository.Repositories;

public sealed class ChallanAuditRepository(FinnovaDbContext db) : IChallanAuditWriter
{
    public async Task AppendAsync(ChallanAuditEntry entry, CancellationToken ct)
    {
        await db.ChallanAuditEntries.AddAsync(entry, ct);
        await db.SaveChangesAsync(ct);
    }
}
