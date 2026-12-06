using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectionsReports.Ports;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectionsReports.Reports;

/// <summary>R8: Opening Gross NPA, Additions, Increase, Recoveries, Exits, Closing Gross and Net NPA per Line of Business.</summary>
public sealed class NpaMovementReport(
    ICollectionsReportRepository repository, IProvisionAmountSource provision, IOptions<CollectionsReportOptions> options)
    : IReportDefinition
{
    public string Key => ReportKeys.NpaMovement;
    public string Name => "NPA Movement Summary";
    public string Description => "Opening Gross NPA, additions, increase, recoveries, exits, closing Gross NPA, provision and closing Net NPA per Line of Business.";
    public IReadOnlyList<string> Parameters => new[] { "from", "to", "lineOfBusinessId", "branchId" };
    public bool UsesSnapshots => true;

    private static readonly IReadOnlyList<ReportColumn> Columns = new[]
    {
        new ReportColumn("lob", "Line of Business", "text"),
        new ReportColumn("opening", "Opening Gross NPA (INR)", "amount"),
        new ReportColumn("additions", "Additions (INR)", "amount"),
        new ReportColumn("increase", "Increase in Existing NPA (INR)", "amount"),
        new ReportColumn("recoveries", "Recoveries - Part (INR)", "amount"),
        new ReportColumn("exits", "Exits - Upgrade / Closure (INR)", "amount"),
        new ReportColumn("closing", "Closing Gross NPA (INR)", "amount"),
        new ReportColumn("provision", "Provision (INR)", "amount"),
        new ReportColumn("net", "Closing Net NPA (INR)", "amount"),
    };

    public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
    {
        var threshold = options.Value.NpaThresholdDays;
        var (from, to) = ReportRules.Range(filters, today, required: true, clampToToday: true);
        var opening = await PositionsAsync(from.AddDays(-1), filters, threshold, ct);
        var closing = await PositionsAsync(to, filters, threshold, ct);
        var movement = NpaMovementCalculator.Compute(opening, closing);
        var provisions = await provision.GetByLineOfBusinessAsync(closing, to, ct);
        var names = await repository.GetNamesAsync(ct);

        var rows = movement
            .Select(m =>
            {
                var p = provisions.GetValueOrDefault(m.GroupKey);
                return new object?[]
                {
                    ReportRules.Lob(names, m.GroupKey), m.Opening, m.Additions, m.Increase, m.Recoveries, m.Exits,
                    m.Closing, p, m.Closing - p
                };
            })
            .OrderBy(r => (string)r[0]!, StringComparer.Ordinal)
            .ToList();

        var parameters = new List<string>
        {
            $"From: {from:yyyy-MM-dd}", $"To: {to:yyyy-MM-dd}",
            $"NPA rule: days past due above {threshold}"
        };
        parameters.AddRange(ReportRules.FilterLines(filters, names));

        var notes = new List<string>
        {
            $"An account is NPA when its days past due on the date are above {threshold}. Opening is the position at the end of {from.AddDays(-1):yyyy-MM-dd}; Closing is the position on {to:yyyy-MM-dd}.",
            "Gross NPA is the overdue amount (Arrears) of the NPA accounts, not the total outstanding.",
            "Opening + Additions + Increase - Recoveries - Exits = Closing Gross NPA.",
        };
        if (!provision.IsConfigured)
            notes.Add("Provision parameters are not configured; Closing Net NPA equals Closing Gross NPA.");

        return ReportRules.Make(Key, Name, parameters, Columns, rows, ReportRules.Totals(Columns, rows, "Total"), notes);
    }

    private async Task<List<NpaPosition>> PositionsAsync(DateOnly date, ReportFilters f, int threshold, CancellationToken ct)
    {
        var snapshots = await repository.GetSnapshotsInEffectAsync(date, f.LineOfBusinessId, ct);
        var rows = await repository.ReadRowsAsync(snapshots.Select(s => s.Id).ToList(), f.BranchId, ct);
        return rows
            .Where(r => r.OverdueAmount > 0 && date.DayNumber - r.OverdueSince.DayNumber > threshold)
            .Select(r => new NpaPosition(r.AccountId, r.LineOfBusinessId, r.OverdueAmount))
            .ToList();
    }
}
