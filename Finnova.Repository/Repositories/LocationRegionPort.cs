using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public sealed class LocationRegionPort(FinnovaDbContext db, int regionLevel) : ILocationRegionPort
{
    public Task<List<RegionRef>> GetRegionsAsync(CancellationToken ct) =>
        db.Locations.AsNoTracking().Where(x => x.IsActive && x.Level == regionLevel)
            .OrderBy(x => x.Name).Select(x => new RegionRef(x.Id, x.Code, x.Name)).ToListAsync(ct);

    public Task<bool> RegionExistsAsync(Guid id, CancellationToken ct) =>
        db.Locations.AsNoTracking().AnyAsync(x => x.Id == id && x.IsActive && x.Level == regionLevel, ct);

    public async Task<IReadOnlyDictionary<Guid, Guid>> GetBranchRegionMapAsync(CancellationToken ct)
    {
        // The Location tree is small (thousands of rows at most): one read, then walk in memory.
        var nodes = await db.Locations.AsNoTracking()
            .Select(x => new LocationNode(x.Id, x.ParentId, x.Level, x.IsActive)).ToListAsync(ct);
        return LocationRegionMap.BranchToRegion(nodes.Where(n => n.IsActive).ToList(), regionLevel);
    }
}
