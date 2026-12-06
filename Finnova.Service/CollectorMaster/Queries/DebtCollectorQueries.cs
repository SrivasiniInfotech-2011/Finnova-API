using FluentValidation;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollectorMaster;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.Mappers;
using MediatR;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectorMaster.Queries;

public sealed record GetDebtCollectorsPagedQuery(
    string? Search, DebtCollectorType? Type, Guid? EntityId, Guid? LineOfBusinessId, Guid? BranchId, bool? IsActive,
    int Page, int PageSize) : IRequest<PaginatedResponse<DebtCollectorResponse>>;

public class GetDebtCollectorsPagedQueryValidator : AbstractValidator<GetDebtCollectorsPagedQuery>
{
    public GetDebtCollectorsPagedQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetDebtCollectorsPagedQueryHandler(IDebtCollectorMasterRepository repository)
    : IRequestHandler<GetDebtCollectorsPagedQuery, PaginatedResponse<DebtCollectorResponse>>
{
    public async Task<PaginatedResponse<DebtCollectorResponse>> Handle(GetDebtCollectorsPagedQuery q, CancellationToken ct)
    {
        var (items, total) = await repository.SearchAsync(
            new DebtCollectorFilter(q.Search, q.Type, q.EntityId, q.LineOfBusinessId, q.BranchId, q.IsActive), q.Page, q.PageSize, ct);
        var entities = await repository.GetEntitiesByIdsAsync(items.Select(i => i.EntityId), ct);
        return new PaginatedResponse<DebtCollectorResponse>(
            items.Select(i => i.ToResponse(entities)).ToList(), total, q.Page, q.PageSize,
            (int)Math.Ceiling(total / (double)q.PageSize));
    }
}

public sealed record GetDebtCollectorByIdQuery(Guid Id) : IRequest<DebtCollectorResponse>;

public class GetDebtCollectorByIdQueryHandler(IDebtCollectorMasterRepository repository)
    : IRequestHandler<GetDebtCollectorByIdQuery, DebtCollectorResponse>
{
    public async Task<DebtCollectorResponse> Handle(GetDebtCollectorByIdQuery q, CancellationToken ct)
    {
        var c = await repository.GetReadOnlyAsync(q.Id, ct)
            ?? throw new DebtCollectorMasterNotFoundException($"Debt collector '{q.Id}' was not found.");
        return c.ToResponse(await repository.GetEntitiesByIdsAsync(new[] { c.EntityId }, ct));
    }
}

public sealed record GetDebtCollectorAuditQuery(Guid Id) : IRequest<List<DebtCollectorAuditResponse>>;

public class GetDebtCollectorAuditQueryHandler(IDebtCollectorMasterRepository repository)
    : IRequestHandler<GetDebtCollectorAuditQuery, List<DebtCollectorAuditResponse>>
{
    public async Task<List<DebtCollectorAuditResponse>> Handle(GetDebtCollectorAuditQuery q, CancellationToken ct)
        => (await repository.GetAuditAsync(q.Id, ct)).Select(a => a.ToResponse()).ToList();
}

public sealed record GetDebtCollectorMasterReferencesQuery(Guid? LineOfBusinessId) : IRequest<DebtCollectorMasterReferencesResponse>;

public class GetDebtCollectorMasterReferencesQueryHandler(
    IDebtCollectorMasterRepository repository, ILineOfBusinessReferencePort lobPort, IBranchReferencePort branchPort,
    IOptions<DebtCollectorMasterOptions> options)
    : IRequestHandler<GetDebtCollectorMasterReferencesQuery, DebtCollectorMasterReferencesResponse>
{
    public async Task<DebtCollectorMasterReferencesResponse> Handle(GetDebtCollectorMasterReferencesQuery q, CancellationToken ct)
    {
        var entities = await repository.GetActiveEntitiesAsync(ct);
        var users = await repository.GetActiveUsersAsync(ct);
        var lobs = await lobPort.GetActiveAsync(ct);
        var branches = await branchPort.GetActiveAsync(q.LineOfBusinessId, ct);
        return new DebtCollectorMasterReferencesResponse(
            entities.Select(e => new MasterOption(e.Id, e.Code, e.Name)).ToList(),
            users.Select(u => new MasterOption(u.Id, u.UserCode, u.Name)).ToList(),
            lobs.Select(l => new MasterOption(l.Id, l.LobName, l.LobName)).ToList(),
            branches.Select(b => new MasterOption(b.Id, b.Code, b.Label)).ToList(),
            options.Value.ScopeMode.ToString());
    }
}
