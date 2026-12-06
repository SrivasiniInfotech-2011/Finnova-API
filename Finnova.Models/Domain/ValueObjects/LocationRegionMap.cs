namespace Finnova.Models.Domain.ValueObjects;

public sealed record LocationNode(Guid Id, Guid? ParentId, int Level, bool IsActive);

/// <summary>Pure: maps each Branch (a Location at the branch level) to its Region (the ancestor at the region level).</summary>
public static class LocationRegionMap
{
    public const int BranchLevel = 5;

    public static IReadOnlyDictionary<Guid, Guid> BranchToRegion(
        IReadOnlyList<LocationNode> nodes, int regionLevel, int branchLevel = BranchLevel)
    {
        var byId = nodes.ToDictionary(n => n.Id);
        var map = new Dictionary<Guid, Guid>();
        foreach (var branch in nodes.Where(n => n.Level == branchLevel))
        {
            var current = branch;
            for (var guard = 0; guard < 10 && current is not null; guard++)
            {
                if (current.Level == regionLevel) { map[branch.Id] = current.Id; break; }
                current = current.ParentId is { } p && byId.TryGetValue(p, out var parent) ? parent : null!;
            }
        }
        return map;
    }
}
