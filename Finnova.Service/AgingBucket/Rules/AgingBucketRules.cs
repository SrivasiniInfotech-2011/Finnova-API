using System.Text.RegularExpressions;
using Finnova.Models.Contracts.AgingBucket;
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.AgingBucket.Rules;

/// <summary>Pure validation of a day-slab and value-slab set (FINNOVA-68 R2, R3).</summary>
public static class AgingBucketRules
{
    public const int MaxDay = 999;
    public const int MaxDescriptionLength = 50;

    /// <summary>Returns an error message, or null when the scope fits the mode (FRS 5.4.1/5.4.2).</summary>
    public static string? ValidateScope(BucketScopeMode mode, Guid? lob, Guid? branch) => mode switch
    {
        BucketScopeMode.Company when lob is not null || branch is not null =>
            "Aging bucket scope mode is Company: leave Line of Business and Branch blank.",
        BucketScopeMode.Lob when lob is null || branch is not null =>
            "Aging bucket scope mode is Lob: select a Line of Business and leave Branch blank.",
        BucketScopeMode.Branch when branch is null || lob is not null =>
            "Aging bucket scope mode is Branch: select a Branch and leave Line of Business blank.",
        BucketScopeMode.LobBranch when lob is null || branch is null =>
            "Aging bucket scope mode is LobBranch: select both a Line of Business and a Branch.",
        _ => null,
    };

    public static readonly ValueSeverity[] SeverityOrder =
        { ValueSeverity.Low, ValueSeverity.Medium, ValueSeverity.High, ValueSeverity.VeryHigh };

    private static readonly Regex CodePattern = new("^[A-Z0-9_]{1,20}$", RegexOptions.Compiled);

    public static List<string> Validate(
        IReadOnlyList<AgingDaySlabDto> days, IReadOnlyList<AgingValueSlabDto> values)
    {
        var errors = new List<string>();
        ValidateDays(days, errors);
        ValidateValues(values, errors);
        return errors;
    }

    public static string SeverityLabel(ValueSeverity s) => s == ValueSeverity.VeryHigh ? "Very High" : s.ToString();

    private static void ValidateDays(IReadOnlyList<AgingDaySlabDto> days, List<string> errors)
    {
        if (days.Count == 0)
        {
            errors.Add("At least one day slab is required.");
            return;
        }

        foreach (var d in days)
        {
            if (string.IsNullOrWhiteSpace(d.Code) || !CodePattern.IsMatch(d.Code.Trim()))
                errors.Add($"Day slab code '{d.Code}' must be 1-20 characters of A-Z, 0-9 or underscore.");
            if (string.IsNullOrWhiteSpace(d.Description))
                errors.Add($"Day slab '{d.Code}' requires a description.");
            else if (d.Description.Trim().Length > MaxDescriptionLength)
                errors.Add($"Day slab '{d.Code}' description must not exceed {MaxDescriptionLength} characters.");
            if (!Enum.IsDefined(d.Category))
                errors.Add($"Day slab '{d.Code}' has an invalid category.");
            if (d.FromDay < 0 || d.FromDay > MaxDay || d.ToDay < 0 || d.ToDay > MaxDay)
                errors.Add($"Day slab '{d.Code}' must be between 0 and {MaxDay} days.");
            else if (d.ToDay < d.FromDay)
                errors.Add($"Day slab '{d.Code}': To Day must not be less than From Day.");
        }

        foreach (var dup in days.GroupBy(d => d.Code?.Trim(), StringComparer.Ordinal)
                     .Where(g => g.Count() > 1).Select(g => g.Key))
            errors.Add($"Day slab code '{dup}' is used more than once.");

        var ordered = days.OrderBy(d => d.FromDay).ThenBy(d => d.ToDay).ToList();
        if (ordered[0].FromDay != 0)
            errors.Add("The first day slab must start at day 0.");

        for (var i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1];
            var cur = ordered[i];
            if (cur.FromDay <= prev.ToDay)
                errors.Add($"Day range overlaps with existing slab ({prev.FromDay}-{prev.ToDay})");
            else if (cur.FromDay != prev.ToDay + 1)
                errors.Add($"Day range leaves a gap after slab ({prev.FromDay}-{prev.ToDay}); the next slab must start at {prev.ToDay + 1}.");
        }
    }

    private static void ValidateValues(IReadOnlyList<AgingValueSlabDto> values, List<string> errors)
    {
        if (values.Count != 4 || !values.Select(v => v.Severity).SequenceEqual(SeverityOrder))
        {
            errors.Add("Value Slabs must contain exactly 4 rows: Low, Medium, High, Very High");
            return;
        }

        if (values[0].FromValue != 0)
            errors.Add("The Low value slab must start at 0.");

        for (var i = 0; i < 4; i++)
        {
            var v = values[i];
            var label = SeverityLabel(v.Severity);
            if (v.FromValue < 0)
                errors.Add($"{label} value slab: From Value must not be negative.");

            if (i < 3)
            {
                if (v.ToValue is null)
                    errors.Add($"{label} value slab requires a To Value.");
                else if (v.ToValue < v.FromValue)
                    errors.Add($"{label} value slab: To Value must not be less than From Value.");
                else if (values[i + 1].FromValue != v.ToValue + 1)
                    errors.Add($"{SeverityLabel(values[i + 1].Severity)} value slab must start at {v.ToValue + 1}.");
            }
            else if (v.ToValue is not null)
            {
                errors.Add("The Very High value slab must not have a To Value.");
            }
        }
    }
}
