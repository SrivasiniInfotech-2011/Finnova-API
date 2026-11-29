using Finnova.Models.Domain.Entities;

namespace Finnova.Repository.Interfaces;

public interface IChallanRuleSetRepository
{
    Task<(IReadOnlyList<ChallanRuleSet> Items, int Total)> GetPagedAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken cancellationToken);
    Task<ChallanRuleSet?> GetDetailAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ChallanRuleSet>> GetActiveForResolutionAsync(Guid lobId, Guid branchId, Guid depositBankAccountId, DateOnly evaluationDate, CancellationToken cancellationToken);
    Task AcquireScopeAsync(Guid lobId, Guid branchId, CancellationToken cancellationToken);
    Task<bool> ActiveSetExistsAsync(Guid lobId, Guid branchId, string depositBankCode, Guid? excludingId, CancellationToken cancellationToken);
    Task<bool> ActiveConcreteKeyExistsAsync(Guid lobId, Guid branchId, string key, Guid? excludingSetId, CancellationToken cancellationToken);
    Task<bool> ActiveOthersExistsAsync(Guid lobId, Guid branchId, Guid? excludingSetId, CancellationToken cancellationToken);
    Task AddAsync(ChallanRuleSet set, CancellationToken cancellationToken);
}