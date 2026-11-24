using Finnova.Models.Contracts.ReceiptAuthorization;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Repository.Interfaces;

public sealed record ReceiptAuthorizationScopeCandidate(Guid ReceiptId, Guid CompanyId, Guid LineOfBusinessId, Guid CollectionBranchId);

public interface IReceiptAuthorizationRepository
{
    Task<(IReadOnlyList<ReceiptAuthorizationListItemResponse> Items, int TotalCount)> GetReviewPageAsync(ReceiptAuthorizationReviewFilter filter, string actorId, CancellationToken cancellationToken);
    Task<(IReadOnlyList<ReceiptAuthorizationListItemResponse> Items, int TotalCount)> GetReviewPageForReceiptIdsAsync(ReceiptAuthorizationReviewFilter filter, IReadOnlyCollection<Guid> receiptIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReceiptAuthorizationScopeCandidate>> GetReviewScopeCandidatesAsync(ReceiptAuthorizationReviewFilter filter, CancellationToken cancellationToken);
    Task<ReceiptAuthorizationScopeCandidate?> GetScopeCandidateAsync(Guid receiptId, CancellationToken cancellationToken);
    Task<Receipt?> GetForDecisionAsync(Guid receiptId, CancellationToken cancellationToken);
    Task<ReceiptAuthorizationReviewResponse?> GetReviewAsync(Guid receiptId, string actorId, CancellationToken cancellationToken);
    Task<int> CompareAndSetDecisionAsync(Guid receiptId, string expectedVersion, AuthorizationDecision expectedDecision, PostingStatus expectedPostingStatus,
        AuthorizationDecision newDecision, PostingStatus newPostingStatus, string actorId, DateTime decisionAtUtc, string? reason,
        Guid? authorizationRuleId, string? authorizationRuleVersion, Guid? postingRequestId, string? postingSchemaVersion,
        string? postingPayloadHash, CancellationToken cancellationToken);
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
    Task<int> ApplyStatusCompareAndSetAsync(Guid receiptId, Guid postingRequestId, string receiptVersion, string payloadHash,
        PostingStatus expected, PostingStatus next, Guid? canonicalJournalId, string? safeOutcomeCode, string? safeMessage,
        string? recoveryReference, CancellationToken cancellationToken);
}