namespace Finnova.Repository.Interfaces;

public sealed record RegionRef(Guid Id, string Code, string Name);

/// <summary>Region lookups over the Location Master tree.</summary>
public interface ILocationRegionPort
{
    Task<List<RegionRef>> GetRegionsAsync(CancellationToken ct);
    Task<bool> RegionExistsAsync(Guid id, CancellationToken ct);
    /// <summary>Branch id to Region id, for every active Branch that has a Region ancestor.</summary>
    Task<IReadOnlyDictionary<Guid, Guid>> GetBranchRegionMapAsync(CancellationToken ct);
}
