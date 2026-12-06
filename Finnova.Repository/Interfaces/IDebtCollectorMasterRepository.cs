using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Repository.Interfaces;

public sealed record DebtCollectorFilter(
    string? Search, DebtCollectorType? Type, Guid? EntityId, Guid? LineOfBusinessId, Guid? BranchId, bool? IsActive);

public sealed record UserLookup(Guid Id, string UserCode, string Name, bool IsActive);

public interface IDebtCollectorMasterRepository
{
    Task<DebtCollectorMaster?> GetAsync(Guid id, CancellationToken ct);                  // tracked, with targets
    Task<DebtCollectorMaster?> GetReadOnlyAsync(Guid id, CancellationToken ct);          // with targets
    Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken ct);
    Task<bool> UserIsCollectorAsync(Guid userId, Guid? excludeId, CancellationToken ct);
    Task AddAsync(DebtCollectorMaster collector, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
    Task ReplaceTargetsAsync(DebtCollectorMaster collector, IEnumerable<DebtCollectorTarget> targets, CancellationToken ct);
    Task AddAuditAsync(DebtCollectorAuditEntry entry, CancellationToken ct);
    Task<List<DebtCollectorAuditEntry>> GetAuditAsync(Guid collectorId, CancellationToken ct);
    Task<(List<DebtCollectorMaster> Items, int Total)> SearchAsync(
        DebtCollectorFilter filter, int page, int pageSize, CancellationToken ct);

    // reference lookups (read only)
    Task<EntityMaster?> GetEntityAsync(Guid id, CancellationToken ct);
    Task<Dictionary<Guid, EntityMaster>> GetEntitiesByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct);
    Task<List<EntityMaster>> GetActiveEntitiesAsync(CancellationToken ct);
    Task<UserLookup?> GetUserAsync(Guid id, CancellationToken ct);
    Task<List<UserLookup>> GetActiveUsersAsync(CancellationToken ct);
}
