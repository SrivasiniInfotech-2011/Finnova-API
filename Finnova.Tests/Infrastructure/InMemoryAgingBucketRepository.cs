using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;

namespace Finnova.Tests.Infrastructure;

public sealed class InMemoryAgingBucketRepository : IAgingBucketRepository
{
    private readonly List<AgingBucketConfig> _store = new();

    private static bool Same(AgingBucketConfig c, Guid? lob, Guid? branch) => c.LineOfBusinessId == lob && c.BranchId == branch;

    public Task<AgingBucketConfig?> GetCurrentAsync(Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct)
        => Task.FromResult(_store.SingleOrDefault(x => x.IsCurrent && Same(x, lineOfBusinessId, branchId)));

    public Task<List<AgingBucketConfig>> GetAllCurrentAsync(CancellationToken ct)
        => Task.FromResult(_store.Where(x => x.IsCurrent).ToList());

    public Task<AgingBucketConfig?> GetByVersionAsync(Guid? lineOfBusinessId, Guid? branchId, int versionNumber, CancellationToken ct)
        => Task.FromResult(_store.SingleOrDefault(x => x.VersionNumber == versionNumber && Same(x, lineOfBusinessId, branchId)));

    public Task<List<AgingBucketConfig>> ListVersionsAsync(Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct)
        => Task.FromResult(_store.Where(x => Same(x, lineOfBusinessId, branchId)).OrderByDescending(x => x.VersionNumber).ToList());

    public Task PublishAsync(AgingBucketConfig next, int? expectedCurrentVersion, CancellationToken ct)
    {
        var current = _store.SingleOrDefault(x => x.IsCurrent && Same(x, next.LineOfBusinessId, next.BranchId));
        if (current?.VersionNumber != expectedCurrentVersion) throw new AgingBucketConcurrencyException();
        if (current is not null) current.IsCurrent = false;
        next.VersionNumber = (current?.VersionNumber ?? 0) + 1;
        next.IsCurrent = true;
        _store.Add(next);
        return Task.CompletedTask;
    }
}
