using Finnova.Models.Domain.Entities;

namespace Finnova.Repository.Interfaces;

public interface IChallanProcessingRepository
{
    Task<Challan?> GetAsync(Guid id, CancellationToken ct);
    Task<ChallanGenerationIdempotency?> FindIdempotencyAsync(string key, CancellationToken ct);
    Task CommitGenerationAsync(Challan challan, ChallanGenerationIdempotency idempotency, CancellationToken ct);
    Task<bool> TryClaimJveSubmissionAsync(Guid challanId, Guid claimId, DateTime nowUtc, DateTime expiresUtc, CancellationToken ct);
    Task MarkJveAcceptedAsync(Guid challanId, Guid requestId, string status, CancellationToken ct);
    Task MarkJveFailedAsync(Guid challanId, string code, string message, CancellationToken ct);
    Task SetPostingResultAsync(Guid challanId, Finnova.Models.Domain.Enums.ChallanPostingStatus status, Guid? journalId, string? code, string? message, CancellationToken ct);
}

public interface IChallanGenerationUnitOfWork
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct);
}

public interface IChallanAuditWriter
{
    Task AppendAsync(Finnova.Models.Domain.Entities.ChallanAuditEntry entry, CancellationToken ct);
}