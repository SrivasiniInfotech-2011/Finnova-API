using FluentValidation;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.Mappers;
using MediatR;

namespace Finnova.Service.DebtCollection.Queries;

// ---------- References ----------
public sealed record GetAllocationReferencesQuery(Guid? LineOfBusinessId) : IRequest<DebtCollectionReferencesResponse>;

public class GetAllocationReferencesQueryHandler(
    IDebtCollectionRepository repository, IAgingBucketRepository aging,
    ILineOfBusinessReferencePort lobPort, IBranchReferencePort branchPort, ILocationRegionPort? regions = null)
    : IRequestHandler<GetAllocationReferencesQuery, DebtCollectionReferencesResponse>
{
    public async Task<DebtCollectionReferencesResponse> Handle(GetAllocationReferencesQuery request, CancellationToken ct)
    {
        var collectors = await repository.GetActiveCollectorsAsync(ct);
        var configs = await aging.GetAllCurrentAsync(ct);
        var lobs = await lobPort.GetActiveAsync(ct);
        var branches = await branchPort.GetActiveAsync(request.LineOfBusinessId, ct);
        var regionList = regions is null ? new List<RegionRef>() : await regions.GetRegionsAsync(ct);
        var slabCodes = configs.SelectMany(c => c.DaySlabs)
            .GroupBy(d => d.Code).Select(g => g.OrderBy(d => d.FromDay).First())
            .OrderBy(d => d.FromDay).ThenBy(d => d.Code).Select(d => d.Code).ToList();
        return new DebtCollectionReferencesResponse(
            collectors.Select(c => new CollectorOption(c.Id, c.Code, c.Name)).ToList(),
            slabCodes,
            lobs.Select(l => new ReferenceOption(l.Id, l.LobName, l.LobName)).ToList(),
            branches.Select(b => new ReferenceOption(b.Id, b.Code, b.Label)).ToList(),
            Enum.GetNames<ValueSeverity>().ToList(),
            regionList.Select(x => new ReferenceOption(x.Id, x.Code, x.Name)).ToList());
    }
}

// ---------- Rules ----------
public sealed record GetRulesPagedQuery(
    Guid? DebtCollectorId, string? DaySlabCode, Guid? BranchId, Guid? LineOfBusinessId, bool? IsActive,
    int Page, int PageSize, Guid? RegionId = null) : IRequest<PaginatedResponse<AllocationRuleResponse>>;

