using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.AgingBucket.Resolution;

/// <summary>
/// Pure: picks the Current aging bucket snapshot that applies to an account's LOB and Branch.
/// Order: exact (LOB, Branch), then (any LOB, Branch), then (LOB, any Branch), then company level.
/// With one scope mode in force only one level holds data, so the order only matters during a change of mode.
/// </summary>
public sealed class AgingBucketResolver
{
    private readonly Dictionary<(Guid? Lob, Guid? Branch), AgingBucketSnapshot> _byScope;

    private AgingBucketResolver(Dictionary<(Guid? Lob, Guid? Branch), AgingBucketSnapshot> byScope) => _byScope = byScope;

    public static AgingBucketResolver From(IEnumerable<AgingBucketConfig> currentConfigs) =>
        new(currentConfigs.ToDictionary(c => (c.LineOfBusinessId, c.BranchId), AgingBucketSnapshot.From));

    /// <summary>A resolver with one company-level snapshot (tests and single-scope setups).</summary>
    public static AgingBucketResolver Single(AgingBucketSnapshot snapshot) =>
        new(new Dictionary<(Guid?, Guid?), AgingBucketSnapshot> { [(null, null)] = snapshot });

    public bool IsEmpty => _byScope.Count == 0;

    /// <summary>Highest version among the scopes (recorded on a run).</summary>
    public int MaxVersion => _byScope.Count == 0 ? 0 : _byScope.Values.Max(s => s.Version);

    /// <summary>Every day slab code in any Current scope.</summary>
    public IReadOnlySet<string> AllDaySlabCodes =>
        _byScope.Values.SelectMany(s => s.DaySlabCodes).ToHashSet(StringComparer.Ordinal);

    /// <summary>Day slab code to Category, across scopes (publish keeps a code's Category the same everywhere).</summary>
    public IReadOnlyDictionary<string, BucketCategory> CategoryByCode()
    {
        var map = new Dictionary<string, BucketCategory>(StringComparer.Ordinal);
        foreach (var s in _byScope.Values)
            foreach (var (code, category) in s.CategoryByCode)
                map.TryAdd(code, category);
        return map;
    }

    public AgingBucketSnapshot? Resolve(Guid lineOfBusinessId, Guid branchId)
    {
        if (_byScope.TryGetValue((lineOfBusinessId, branchId), out var s)) return s;
        if (_byScope.TryGetValue((null, branchId), out s)) return s;
        if (_byScope.TryGetValue((lineOfBusinessId, null), out s)) return s;
        return _byScope.TryGetValue((null, null), out s) ? s : null;
    }

    public AgingClassification? Classify(Guid lineOfBusinessId, Guid branchId, int overdueDays, decimal overdueAmount) =>
        Resolve(lineOfBusinessId, branchId)?.Classify(overdueDays, overdueAmount);
}
