using Finnova.Models.Domain.ValueObjects;
using Xunit;

namespace Finnova.Tests.Unit;

public class LocationRegionMapTests
{
    private static readonly Guid North = Guid.NewGuid(), Delhi = Guid.NewGuid(), City = Guid.NewGuid(),
        Zone = Guid.NewGuid(), BranchA = Guid.NewGuid(), South = Guid.NewGuid(), BranchB = Guid.NewGuid();

    private static List<LocationNode> Tree() => new()
    {
        new(North, null, 1, true), new(Delhi, North, 2, true), new(City, Delhi, 3, true),
        new(Zone, City, 4, true), new(BranchA, Zone, 5, true),
        new(South, null, 1, true), new(BranchB, South, 5, true),      // a branch directly under a region is also found
    };

    [Fact]
    public void Branch_MapsToItsRegionAncestor()
    {
        var map = LocationRegionMap.BranchToRegion(Tree(), regionLevel: 1);
        Assert.Equal(North, map[BranchA]);
        Assert.Equal(South, map[BranchB]);
    }

    [Fact]
    public void OtherRegionLevel_IsHonoured()
    {
        var map = LocationRegionMap.BranchToRegion(Tree(), regionLevel: 2);
        Assert.Equal(Delhi, map[BranchA]);
        Assert.False(map.ContainsKey(BranchB));      // no level-2 ancestor
    }

    [Fact]
    public void BrokenParentLink_IsSkippedWithoutError()
    {
        var nodes = new List<LocationNode> { new(BranchA, Guid.NewGuid(), 5, true) };
        Assert.Empty(LocationRegionMap.BranchToRegion(nodes, 1));
    }
}
