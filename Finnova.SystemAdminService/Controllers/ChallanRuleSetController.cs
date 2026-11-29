using System.Security.Claims;
using Finnova.Models.Contracts.ChallanRuleSets;
using Finnova.Service.ChallanRuleSet.Adapters;
using Finnova.Service.ChallanRuleSet.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.SystemAdminService.Controllers;

[ApiController]
[Route("api/challan-rule-sets")]
[Authorize(Policy = "SystemAdmin")]
public sealed class ChallanRuleSetController(IMediator mediator, IChallanRuleSetLookupService lookups) : ControllerBase
{
    [HttpGet]
    public Task<PagedChallanRuleSetResponse> List([FromQuery] string? search, [FromQuery] bool? isActive, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) => mediator.Send(new GetChallanRuleSetsQuery(search, isActive, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<ChallanRuleSetResponse> Get(Guid id, CancellationToken ct) => mediator.Send(new GetChallanRuleSetQuery(id), ct);
    [HttpPost]
    public Task<ChallanRuleSetResponse> Create(CreateChallanRuleSetRequest request, CancellationToken ct) => mediator.Send(new CreateChallanRuleSetCommand(request, ActorId()), ct);
    [HttpPut("{id:guid}")]
    public Task<ChallanRuleSetResponse> Update(Guid id, UpdateChallanRuleSetRequest request, CancellationToken ct) => mediator.Send(new UpdateChallanRuleSetCommand(id, request, ActorId()), ct);
    [HttpPost("{id:guid}/activate")]
    public Task<ChallanRuleSetResponse> Activate(Guid id, SetChallanRuleSetActiveRequest request, CancellationToken ct) => mediator.Send(new ActivateChallanRuleSetCommand(id, request, ActorId()), ct);
    [HttpPost("{id:guid}/inactivate")]
    public Task<ChallanRuleSetResponse> Inactivate(Guid id, SetChallanRuleSetActiveRequest request, CancellationToken ct) => mediator.Send(new InactivateChallanRuleSetCommand(id, request, ActorId()), ct);
    [HttpGet("{id:guid}/audit")]
    public Task<IReadOnlyList<ChallanRuleSetAuditResponse>> Audit(Guid id, CancellationToken ct) => mediator.Send(new GetChallanRuleSetAuditQuery(id), ct);
    [HttpGet("lookups/line-of-businesses")]
    public Task<IReadOnlyList<LineOfBusinessOption>> LineOfBusinesses(CancellationToken ct) => lookups.GetLinesOfBusinessAsync(ct);
    [HttpGet("lookups/locations")]
    public Task<IReadOnlyList<LocationOption>> Locations([FromQuery] Guid lineOfBusinessId, CancellationToken ct) => lookups.GetLocationsAsync(lineOfBusinessId, ct);
    [HttpGet("lookups/deposit-bank-codes")]
    public Task<IReadOnlyList<DepositBankCodeOption>> DepositBankCodes([FromQuery] Guid lineOfBusinessId, [FromQuery] Guid branchId, CancellationToken ct) => lookups.GetDepositBankCodesAsync(lineOfBusinessId, branchId, ct);
    private string ActorId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? string.Empty;
}
