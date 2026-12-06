using Finnova.Models.Domain.Entities;

namespace Finnova.Repository.Interfaces;

public sealed record TransferFilter(
    Guid? LineOfBusinessId, Guid? BranchId, Guid? FromDebtCollectorId, Guid? ToDebtCollectorId,
    DateTime? FromUtc, DateTime? ToUtc);

public interface IDebtCollectorTransferRepository
{
    /// <summary>Active assignments of the source collector in the given demand period. Tracked.</summary>
    Task<List<DebtCollectorAssignment>> GetActiveForTransferAsync(
        Guid lineOfBusinessId, Guid? branchId, Guid fromCollectorId, int year, int month,
        IReadOnlyCollection<Guid>? accountIds, CancellationToken ct);

    Task<(List<DebtCollectorAssignment> Items, int Total, decimal TotalAmount)> SearchCandidatesAsync(
        Guid lineOfBusinessId, Guid? branchId, Guid collectorId, int year, int month,
        int page, int pageSize, CancellationToken ct);

    /// <summary>Account display text from the Demand rows of the given revisions.</summary>
    Task<Dictionary<Guid, string>> GetAccountDisplaysAsync(
        IReadOnlyCollection<Guid> revisionIds, IReadOnlyCollection<Guid> accountIds, CancellationToken ct);

    Task<DebtCollectorDueTransfer?> GetByKeyAsync(string idempotencyKey, CancellationToken ct);
    Task<DebtCollectorDueTransfer?> GetAsync(Guid id, CancellationToken ct);
    /// <summary>Inserts and saves. Returns false when the idempotency key already exists.</summary>
    Task<bool> TryAddAsync(DebtCollectorDueTransfer transfer, CancellationToken ct);
    Task<(List<DebtCollectorDueTransfer> Items, int Total)> SearchAsync(
        TransferFilter filter, int page, int pageSize, CancellationToken ct);
    Task<List<DebtCollectorAssignmentHistory>> GetHistoryAsync(Guid transferId, CancellationToken ct);
}
