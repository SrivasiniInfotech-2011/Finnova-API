using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public class AgingBucketRepository(FinnovaDbContext db) : IAgingBucketRepository
{
    private IQueryable<AgingBucketConfig> WithSlabs() =>
        db.AgingBucketConfigs.AsNoTracking().Include(x => x.DaySlabs).Include(x => x.ValueSlabs).AsSplitQuery();

    public Task<AgingBucketConfig?> GetCurrentAsync(Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct) =>
        WithSlabs().SingleOrDefaultAsync(x => x.IsCurrent
            && x.LineOfBusinessId == lineOfBusinessId && x.BranchId == branchId, ct);

    public Task<List<AgingBucketConfig>> GetAllCurrentAsync(CancellationToken ct) =>
        WithSlabs().Where(x => x.IsCurrent).ToListAsync(ct);

    public Task<AgingBucketConfig?> GetByVersionAsync(Guid? lineOfBusinessId, Guid? branchId, int versionNumber, CancellationToken ct) =>
        WithSlabs().SingleOrDefaultAsync(x => x.VersionNumber == versionNumber
            && x.LineOfBusinessId == lineOfBusinessId && x.BranchId == branchId, ct);

    public Task<List<AgingBucketConfig>> ListVersionsAsync(Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct) =>
        db.AgingBucketConfigs.AsNoTracking()
            .Include(x => x.DaySlabs)
            .Where(x => x.LineOfBusinessId == lineOfBusinessId && x.BranchId == branchId)
            .OrderByDescending(x => x.VersionNumber)
            .ToListAsync(ct);

    public async Task PublishAsync(AgingBucketConfig next, int? expectedCurrentVersion, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var current = await db.AgingBucketConfigs.SingleOrDefaultAsync(x => x.IsCurrent
            && x.LineOfBusinessId == next.LineOfBusinessId && x.BranchId == next.BranchId, ct);
        if (current?.VersionNumber != expectedCurrentVersion)
            throw new AgingBucketConcurrencyException();

        if (current is not null)
        {
            current.IsCurrent = false;
            await db.SaveChangesAsync(ct);   // demote first so the unique filtered index never sees two Current rows
        }

        next.VersionNumber = (current?.VersionNumber ?? 0) + 1;
        next.IsCurrent = true;
        db.AgingBucketConfigs.Add(next);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new AgingBucketConcurrencyException();   // lost a race on VersionNumber / IsCurrent
        }

        await tx.CommitAsync(ct);
    }
}
