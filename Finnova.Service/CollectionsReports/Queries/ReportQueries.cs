using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectionsReports.Export;
using Finnova.Service.CollectionsReports.Reports;
using Finnova.Service.DemandProcessing.Ports;
using MediatR;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectionsReports.Queries;

public sealed record GetReportCatalogQuery : IRequest<IReadOnlyList<ReportCatalogItem>>;

public class GetReportCatalogQueryHandler(IReportGenerator generator)
    : IRequestHandler<GetReportCatalogQuery, IReadOnlyList<ReportCatalogItem>>
{
    public Task<IReadOnlyList<ReportCatalogItem>> Handle(GetReportCatalogQuery request, CancellationToken ct) =>
        Task.FromResult(generator.Catalog());
}

public sealed record GetReportReferencesQuery : IRequest<ReportReferencesResponse>;

public class GetReportReferencesQueryHandler(
    ILineOfBusinessReferencePort lobPort, IBranchReferencePort branchPort, IDebtCollectionRepository collectors)
    : IRequestHandler<GetReportReferencesQuery, ReportReferencesResponse>
{
    public async Task<ReportReferencesResponse> Handle(GetReportReferencesQuery request, CancellationToken ct)
    {
        var lobs = await lobPort.GetActiveAsync(ct);
        var branches = await branchPort.GetActiveAsync(null, ct);
        var dcs = await collectors.GetActiveCollectorsAsync(ct);
        return new ReportReferencesResponse(
            lobs.Select(l => new ReferenceOption(l.Id, l.LobName, l.LobName)).ToList(),
            branches.Select(b => new ReferenceOption(b.Id, b.Code, b.Label)).ToList(),
            dcs.Select(c => new CollectorOption(c.Id, c.Code, c.Name)).ToList(),
            ChequeReturnReasons.All.Select(x => new TextOption(x.Key, x.Value)).ToList(),
            Enum.GetNames<ReportFrequency>(), Enum.GetNames<ReportDatePreset>(),
            new[] { "Excel", "Pdf", "Csv" }, ReportRules.GroupByOptions);
    }
}

/// <summary>Runs a report and returns at most PreviewRows rows (R1.3).</summary>
public sealed record GetReportQuery(string ReportKey, ReportFilters Filters) : IRequest<ReportTable>;

public class GetReportQueryHandler(IReportGenerator generator, IOptions<CollectionsReportOptions> options)
    : IRequestHandler<GetReportQuery, ReportTable>
{
    public async Task<ReportTable> Handle(GetReportQuery request, CancellationToken ct) =>
        ReportText.Preview(await generator.BuildAsync(request.ReportKey, request.Filters, ct), options.Value.PreviewRows);
}

public sealed record ExportReportQuery(string ReportKey, ReportFilters Filters, string Format) : IRequest<ReportFileResult>;

public class ExportReportQueryHandler(IReportGenerator generator, IReportExportService exporter, IClock clock)
    : IRequestHandler<ExportReportQuery, ReportFileResult>
{
    public async Task<ReportFileResult> Handle(ExportReportQuery request, CancellationToken ct)
    {
        var format = exporter.ParseFormat(request.Format);
        var table = await generator.BuildAsync(request.ReportKey, request.Filters, ct);
        return exporter.Export(table, format, ReportClock.Today(clock));
    }
}
