using System.Text.RegularExpressions;
using Finnova.Models.Contracts.DebtCollectorMaster;
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.CollectorMaster.Rules;

/// <summary>Pure validation for the Debt Collector Master (requirements R1 to R3).</summary>
public static class DebtCollectorMasterRules
{
    private static readonly Regex CodePattern = new("^[A-Z0-9_-]{1,10}$", RegexOptions.Compiled);

    public const string PeriodMessage =
        "Period must be in YYYYMM format (monthly). Yearly or quarterly entry is not allowed.";

    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    public static bool IsValidCode(string code) => CodePattern.IsMatch(NormalizeCode(code));

    /// <summary>Returns an error message, or null when the scope fits the mode (R2.1).</summary>
    public static string? ValidateScope(DebtCollectorScopeMode mode, Guid? lob, Guid? branch) => mode switch
    {
        DebtCollectorScopeMode.Company when lob is not null || branch is not null =>
            "Scope mode is Company: leave Line of Business and Branch blank.",
        DebtCollectorScopeMode.Lob when lob is null || branch is not null =>
            "Scope mode is Lob: select a Line of Business and leave Branch blank.",
        DebtCollectorScopeMode.Branch when branch is null || lob is not null =>
            "Scope mode is Branch: select a Branch and leave Line of Business blank.",
        DebtCollectorScopeMode.LobBranch when lob is null || branch is null =>
            "Scope mode is LobBranch: select both a Line of Business and a Branch.",
        _ => null,
    };

    public static bool IsValidPeriod(int period)
    {
        var year = period / 100;
        var month = period % 100;
        return period >= 200001 && period <= 210012 && year is >= 2000 and <= 2100 && month is >= 1 and <= 12;
    }

    public static List<string> ValidateTargets(IReadOnlyList<DebtCollectorTargetDto> rows, Guid? collectorLob)
    {
        var errors = new List<string>();
        foreach (var r in rows)
        {
            if (!IsValidPeriod(r.Period)) errors.Add(PeriodMessage);
            if (r.TargetAmount < 0) errors.Add($"Target amount for period {r.Period} must be 0 or more.");
            if (r.CommissionPercent is < 0 or > 100) errors.Add($"Commission % for period {r.Period} must be from 0 to 100.");
            if (r.SpecialCommissionPercent is < 0 or > 100) errors.Add($"Special commission % for period {r.Period} must be from 0 to 100.");
            if (collectorLob is { } lob && r.LineOfBusinessId is { } rowLob && rowLob != lob)
                errors.Add($"Target row for period {r.Period} must use the collector's Line of Business or none.");
        }
        foreach (var dup in rows.GroupBy(r => (r.LineOfBusinessId, r.Period)).Where(g => g.Count() > 1))
            errors.Add($"Period {dup.Key.Period} is entered more than once for the same Line of Business.");
        return errors.Distinct().ToList();
    }
}
