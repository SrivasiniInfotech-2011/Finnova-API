using System.Security.Claims;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollectorMaster;
using Finnova.Models.Domain.Enums;
using Finnova.Service.Authorization;
using Finnova.Service.CollectorMaster.Commands;
using Finnova.Service.CollectorMaster.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.SystemAdminService.Controllers;

/// <summary>Debt Collector Master (FRS Collections section 7).</summary>
[ApiController]
[Route("api/debt-collector-master")]
public class DebtCollectorMasterController(IMediator mediator) : ControllerBase
{
    [HttpGet("references")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterQuery)]
    public async Task<ActionResult<DebtCollectorMasterReferencesResponse>> GetReferences([FromQuery] Guid? lineOfBusinessId)
        => Ok(await mediator.Send(new GetDebtCollectorMasterReferencesQuery(lineOfBusinessId)));

    [HttpGet]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterQuery)]
    public async Task<ActionResult<PaginatedResponse<DebtCollectorResponse>>> GetPaged(
        [FromQuery] string? search, [FromQuery] DebtCollectorType? type, [FromQuery] Guid? entityId,
        [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] bool? isActive,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new GetDebtCollectorsPagedQuery(
            search, type, entityId, lineOfBusinessId, branchId, isActive, page, pageSize)));

    [HttpGet("{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterQuery)]
    public async Task<ActionResult<DebtCollectorResponse>> GetById(Guid id)
        => Ok(await mediator.Send(new GetDebtCollectorByIdQuery(id)));

    [HttpGet("{id:guid}/audit")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterQuery)]
    public async Task<ActionResult<List<DebtCollectorAuditResponse>>> GetAudit(Guid id)
        => Ok(await mediator.Send(new GetDebtCollectorAuditQuery(id)));

    [HttpPost]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterAdd)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DebtCollectorResponse>> Create([FromBody] CreateDebtCollectorRequest r)
    {
        var result = await mediator.Send(new CreateDebtCollectorCommand(
            r.Code ?? string.Empty, r.EntityId, r.CollectorType, r.UserAccountId, r.Name, r.Address,
            r.LineOfBusinessId, r.BranchId, r.NextLevelUserId, r.SuperLevelUserId, r.Targets ?? new(), GetActor()));
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterModify)]
    public async Task<ActionResult<DebtCollectorResponse>> Update(Guid id, [FromBody] UpdateDebtCollectorRequest r)
        => Ok(await mediator.Send(new UpdateDebtCollectorCommand(
            id, r.EntityId, r.UserAccountId, r.Name, r.Address, r.LineOfBusinessId, r.BranchId,
            r.NextLevelUserId, r.SuperLevelUserId, r.Targets ?? new(), GetActor())));

    [HttpPost("{id:guid}/activate")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterModify)]
    public async Task<ActionResult<DebtCollectorResponse>> Activate(Guid id)
        => Ok(await mediator.Send(new SetDebtCollectorActiveCommand(id, true, GetActor())));

    [HttpPost("{id:guid}/deactivate")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterModify)]
    public async Task<ActionResult<DebtCollectorResponse>> Deactivate(Guid id)
        => Ok(await mediator.Send(new SetDebtCollectorActiveCommand(id, false, GetActor())));

    private string GetActor()
        => User.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? User.FindFirstValue("sub")
           ?? User.FindFirstValue(ClaimTypes.Name)
           ?? User.Identity?.Name
           ?? string.Empty;
}
