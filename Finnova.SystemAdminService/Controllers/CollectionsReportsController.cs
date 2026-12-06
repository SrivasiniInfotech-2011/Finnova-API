using System.Security.Claims;
using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Contracts.Common;
using Finnova.Service.Authorization;
using Finnova.Service.CollectionsReports.Commands;
using Finnova.Service.CollectionsReports.Queries;
using Finnova.Service.CollectionsReports.Schedules;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.SystemAdminService.Controllers;

/// <summary>Collections reports, cheque returns, overdue snapshots, and report schedules (FINNOVA-73).</summary>
[ApiController]
[Route("api/collections-reports")]
public class CollectionsReportsController(IMediator mediator) : ControllerBase
{
    // ---- references and catalogue ----
    [HttpGet("references")]
    [Authorize(Policy = ProgramAccessPolicyNames.CollectionsReportQuery)]
    public async Task<ActionResult<ReportReferencesResponse>> GetReferences() => Ok(await mediator.Send(new GetReportReferencesQuery()));

    [HttpGet("catalog")]
    [Authorize(Policy = ProgramAccessPolicyNames.CollectionsReportQuery)]
    public async Task<ActionResult<IReadOnlyList<ReportCatalogItem>>> GetCatalog() => Ok(await mediator.Send(new GetReportCatalogQuery()));

    // ---- reports ----
    [HttpGet("reports/{key}")]
    [Authorize(Policy = ProgramAccessPolicyNames.CollectionsReportQuery)]
    public async Task<ActionResult<ReportTable>> GetReport(
        string key, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] DateOnly? asOn,
        [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid? debtCollectorId,
        [FromQuery] string? groupBy)
        => Ok(await mediator.Send(new GetReportQuery(key,
            new ReportFilters(from, to, asOn, lineOfBusinessId, branchId, debtCollectorId, groupBy))));

    [HttpGet("reports/{key}/export")]
    [Authorize(Policy = ProgramAccessPolicyNames.CollectionsReportQuery)]
    public async Task<IActionResult> Export(
        string key, [FromQuery] string format, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] DateOnly? asOn,
        [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid? debtCollectorId,
        [FromQuery] string? groupBy)
    {
        var file = await mediator.Send(new ExportReportQuery(key,
            new ReportFilters(from, to, asOn, lineOfBusinessId, branchId, debtCollectorId, groupBy), format));
        return File(file.Content, file.ContentType, file.FileName);
    }

    // ---- cheque returns and snapshots ----
    [HttpPost("cheque-returns")]
    [Authorize(Policy = ProgramAccessPolicyNames.ChequeReturnEntryAdd)]
    public async Task<ActionResult<ChequeReturnResponse>> RecordChequeReturn([FromBody] RecordChequeReturnRequest r)
        => Ok(await mediator.Send(new RecordChequeReturnCommand(r.ReceiptId, r.ReturnDate, r.ReasonCode, r.Remarks, GetActor())));

    [HttpPost("snapshots/build")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleAdd)]
    public async Task<ActionResult<SnapshotBuildResponse>> BuildSnapshot([FromBody] BuildSnapshotRequest r)
        => Ok(await mediator.Send(new BuildSnapshotCommand(r.LineOfBusinessId, r.PeriodYear, r.PeriodMonth, GetActor())));

    // ---- schedules ----
    [HttpGet("schedules")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleQuery)]
    public async Task<ActionResult<PaginatedResponse<ReportScheduleResponse>>> GetSchedules(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new GetReportSchedulesQuery(page, pageSize)));

    [HttpGet("schedules/{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleQuery)]
    public async Task<ActionResult<ReportScheduleResponse>> GetSchedule(Guid id) => Ok(await mediator.Send(new GetReportScheduleQuery(id)));

    [HttpGet("schedules/{id:guid}/runs")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleQuery)]
    public async Task<ActionResult<PaginatedResponse<ReportScheduleRunResponse>>> GetScheduleRuns(
        Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new GetReportScheduleRunsQuery(id, page, pageSize)));

    [HttpGet("schedules/{id:guid}/runs/{runId:guid}/files/{format}")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleQuery)]
    public async Task<IActionResult> DownloadRunFile(Guid id, Guid runId, string format)
    {
        var file = await mediator.Send(new GetReportRunFileQuery(id, runId, format));
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost("schedules")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleAdd)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReportScheduleResponse>> CreateSchedule([FromBody] ReportScheduleRequest r)
    {
        var result = await mediator.Send(new CreateReportScheduleCommand(r, GetActor()));
        return CreatedAtAction(nameof(GetSchedule), new { id = result.Id }, result);
    }

    [HttpPut("schedules/{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleModify)]
    public async Task<ActionResult<ReportScheduleResponse>> UpdateSchedule(Guid id, [FromBody] ReportScheduleRequest r)
        => Ok(await mediator.Send(new UpdateReportScheduleCommand(id, r, GetActor())));

    [HttpPost("schedules/{id:guid}/activate")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleModify)]
    public async Task<ActionResult<ReportScheduleResponse>> Activate(Guid id)
        => Ok(await mediator.Send(new SetReportScheduleActiveCommand(id, true, GetActor())));

    [HttpPost("schedules/{id:guid}/deactivate")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleModify)]
    public async Task<ActionResult<ReportScheduleResponse>> Deactivate(Guid id)
        => Ok(await mediator.Send(new SetReportScheduleActiveCommand(id, false, GetActor())));

    [HttpPost("schedules/{id:guid}/run-now")]
    [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleModify)]
    public async Task<ActionResult<ReportScheduleRunResponse>> RunNow(Guid id)
        => Ok(await mediator.Send(new RunReportScheduleNowCommand(id, GetActor())));

    private string GetActor()
        => User.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? User.FindFirstValue("sub")
           ?? User.FindFirstValue(ClaimTypes.Name)
           ?? User.Identity?.Name
           ?? string.Empty;
}
