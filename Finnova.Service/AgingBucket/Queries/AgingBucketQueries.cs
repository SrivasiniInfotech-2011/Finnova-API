using Finnova.Models.Contracts.AgingBucket;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.Mappers;
using MediatR;
using Microsoft.Extensions.Options;

namespace Finnova.Service.AgingBucket.Queries;

public sealed record GetCurrentAgingBucketQuery(Guid? LineOfBusinessId, Guid? BranchId) : IRequest<AgingBucketConfigResponse>;
public sealed record GetAgingBucketVersionQuery(Guid? LineOfBusinessId, Guid? BranchId, int VersionNumber) : IRequest<AgingBucketConfigResponse>;
public sealed record ListAgingBucketVersionsQuery(Guid? LineOfBusinessId, Guid? BranchId) : IRequest<List<AgingBucketVersionSummary>>;
/// <summary>The Current configuration of every scope (FRS 5.4.7 query grid).</summary>
public sealed record ListCurrentAgingBucketsQuery() : IRequest<List<AgingBucketVersionSummary>>;
public sealed record GetAgingBucketSettingsQuery() : IRequest<AgingBucketSettingsResponse>;

public class GetCurrentAgingBucketQueryHandler(IAgingBucketRepository repository)
    : IRequestHandler<GetCurrentAgingBucketQuery, AgingBucketConfigResponse>
{
    public async Task<AgingBucketConfigResponse> Handle(GetCurrentAgingBucketQuery request, CancellationToken ct)
        => (await repository.GetCurrentAsync(request.LineOfBusinessId, request.BranchId, ct)
            ?? throw new AgingBucketNotConfiguredException()).ToResponse();
}

public class GetAgingBucketVersionQueryHandler(IAgingBucketRepository repository)
    : IRequestHandler<GetAgingBucketVersionQuery, AgingBucketConfigResponse>
{
    public async Task<AgingBucketConfigResponse> Handle(GetAgingBucketVersionQuery request, CancellationToken ct)
        => (await repository.GetByVersionAsync(request.LineOfBusinessId, request.BranchId, request.VersionNumber, ct)
            ?? throw new AgingBucketVersionNotFoundException(request.VersionNumber)).ToResponse();
}

public class ListAgingBucketVersionsQueryHandler(IAgingBucketRepository repository)
    : IRequestHandler<ListAgingBucketVersionsQuery, List<AgingBucketVersionSummary>>
{
    public async Task<List<AgingBucketVersionSummary>> Handle(ListAgingBucketVersionsQuery request, CancellationToken ct)
        => (await repository.ListVersionsAsync(request.LineOfBusinessId, request.BranchId, ct)).Select(x => x.ToSummary()).ToList();
}

public class ListCurrentAgingBucketsQueryHandler(IAgingBucketRepository repository)
    : IRequestHandler<ListCurrentAgingBucketsQuery, List<AgingBucketVersionSummary>>
{
    public async Task<List<AgingBucketVersionSummary>> Handle(ListCurrentAgingBucketsQuery request, CancellationToken ct)
        => (await repository.GetAllCurrentAsync(ct))
            .OrderBy(x => x.LineOfBusinessId).ThenBy(x => x.BranchId)
            .Select(x => x.ToSummary()).ToList();
}

public class GetAgingBucketSettingsQueryHandler(IOptions<AgingBucketOptions> options)
    : IRequestHandler<GetAgingBucketSettingsQuery, AgingBucketSettingsResponse>
{
    public Task<AgingBucketSettingsResponse> Handle(GetAgingBucketSettingsQuery request, CancellationToken ct)
        => Task.FromResult(new AgingBucketSettingsResponse(options.Value.ScopeMode.ToString()));
}
