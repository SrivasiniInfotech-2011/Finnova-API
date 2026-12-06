using Finnova.Models.Domain.Entities;

namespace Finnova.Repository.Interfaces;

public interface IAgingBucketRepository
{
    /// <summary>The Current version of one scope (exact LOB and Branch; null = all), with slabs, or null.</summary>
    Task<AgingBucketConfig?> GetCurrentAsync(Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct);

    /// <summary>The Current version of every scope, with slabs.</summary>
    Task<List<AgingBucketConfig>> GetAllCurrentAsync(CancellationToken ct);

    Task<AgingBucketConfig?> GetByVersionAsync(Guid? lineOfBusinessId, Guid? branchId, int versionNumber, CancellationToken ct);

    /// <summary>All versions of one scope, newest first (day slabs included for counts).</summary>
    Task<List<AgingBucketConfig>> ListVersionsAsync(Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct);

    /// <summary>
    /// Atomically demotes the Current version of <paramref name="next"/>'s scope and inserts
    /// <paramref name="next"/> as Current. Throws AgingBucketConcurrencyException when the Current
    /// version number differs from <paramref name="expectedCurrentVersion"/>.
    /// </summary>
    Task PublishAsync(AgingBucketConfig next, int? expectedCurrentVersion, CancellationToken ct);
}
