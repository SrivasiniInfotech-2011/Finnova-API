using Finnova.Models.Domain.Entities;

namespace Finnova.Repository.Interfaces;

public interface IChallanRuleSetAuditRepository
{
    Task<IReadOnlyList<ChallanRuleSetAuditEntry>> GetAsync(Guid setId, CancellationToken cancellationToken);
    Task AddAsync(ChallanRuleSetAuditEntry entry, CancellationToken cancellationToken);
}

public interface IChallanRuleSetIdempotencyRepository
{
    Task<ChallanRuleSetIdempotency?> FindAsync(string operation, string key, CancellationToken cancellationToken);
    Task AddAsync(ChallanRuleSetIdempotency entry, CancellationToken cancellationToken);
}