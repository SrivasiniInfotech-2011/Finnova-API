using System.Security.Claims;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DueTransfer;
using Finnova.Service.Authorization;
using Finnova.Service.DueTransfer.Commands;
using Finnova.Service.DueTransfer.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.SystemAdminService.Controllers;

/// <summary>Manual Bucket Classification and Dues Reassignment (FINNOVA-69).</summary>
[ApiController]
[Route("api/debt-collector-transfer")]
public class DebtCollectorTransferController(IMediator mediator) : ControllerBase
{
    [HttpGet("candidates")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferQuery)]
    public async Task<ActionResult<TransferCandidatesResponse>> GetCandidates(
        [FromQuery] Guid lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid debtCollectorId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
        => Ok(await mediator.Send(new GetTransferCandidatesQuery(lineOfBusinessId, branchId, debtCollectorId, page, pageSize)));

    [HttpGet("targets")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferQuery)]
    public async Task<ActionResult<List<TransferTargetOption>>> GetTargets(
        [FromQuery] Guid lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid? excludeDebtCollectorId)
        => Ok(await mediator.Send(new GetEligibleTargetsQuery(lineOfBusinessId, branchId, excludeDebtCollectorId)));

    /// <summary>Move dues. Repeating the same Idempotency-Key returns the stored transfer.</summary>
    [HttpPost("transfers")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferAdd)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TransferDetailResponse>> Move(
        [FromBody] MoveDuesRequest r, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
        => Ok(await mediator.Send(new MoveDuesCommand(
            r.LineOfBusinessId, r.BranchId, r.FromDebtCollectorId, r.ToDebtCollectorId, r.ToCategory,
            r.SelectAll, r.AccountIds, r.Remarks,
            string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            GetActor(), HttpContext.TraceIdentifier)));

    [HttpGet("transfers")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferQuery)]
    public async Task<ActionResult<PaginatedResponse<TransferResponse>>> GetTransfers(
        [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid? fromDebtCollectorId,
        [FromQuery] Guid? toDebtCollectorId, [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new GetTransfersPagedQuery(
            lineOfBusinessId, branchId, fromDebtCollectorId, toDebtCollectorId, fromDate, toDate, page, pageSize)));

    [HttpGet("transfers/{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferQuery)]
    public async Task<ActionResult<TransferDetailResponse>> GetTransfer(Guid id)
        => Ok(await mediator.Send(new GetTransferByIdQuery(id)));

    private string GetActor()
        => User.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? User.FindFirstValue("sub")
           ?? User.FindFirstValue(ClaimTypes.Name)
           ?? User.Identity?.Name
           ?? string.Empty;
}
