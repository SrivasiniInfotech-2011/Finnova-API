using Finnova.Models.Contracts.ChallanRuleSets;
using MediatR;

namespace Finnova.Service.ChallanRuleSet.Commands;

public sealed record CreateChallanRuleSetCommand(CreateChallanRuleSetRequest Request, string ActorId) : IRequest<ChallanRuleSetResponse>;
public sealed record UpdateChallanRuleSetCommand(Guid SetId, UpdateChallanRuleSetRequest Request, string ActorId) : IRequest<ChallanRuleSetResponse>;
public sealed record GetChallanRuleSetQuery(Guid SetId) : IRequest<ChallanRuleSetResponse>;
public sealed record GetChallanRuleSetsQuery(string? Search, bool? IsActive, int Page, int PageSize) : IRequest<PagedChallanRuleSetResponse>;
public sealed record GetChallanRuleSetAuditQuery(Guid SetId) : IRequest<IReadOnlyList<ChallanRuleSetAuditResponse>>;
public sealed record ActivateChallanRuleSetCommand(Guid SetId, SetChallanRuleSetActiveRequest Request, string ActorId) : IRequest<ChallanRuleSetResponse>;
public sealed record InactivateChallanRuleSetCommand(Guid SetId, SetChallanRuleSetActiveRequest Request, string ActorId) : IRequest<ChallanRuleSetResponse>;
