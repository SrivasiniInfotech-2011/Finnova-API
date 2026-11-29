using System.Text.RegularExpressions;
using Finnova.Models.Domain.Exceptions;

namespace Finnova.Service.ChallanRuleSet.Domain;

public static partial class DraweeBankKeyNormalizer
{
    public const string Others = "OTHERS";
    private const int MaxLength = 50;

    public static string Normalize(string? value)
    {
        var normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0)
            throw new ChallanRuleSetValidationException("Drawee Bank is required.");
        if (normalized.Length > MaxLength)
            throw new ChallanRuleSetValidationException("Drawee Bank must be at most 50 characters.");
        if (!KeyPattern().IsMatch(normalized))
            throw new ChallanRuleSetValidationException("Drawee Bank must contain only letters and digits.");
        return normalized;
    }

    public static bool IsOthers(string value) => Normalize(value) == Others;

    [GeneratedRegex("^[A-Z0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();
}