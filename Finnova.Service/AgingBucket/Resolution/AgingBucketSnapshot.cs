using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.AgingBucket.Resolution;

public sealed record AgingClassification(
    string DaySlabCode, int FromDay, int ToDay, BucketCategory Category,
    ValueSeverity Severity, int ConfigVersion);

/// <summary>
/// Read-only, in-memory view of one aging bucket version. Pure: no I/O. Consumed by the Debt
/// Collector auto-assignment engine and (later) reporting and provisioning.
/// </summary>
public sealed class AgingBucketSnapshot
{
    private readonly IReadOnlyList<AgingDaySlab> _days;
    private readonly IReadOnlyList<AgingValueSlab> _values;

    private AgingBucketSnapshot(int version, IReadOnlyList<AgingDaySlab> days, IReadOnlyList<AgingValueSlab> values)
    {
        Version = version;
        _days = days;
        _values = values;
    }

    public int Version { get; }

    public IReadOnlyCollection<string> DaySlabCodes => _days.Select(d => d.Code).ToList();

    public IReadOnlyDictionary<string, BucketCategory> CategoryByCode =>
        _days.ToDictionary(d => d.Code, d => d.Category, StringComparer.Ordinal);

    public static AgingBucketSnapshot From(AgingBucketConfig config) => new(
        config.VersionNumber,
        config.DaySlabs.OrderBy(d => d.FromDay).ToList(),
        config.ValueSlabs.OrderBy(v => v.Severity).ToList());

    /// <summary>Returns null when days are negative or no day slab exists.</summary>
    public AgingClassification? Classify(int overdueDays, decimal overdueAmount)
    {
        if (overdueDays < 0 || _days.Count == 0) return null;

        var slab = _days.FirstOrDefault(s => overdueDays >= s.FromDay && overdueDays <= s.ToDay)
                   ?? (overdueDays > _days[^1].ToDay ? _days[^1] : null);   // Assumption A4
        if (slab is null) return null;

        var whole = (long)Math.Floor(overdueAmount < 0 ? 0m : overdueAmount);
        var severity = _values.Count == 0
            ? ValueSeverity.Low
            : (_values.FirstOrDefault(v => whole >= v.FromValue && (v.ToValue is null || whole <= v.ToValue)) ?? _values[^1]).Severity;

        return new AgingClassification(slab.Code, slab.FromDay, slab.ToDay, slab.Category, severity, Version);
    }
}
