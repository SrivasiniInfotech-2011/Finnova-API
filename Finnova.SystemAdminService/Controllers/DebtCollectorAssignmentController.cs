using System.Security.Claims;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Enums;
using Finnova.Service.Authorization;
using Finnova.Service.DebtCollection.Commands;
using Finnova.Service.DebtCollection.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.SystemAdminService.Controllers;

/// <summary>Debt Collector allocation rules, assignment runs, and assignments (Epic FINNOVA-29).</summary>
[ApiController]
[Route("api/debt-collector-assignment")]
public class DebtCollectorAssignmentController(IMediator mediator) : ControllerBase
{
    // ---- references ----
    [HttpGet("references")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleQuery)]
    public async Task<ActionResult<DebtCollectionReferencesResponse>> GetReferences([FromQuery] Guid? lineOfBusinessId)
        => Ok(await mediator.Send(new GetAllocationReferencesQuery(lineOfBusinessId)));

    // ---- rules ----
    [HttpGet("rules")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleQuery)]
    public async Task<ActionResult<PaginatedResponse<AllocationRuleResponse>>> GetRules(
        [FromQuery] Guid? debtCollectorId, [FromQuery] string? daySlabCode, [FromQuery] Guid? branchId,
        [FromQuery] Guid? lineOfBusinessId, [FromQuery] bool? isActive, [FromQuery] Guid? regionId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new GetRulesPagedQuery(
            debtCollectorId, daySlabCode, branchId, lineOfBusinessId, isActive, page, pageSize, regionId)));

    [HttpGet("rules/{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleQuery)]
    public async Task<ActionResult<AllocationRuleResponse>> GetRule(Guid id)
        => Ok(await mediator.Send(new GetAllocationRuleByIdQuery(id)));

    [HttpGet("rules/{id:guid}/audit")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleQuery)]
    public async Task<ActionResult<List<AllocationRuleAuditResponse>>> GetRuleAudit(Guid id)
        => Ok(await mediator.Send(new GetAllocationRuleAuditQuery(id)));

    [HttpPost("rules")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleAdd)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AllocationRuleResponse>> CreateRule([FromBody] CreateAllocationRuleRequest r)
    {
        var result = await mediator.Send(new CreateAllocationRuleCommand(
            r.Code, r.DebtCollectorId, r.DaySlabCode, r.Severity, r.LineOfBusinessId, r.BranchId,
            r.Priority, r.MaxActiveAccounts, r.IsActive, GetActor(), r.RegionId));
        return CreatedAtAction(nameof(GetRule), new { id = result.Id }, result);
    }

    [HttpPut("rules/{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleModify)]
    public async Task<ActionResult<AllocationRuleResponse>> UpdateRule(Guid id, [FromBody] UpdateAllocationRuleRequest r)
        => Ok(await mediator.Send(new UpdateAllocationRuleCommand(
            id, r.DebtCollectorId, r.DaySlabCode, r.Severity, r.LineOfBusinessId, r.BranchId,
            r.Priority, r.MaxActiveAccounts, r.IsActive, GetActor(), r.RegionId)));

    [HttpPost("rules/{id:guid}/activate")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleModify)]
    public async Task<ActionResult<AllocationRuleResponse>> Activate(Guid id)
        => Ok(await mediator.Send(new SetAllocationRuleActiveCommand(id, true, GetActor())));

    [HttpPost("rules/{id:guid}/deactivate")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleModify)]
    public async Task<ActionResult<AllocationRuleResponse>> Deactivate(Guid id)
        => Ok(await mediator.Send(new SetAllocationRuleActiveCommand(id, false, GetActor())));

    // ---- runs ----
    /// <summary>Start (or dry-run) an assignment run. Repeating the same Idempotency-Key returns the stored run.</summary>
    [HttpPost("runs")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentAdd)]
    public async Task<ActionResult<AssignmentRunResultResponse>> StartRun(
        [FromBody] StartAssignmentRunRequest r,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
        => Ok(await mediator.Send(new StartAssignmentRunCommand(
            r.LineOfBusinessId, r.PeriodYear, r.PeriodMonth, r.BranchId, r.DryRun,
            string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            AssignmentRunTrigger.Manual, GetActor(), HttpContext.TraceIdentifier)));

    [HttpGet("runs")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentQuery)]
    public async Task<ActionResult<PaginatedResponse<AssignmentRunResponse>>> GetRuns(
        [FromQuery] Guid? lineOfBusinessId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new SearchRunsQuery(lineOfBusinessId, page, pageSize)));

    [HttpGet("runs/{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentQuery)]
    public async Task<ActionResult<AssignmentRunDetailResponse>> GetRun(Guid id)
        => Ok(await mediator.Send(new GetRunDetailQuery(id)));

    // ---- assignments ----
    [HttpGet("assignments")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentQuery)]
    public async Task<ActionResult<PaginatedResponse<AssignmentResponse>>> GetAssignments(
        [FromQuery] Guid? debtCollectorId, [FromQuery] Guid? branchId, [FromQuery] Guid? lineOfBusinessId,
        [FromQuery] string? daySlabCode, [FromQuery] AssignmentStatus? status, [FromQuery] AssignmentSource? source,
        [FromQuery] Guid? accountId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new SearchAssignmentsQuery(
            debtCollectorId, branchId, lineOfBusinessId, daySlabCode, status, source, accountId, page, pageSize)));

    [HttpGet("assignments/history/{accountId:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentQuery)]
    public async Task<ActionResult<List<AssignmentHistoryResponse>>> GetHistory(Guid accountId)
        => Ok(await mediator.Send(new GetAssignmentHistoryQuery(accountId)));

    private string GetActor()
        => User.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? User.FindFirstValue("sub")
           ?? User.FindFirstValue(ClaimTypes.Name)
           ?? User.Identity?.Name
           ?? string.Empty;
}
