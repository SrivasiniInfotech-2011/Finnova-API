using Finnova.Models.Contracts.ReceiptAuthorization;
using Finnova.Service.ReceiptAuthorization.Commands;
using Finnova.Service.ReceiptAuthorization.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Finnova.AccountsService.Controllers;

[ApiController]
[Route("api/receipts")]
public sealed class ReceiptAuthorizationController(IMediator mediator) : ControllerBase
{
    private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    private string CorrelationId => HttpContext.TraceIdentifier;

    [HttpGet("authorization/reviews"), Authorize(Policy = "ReceiptAuthorizationRead")]
    public async Task<IActionResult> Reviews([FromQuery] ReceiptAuthorizationReviewFilter filter, CancellationToken ct)
        => Ok(await mediator.Send(new GetReceiptAuthorizationReviewPageQuery(filter, ActorId), ct));

    [HttpGet("{receiptId:guid}/authorization-review"), Authorize(Policy = "ReceiptAuthorizationRead")]
    public async Task<IActionResult> Review(Guid receiptId, CancellationToken ct)
        => Ok(await mediator.Send(new GetReceiptAuthorizationReviewQuery(receiptId, ActorId), ct));

    [HttpPost("{receiptId:guid}/authorize"), Authorize(Policy = "ReceiptAuthorizationDecision")]
    public async Task<IActionResult> AuthorizeReceipt(Guid receiptId, [FromBody] AuthorizeReceiptRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new AuthorizeReceiptCommand(receiptId, request, ActorId, CorrelationId), ct));

    [HttpPost("{receiptId:guid}/reject"), Authorize(Policy = "ReceiptAuthorizationDecision")]
    public async Task<IActionResult> Reject(Guid receiptId, [FromBody] RejectReceiptRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new RejectReceiptCommand(receiptId, request, ActorId, CorrelationId), ct));

    [HttpGet("{receiptId:guid}/authorization-audit"), Authorize(Policy = "ReceiptAuthorizationRead")]
    public async Task<IActionResult> Audit(Guid receiptId, CancellationToken ct)
        => Ok(await mediator.Send(new GetReceiptAuthorizationAuditQuery(receiptId, ActorId), ct));

    [HttpGet("{receiptId:guid}/posting-status"), Authorize(Policy = "ReceiptAuthorizationRead")]
    public async Task<IActionResult> PostingStatus(Guid receiptId, CancellationToken ct)
        => Ok(await mediator.Send(new GetReceiptPostingStatusQuery(receiptId, ActorId), ct));

    [HttpGet("{receiptId:guid}/trace"), Authorize(Policy = "ReceiptAuthorizationRead")]
    public async Task<IActionResult> Trace(Guid receiptId, CancellationToken ct)
        => Ok(await mediator.Send(new GetReceiptTraceQuery(receiptId, ActorId), ct));

    [HttpGet("{receiptId:guid}/print-eligibility"), Authorize(Policy = "ReceiptPrint")]
    public async Task<IActionResult> PrintEligibility(Guid receiptId, CancellationToken ct)
        => Ok(await mediator.Send(new GetReceiptPrintEligibilityQuery(receiptId, ActorId), ct));

    [HttpPost("/internal/receipts/{receiptId:guid}/posting-status"), Authorize(Policy = "ReceiptJveCallback")]
    public async Task<IActionResult> Reconcile(Guid receiptId, [FromBody] ReceiptPostingStatusCallback callback, CancellationToken ct)
    {
        if (receiptId != callback.ReceiptId) return Conflict();
        return Ok(await mediator.Send(new ReconcileReceiptPostingStatusCommand(receiptId, new ReceiptAuthorizationPostStatusRequest(callback), ActorId, CorrelationId), ct));
    }
}