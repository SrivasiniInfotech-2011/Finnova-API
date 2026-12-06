namespace Finnova.Models.Domain.ValueObjects;

/// <summary>Fixed English reason list (Assumption A11). Code to display text.</summary>
public static class ChequeReturnReasons
{
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["FUNDS_INSUFFICIENT"] = "Funds insufficient",
        ["ACCOUNT_CLOSED"] = "Account closed",
        ["PAYMENT_STOPPED"] = "Payment stopped by drawer",
        ["SIGNATURE_MISMATCH"] = "Signature mismatch",
        ["ACCOUNT_BLOCKED"] = "Account blocked",
        ["EXCEEDS_ARRANGEMENT"] = "Exceeds arrangement",
        ["STALE_OR_POST_DATED"] = "Stale or post-dated",
        ["OTHER"] = "Other",
    };

    public static string Text(string code) => All.TryGetValue(code, out var text) ? text : code;
}
