namespace Finnova.Service.CollectorMaster.Rules;

/// <summary>Pure coverage rule: a blank collector LOB or Branch covers every account value (R2.4).</summary>
public static class DebtCollectorScope
{
    public static bool Covers(Guid? collectorLob, Guid? collectorBranch, Guid accountLob, Guid accountBranch) =>
        (collectorLob is null || collectorLob == accountLob)
        && (collectorBranch is null || collectorBranch == accountBranch);
}
