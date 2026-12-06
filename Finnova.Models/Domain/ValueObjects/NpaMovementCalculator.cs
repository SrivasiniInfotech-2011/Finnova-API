namespace Finnova.Models.Domain.ValueObjects;

/// <summary>One NPA account on one date. GroupKey is the Line of Business id.</summary>
public sealed record NpaPosition(Guid AccountId, Guid GroupKey, decimal Amount);

public sealed record NpaMovement(
    Guid GroupKey, decimal Opening, decimal Additions, decimal Increase, decimal Recoveries, decimal Exits, decimal Closing)
{
    /// <summary>Always zero: Opening + Additions + Increase - Recoveries - Exits - Closing.</summary>
    public decimal Difference => Opening + Additions + Increase - Recoveries - Exits - Closing;
}

/// <summary>Pure NPA movement (Assumption A14).</summary>
public static class NpaMovementCalculator
{
    public static IReadOnlyList<NpaMovement> Compute(IEnumerable<NpaPosition> opening, IEnumerable<NpaPosition> closing)
    {
        var open = ToMap(opening);
        var close = ToMap(closing);
        var lines = new Dictionary<Guid, decimal[]>();   // 0 opening, 1 additions, 2 increase, 3 recoveries, 4 exits, 5 closing

        void Add(Guid key, int index, decimal value)
        {
            if (!lines.TryGetValue(key, out var a)) lines[key] = a = new decimal[6];
            a[index] += value;
        }

        foreach (var (account, o) in open)
        {
            Add(o.Key, 0, o.Amount);
            if (close.TryGetValue(account, out var c))
            {
                if (c.Amount > o.Amount) Add(c.Key, 2, c.Amount - o.Amount);
                else if (c.Amount < o.Amount) Add(c.Key, 3, o.Amount - c.Amount);
                Add(c.Key, 5, c.Amount);
            }
            else
            {
                Add(o.Key, 4, o.Amount);
            }
        }
        foreach (var (account, c) in close)
        {
            if (open.ContainsKey(account)) continue;
            Add(c.Key, 1, c.Amount);
            Add(c.Key, 5, c.Amount);
        }

        return lines.OrderBy(x => x.Key)
            .Select(x => new NpaMovement(x.Key, x.Value[0], x.Value[1], x.Value[2], x.Value[3], x.Value[4], x.Value[5]))
            .ToList();
    }

    private static Dictionary<Guid, (Guid Key, decimal Amount)> ToMap(IEnumerable<NpaPosition> positions) =>
        positions.Where(p => p.Amount > 0)
            .GroupBy(p => p.AccountId)
            .ToDictionary(g => g.Key, g => (g.First().GroupKey, g.Sum(x => x.Amount)));
}
