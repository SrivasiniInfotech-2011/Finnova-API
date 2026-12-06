namespace Finnova.Models.Domain.Enums;

/// <summary>Classification category of a day slab (FINNOVA-68).</summary>
public enum BucketCategory
{
    Dlinq = 0,   // Delinquent
    Legal = 1,   // Legal Action / Court Cases
    Repos = 2,   // Repossession
    Wrtoff = 3,  // Written Off
    Oth = 4      // Others
}

/// <summary>Severity of an overdue value slab. Exactly four rows exist per configuration.</summary>
public enum ValueSeverity
{
    Low = 0,
    Medium = 1,
    High = 2,
    VeryHigh = 3
}

/// <summary>
/// Scope style of aging bucket configurations (FRS 5.4.1/5.4.2). One mode applies to the whole
/// company: Company (LOB and Branch blank), Lob, Branch, or LobBranch.
/// </summary>
public enum BucketScopeMode
{
    Company = 0,
    Lob = 1,
    Branch = 2,
    LobBranch = 3
}
