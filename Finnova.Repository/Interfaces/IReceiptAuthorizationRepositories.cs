using Finnova.Models.Contracts.ReceiptAuthorization;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Repository.Interfaces;

public interface IReceiptAuthorizationRepository
{
    Task<(IReadOnlyList<ReceiptAuthorizationListItemResponse> Items, int TotalCount)> GetReviewPageAsync(ReceiptAuthorizationReviewFilter filter, string actorId, CancellationToken cancellationToken);
    Task<Receipt?> GetForDecisionAsync(Guid receiptId, CancellationToken cancellationToken);
    Task<ReceiptAuthorizationReviewResponse?> GetReviewAsync(Guid receiptId, string actorId, CancellationToken cancellationToken);
    Task<int> CompareAndSetDecisionAsync(Guid receiptId, string expectedVersion, AuthorizationDecision expectedDecision, PostingStatus expectedPostingStatus, AuthorizationDecision newDecision, PostingStatus newPostingStatus, CancellationToken cancellationToken);
}

public interface IReceiptAuthorizationRequestRepository
{
    Task<ReceiptAuthorizationRequest?> GetByClientRequestIdAsync(Guid clientRequestId, CancellationToken cancellationToken);
    void Add(ReceiptAuthorizationRequest request);
}

public interface IReceiptAuthorizationAuditRepository
{
    void Add(ReceiptAuthorizationAuditEntry entry);
    Task<IReadOnlyList<ReceiptAuthorizationAuditEntryResponse>> GetByReceiptIdAsync(Guid receiptId, CancellationToken cancellationToken);
    Task<ReceiptTraceResponse?> GetTraceAsync(Guid receiptId, string actorId, CancellationToken cancellationToken);
}

public interface IReceiptPostingReconciliationRepository
{
    Task<Receipt?> GetForReconciliationAsync(Guid receiptId, CancellationToken cancellationToken);
    Task<int> ApplyStatusCompareAndSetAsync(Guid receiptId, Guid postingRequestId, string receiptVersionOrHash, string payloadHash, PostingStatus expected, PostingStatus next, Guid? canonicalJournalId, string? safeOutcomeCode, string? recoveryReference, CancellationToken cancellationToken);
}