public class GetRulesPagedQueryValidator : AbstractValidator<GetRulesPagedQuery>
{
    public GetRulesPagedQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetRulesPagedQueryHandler(IDebtCollectionRepository repository)
    : IRequestHandler<GetRulesPagedQuery, PaginatedResponse<AllocationRuleResponse>>
{
    public async Task<PaginatedResponse<AllocationRuleResponse>> Handle(GetRulesPagedQuery request, CancellationToken ct)
    {
        var (items, total) = await repository.SearchRulesAsync(
            new AllocationRuleFilter(request.DebtCollectorId, request.DaySlabCode, request.BranchId, request.LineOfBusinessId, request.IsActive, request.RegionId),
            request.Page, request.PageSize, ct);
        var map = await repository.GetCollectorsByIdsAsync(items.Select(i => i.DebtCollectorId), ct);
        return new PaginatedResponse<AllocationRuleResponse>(
            items.Select(i => i.ToResponse(map)).ToList(), total, request.Page, request.PageSize,
            (int)Math.Ceiling(total / (double)request.PageSize));
    }
}

public sealed record GetAllocationRuleByIdQuery(Guid Id) : IRequest<AllocationRuleResponse>;

public class GetAllocationRuleByIdQueryHandler(IDebtCollectionRepository repository)
    : IRequestHandler<GetAllocationRuleByIdQuery, AllocationRuleResponse>
{
    public async Task<AllocationRuleResponse> Handle(GetAllocationRuleByIdQuery request, CancellationToken ct)
    {
        var rule = await repository.GetRuleAsync(request.Id, ct)
            ?? throw new DebtCollectionNotFoundException($"Allocation rule '{request.Id}' was not found.");
        var map = await repository.GetCollectorsByIdsAsync(new[] { rule.DebtCollectorId }, ct);
        return rule.ToResponse(map);
    }
}

public sealed record GetAllocationRuleAuditQuery(Guid RuleId) : IRequest<List<AllocationRuleAuditResponse>>;

public class GetAllocationRuleAuditQueryHandler(IDebtCollectionRepository repository)
    : IRequestHandler<GetAllocationRuleAuditQuery, List<AllocationRuleAuditResponse>>
{
    public async Task<List<AllocationRuleAuditResponse>> Handle(GetAllocationRuleAuditQuery request, CancellationToken ct)
        => (await repository.GetRuleAuditAsync(request.RuleId, ct)).Select(x => x.ToResponse()).ToList();
}

// ---------- Assignments ----------
public sealed record SearchAssignmentsQuery(
    Guid? DebtCollectorId, Guid? BranchId, Guid? LineOfBusinessId, string? DaySlabCode,
    AssignmentStatus? Status, AssignmentSource? Source, Guid? AccountId, int Page, int PageSize)
    : IRequest<PaginatedResponse<AssignmentResponse>>;

public class SearchAssignmentsQueryValidator : AbstractValidator<SearchAssignmentsQuery>
{
    public SearchAssignmentsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class SearchAssignmentsQueryHandler(IDebtCollectionRepository repository)
    : IRequestHandler<SearchAssignmentsQuery, PaginatedResponse<AssignmentResponse>>
{
    public async Task<PaginatedResponse<AssignmentResponse>> Handle(SearchAssignmentsQuery request, CancellationToken ct)
    {
        var (items, total) = await repository.SearchAssignmentsAsync(
            new AssignmentFilter(request.DebtCollectorId, request.BranchId, request.LineOfBusinessId, request.DaySlabCode,
                request.Status ?? AssignmentStatus.Active, request.Source, request.AccountId),
            request.Page, request.PageSize, ct);
        var map = await repository.GetCollectorsByIdsAsync(items.Select(i => i.DebtCollectorId), ct);
        return new PaginatedResponse<AssignmentResponse>(
            items.Select(i => i.ToResponse(map)).ToList(), total, request.Page, request.PageSize,
            (int)Math.Ceiling(total / (double)request.PageSize));
    }
}

public sealed record GetAssignmentHistoryQuery(Guid AccountId) : IRequest<List<AssignmentHistoryResponse>>;

public class GetAssignmentHistoryQueryHandler(IDebtCollectionRepository repository)
    : IRequestHandler<GetAssignmentHistoryQuery, List<AssignmentHistoryResponse>>
{
    public async Task<List<AssignmentHistoryResponse>> Handle(GetAssignmentHistoryQuery request, CancellationToken ct)
    {
        var rows = await repository.GetHistoryAsync(request.AccountId, ct);
        var map = await repository.GetCollectorsByIdsAsync(
            rows.SelectMany(r => new[] { r.PreviousDebtCollectorId, r.NewDebtCollectorId })
                .Where(x => x.HasValue).Select(x => x!.Value), ct);
        return rows.Select(r => r.ToResponse(map)).ToList();
    }
}

// ---------- Runs ----------
public sealed record SearchRunsQuery(Guid? LineOfBusinessId, int Page, int PageSize)
    : IRequest<PaginatedResponse<AssignmentRunResponse>>;

public class SearchRunsQueryValidator : AbstractValidator<SearchRunsQuery>
{
    public SearchRunsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class SearchRunsQueryHandler(IDebtCollectionRepository repository)
    : IRequestHandler<SearchRunsQuery, PaginatedResponse<AssignmentRunResponse>>
{
    public async Task<PaginatedResponse<AssignmentRunResponse>> Handle(SearchRunsQuery request, CancellationToken ct)
    {
        var (items, total) = await repository.SearchRunsAsync(request.LineOfBusinessId, request.Page, request.PageSize, ct);
        return new PaginatedResponse<AssignmentRunResponse>(
            items.Select(i => i.ToResponse()).ToList(), total, request.Page, request.PageSize,
            (int)Math.Ceiling(total / (double)request.PageSize));
    }
}

public sealed record GetRunDetailQuery(Guid Id) : IRequest<AssignmentRunDetailResponse>;

public class GetRunDetailQueryHandler(IDebtCollectionRepository repository)
    : IRequestHandler<GetRunDetailQuery, AssignmentRunDetailResponse>
{
    public async Task<AssignmentRunDetailResponse> Handle(GetRunDetailQuery request, CancellationToken ct)
    {
        var run = await repository.GetRunAsync(request.Id, ct)
            ?? throw new DebtCollectionNotFoundException($"Assignment run '{request.Id}' was not found.");
        var exceptions = await repository.GetRunExceptionsAsync(run.Id, ct);
        var map = await repository.GetCollectorsByIdsAsync(
            exceptions.Where(e => e.PreviousDebtCollectorId.HasValue).Select(e => e.PreviousDebtCollectorId!.Value), ct);
        return new AssignmentRunDetailResponse(run.ToResponse(), exceptions.Select(e => e.ToResponse(map)).ToList());
    }
}
