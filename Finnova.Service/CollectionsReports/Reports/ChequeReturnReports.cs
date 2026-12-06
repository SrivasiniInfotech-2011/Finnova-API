using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectionsReports.Reports;

internal static class ChequeReturnLoader
{
    public static async Task<IReadOnlyList<ChequeReturnEvent>> LoadAsync(
        ICollectionsReportRepository repository, CollectionsReportOptions options, ReportFilters f,
        DateOnly from, DateOnly to, bool firstTimeOnly, CancellationToken ct)
    {
        var events = await repository.SearchChequeReturnsAsync(
            from, to, f.LineOfBusinessId, f.BranchId, f.DebtCollectorId, firstTimeOnly, options.MaxReportRows + 1, ct);
        if (events.Count > options.MaxReportRows)
            throw new CollectionsReportValidationException(
                $"The report has more than {options.MaxReportRows:N0} rows. Narrow the date range or filters.");
        return events;
    }
}

/// <summary>R7.1: first-time cheque returns in a date range (default today).</summary>
public sealed class ChequeReturnDailyReport(ICollectionsReportRepository repository, IOptions<CollectionsReportOptions> options)
    : IReportDefinition
{
    public string Key => ReportKeys.ChequeReturnDaily;
    public string Name => "Cheque Return Report (Daily, First-time)";
    public string Description => "Cheques returned for the first time in the date range, with reason and Debt Collector.";
    public IReadOnlyList<string> Parameters => new[] { "from", "to", "lineOfBusinessId", "branchId", "debtCollectorId" };
    public bool UsesSnapshots => false;

    private static readonly IReadOnlyList<ReportColumn> Columns = new[]
    {
        new ReportColumn("returnDate", "Return Date", "date"),
        new ReportColumn("receipt", "Receipt No", "text"),
        new ReportColumn("account", "Account No", "text"),
        new ReportColumn("customer", "Customer", "text"),
        new ReportColumn("lob", "Line of Business", "text"),
        new ReportColumn("branch", "Branch", "text"),
        new ReportColumn("instrument", "Cheque No", "text"),
        new ReportColumn("instrumentDate", "Cheque Date", "date"),
        new ReportColumn("bank", "Drawee Bank", "text"),
        new ReportColumn("amount", "Amount (INR)", "amount"),
        new ReportColumn("reason", "Return Reason", "text"),
        new ReportColumn("collector", "Debt Collector", "text"),
    };

    public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
    {
        var (from, to) = ReportRules.Range(filters, today, required: false);
        var events = await ChequeReturnLoader.LoadAsync(repository, options.Value, filters, from, to, true, ct);
        var names = await repository.GetNamesAsync(ct);

        var rows = events
            .OrderBy(e => e.ReturnDate).ThenBy(e => ReportRules.Branch(names, e.BranchId), StringComparer.Ordinal)
            .ThenBy(e => e.ReceiptDocNo, StringComparer.Ordinal)
            .Select(e => new object?[]
            {
                e.ReturnDate, e.ReceiptDocNo, e.AccountNumber, e.CustomerName,
                ReportRules.Lob(names, e.LineOfBusinessId), ReportRules.Branch(names, e.BranchId),
                e.InstrumentNo, e.InstrumentDate, e.DraweeBankName, e.Amount,
                ChequeReturnReasons.Text(e.ReasonCode), ReportRules.Collector(names, e.DebtCollectorId)
            })
            .ToList();

        var parameters = new List<string> { $"From: {from:yyyy-MM-dd}", $"To: {to:yyyy-MM-dd}" };
        parameters.AddRange(ReportRules.FilterLines(filters, names));
        var notes = new List<string> { $"{rows.Count:N0} cheque(s) returned for the first time." };
        return ReportRules.Make(Key, Name, parameters, Columns, rows, ReportRules.Totals(Columns, rows, "Total"), notes);
    }
}

/// <summary>R7.2: every cheque return in a date range, in a Debt Collector-wise register.</summary>
public sealed class ChequeReturnDcWiseReport(ICollectionsReportRepository repository, IOptions<CollectionsReportOptions> options)
    : IReportDefinition
{
    public string Key => ReportKeys.ChequeReturnDcWise;
    public string Name => "Cheque Return Register (Debt Collector-wise)";
    public string Description => "All cheque returns in the date range, grouped by the Debt Collector of the account.";
    public IReadOnlyList<string> Parameters => new[] { "from", "to", "lineOfBusinessId", "branchId", "debtCollectorId" };
    public bool UsesSnapshots => false;

    private static readonly IReadOnlyList<ReportColumn> Columns = new[]
    {
        new ReportColumn("collector", "Debt Collector", "text"),
        new ReportColumn("returnDate", "Return Date", "date"),
        new ReportColumn("receipt", "Receipt No", "text"),
        new ReportColumn("account", "Account No", "text"),
        new ReportColumn("customer", "Customer", "text"),
        new ReportColumn("branch", "Branch", "text"),
        new ReportColumn("instrument", "Cheque No", "text"),
        new ReportColumn("bank", "Drawee Bank", "text"),
        new ReportColumn("amount", "Amount (INR)", "amount"),
        new ReportColumn("reason", "Return Reason", "text"),
        new ReportColumn("sequence", "Return #", "integer"),
        new ReportColumn("first", "First-time", "text"),
    };

    public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
    {
        var (from, to) = ReportRules.Range(filters, today, required: false);
        var events = await ChequeReturnLoader.LoadAsync(repository, options.Value, filters, from, to, false, ct);
        var names = await repository.GetNamesAsync(ct);

        var ordered = events
            .OrderBy(e => e.DebtCollectorId is null ? 1 : 0)
            .ThenBy(e => ReportRules.Collector(names, e.DebtCollectorId), StringComparer.Ordinal)
            .ThenBy(e => e.ReturnDate).ThenBy(e => e.ReceiptDocNo, StringComparer.Ordinal)
            .ToList();

        var rows = ordered.Select(e => new object?[]
        {
            ReportRules.Collector(names, e.DebtCollectorId), e.ReturnDate, e.ReceiptDocNo, e.AccountNumber, e.CustomerName,
            ReportRules.Branch(names, e.BranchId), e.InstrumentNo, e.DraweeBankName, e.Amount,
            ChequeReturnReasons.Text(e.ReasonCode), e.ReturnSequence, e.ReturnSequence == 1 ? "Yes" : "No"
        }).ToList();

        var parameters = new List<string> { $"From: {from:yyyy-MM-dd}", $"To: {to:yyyy-MM-dd}" };
        parameters.AddRange(ReportRules.FilterLines(filters, names));

        var perCollector = ordered.GroupBy(e => ReportRules.Collector(names, e.DebtCollectorId)).ToList();
        var notes = perCollector.Take(50)
            .Select(g => $"{g.Key}: {g.Count():N0} return(s), INR {g.Sum(x => x.Amount):N2}")
            .ToList();
        if (perCollector.Count > 50) notes.Add($"and {perCollector.Count - 50} more Debt Collector(s).");

        return ReportRules.Make(Key, Name, parameters, Columns, rows, ReportRules.Totals(Columns, rows, "Total"), notes);
    }
}
