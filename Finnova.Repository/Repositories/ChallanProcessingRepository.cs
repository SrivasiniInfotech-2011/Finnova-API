using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public sealed class ChallanProcessingRepository(FinnovaDbContext db) : IChallanProcessingRepository
{
    public Task<Challan?> GetAsync(Guid id, CancellationToken ct)
        => db.Challans.Include(x => x.Receipts).ThenInclude(x => x.RoutingSnapshot).SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task<ChallanGenerationIdempotency?> FindIdempotencyAsync(string key, CancellationToken ct)
        => db.ChallanGenerationIdempotencies.SingleOrDefaultAsync(x => x.Operation == "Generate" && x.Key == key, ct);

    public async Task CommitGenerationAsync(Challan challan, ChallanGenerationIdempotency idempotency, CancellationToken ct)
    {
        db.Challans.Add(challan);
        db.ChallanGenerationIdempotencies.Add(idempotency);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> TryClaimJveSubmissionAsync(Guid challanId, Guid claimId, DateTime nowUtc, DateTime expiresUtc, CancellationToken ct)
    {
        var affected = await db.Challans
            .Where(x => x.Id == challanId
                && x.JveRequestId == null
                && x.Status == ChallanStatus.PostingFailed
                && (x.JveSubmissionClaimId == null || x.JveSubmissionClaimExpiresAtUtc < nowUtc))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.JveSubmissionClaimId, claimId)
                .SetProperty(x => x.JveSubmissionClaimExpiresAtUtc, expiresUtc)
                .SetProperty(x => x.UpdatedAtUtc, nowUtc), ct);
        return affected == 1;
    }

    public async Task MarkJveAcceptedAsync(Guid challanId, Guid requestId, string status, CancellationToken ct)
    {
        var challan = await db.Challans.SingleAsync(x => x.Id == challanId, ct);
        challan.JveRequestId = requestId;
        challan.JveSubmissionClaimId = null;
        challan.JveSubmissionClaimExpiresAtUtc = null;
        challan.Status = ChallanStatus.Approved;
        challan.PostingStatus = Enum.TryParse<ChallanPostingStatus>(status, true, out var parsed) ? parsed : ChallanPostingStatus.Ready;
        challan.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkJveFailedAsync(Guid challanId, string code, string message, CancellationToken ct)
    {
        var challan = await db.Challans.SingleAsync(x => x.Id == challanId, ct);
        challan.Status = ChallanStatus.PostingFailed;
        challan.JveSubmissionClaimId = null;
        challan.JveSubmissionClaimExpiresAtUtc = null;
        challan.PostingStatus = ChallanPostingStatus.Failed;
        challan.PostingFailureCode = code;
        challan.PostingFailureMessage = message;
        challan.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task SetPostingResultAsync(Guid challanId, ChallanPostingStatus status, Guid? journalId, string? code, string? message, CancellationToken ct)
    {
        var challan = await db.Challans.SingleAsync(x => x.Id == challanId, ct);
        challan.PostingStatus = status;
        challan.JournalId = journalId;
        challan.PostingFailureCode = code;
        challan.PostingFailureMessage = message;
        challan.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}