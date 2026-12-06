using System.Globalization;
using Finnova.Models.Contracts.CollectionsReports;

namespace Finnova.Service.CollectionsReports;

/// <summary>Text rules shared by the exporters (R10.5): formula guard and display formats.</summary>
public static class ReportText
{
    private static readonly CultureInfo EnIn = CreateEnIn();

    private static CultureInfo CreateEnIn()
    {
        try { return new CultureInfo("en-IN"); }
        catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }   // invariant-globalization hosts
    }

    /// <summary>Spreadsheet formula injection guard: a leading apostrophe neutralizes = + - @ tab and CR.</summary>
    public static string Safe(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
    }

    /// <summary>Human text for PDF cells (Indian digit grouping, dd-MMM-yyyy dates).</summary>
    public static string Display(object? value) => value switch
    {
        null => string.Empty,
        decimal d => d.ToString("#,##0.00", EnIn),
        int i => i.ToString("N0", EnIn),
        long l => l.ToString("N0", EnIn),
        DateOnly date => date.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
        DateTime dt => dt.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    /// <summary>CSV cell text: ISO dates, dot decimals, no grouping.</summary>
    public static string Csv(object? value) => value switch
    {
        null => string.Empty,
        decimal d => d.ToString("0.00", CultureInfo.InvariantCulture),
        int i => i.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime dt => dt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        string s => Safe(s),
        _ => Safe(Convert.ToString(value, CultureInfo.InvariantCulture))
    };

    public static ReportTable Preview(ReportTable table, int limit) =>
        table.Rows.Count <= limit
            ? table
            : table with { Rows = table.Rows.Take(limit).ToList(), Truncated = true };
}
