using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.ReceiptAuthorization;

public sealed record ReceiptAuthorizationReviewFilter(
    string? ReceiptType, string? ReceiptMode, Guid? CollectionBranchId, string? CustomerCode,
    string? DocumentNumber, DateOnly? DocDateFrom, DateOnly? DocDateTo, string? MakerUserId,
    AuthorizationDecision? AuthorizationDecision, PostingStatus? PostingStatus, int Page = 1, int PageSize = 20);

public sealed record AuthorizeReceiptRequest(Guid ClientRequestId, string ExpectedVersion, string? DecisionReason);
public sealed record RejectReceiptRequest(Guid ClientRequestId, string ExpectedVersion, string Reason);

public sealed record ReceiptAuthorizationLineResponse(
    Guid LineId, int LineNo, Guid LoanAccountId, string AccountNumber, string ComponentCode,
    decimal Amount, Guid AccountBranchId, string AccountBranchCode, ReceiptBranchRelationship BranchRelationship);

public sealed record ReceiptAuthorizationAuditEntryResponse(
    Guid Id, ReceiptAuthorizationAuditKind EntryKind, AuthorizationDecision? PriorAuthorizationDecision,
    AuthorizationDecision? NewAuthorizationDecision, PostingStatus? PriorPostingStatus, PostingStatus? NewPostingStatus,
    string MakerUserId, string? CheckerUserId, DateTime OccurredAtUtc, string CorrelationId,
    Guid? PostingRequestId, Guid? CanonicalJournalId, string? SafeOutcomeCode, string? Reason, string ChangeSummary);

public sealed record ReceiptPrintEligibilityResponse(
    Guid ReceiptId, bool CanPrint, string ReasonCode, string EnglishReason,
    Guid? PostingRequestId, Guid? CanonicalJournalId, bool IsPreview);

public sealed record ReceiptAuthorizationListItemResponse(
    Guid ReceiptId, string DocumentNumber, DateOnly DocDate, string MakerUserId, string CustomerCode,
    string CollectionBranchCode, decimal Amount, string ReceiptType, string ReceiptMode,
    AuthorizationDecision AuthorizationDecision, PostingStatus PostingStatus, string ExpectedVersion);

public sealed record ReceiptAuthorizationReviewResponse(
    Guid ReceiptId, string DocumentNumber, DateOnly DocDate, DateOnly ValueDate, string ReceiptType,
    string ReceiptMode, string CurrencyCode, decimal Amount, string CustomerCode, string CustomerName,
    string MakerUserId, string CollectionBranchCode, AuthorizationDecision AuthorizationDecision,
    PostingStatus PostingStatus, bool AuthorizationRequired, Guid? WorkflowRuleId, string? WorkflowRuleVersion,
    string ExpectedVersion, IReadOnlyList<ReceiptAuthorizationLineResponse> Lines,
    IReadOnlyList<ReceiptAuthorizationAuditEntryResponse> AuditEntries, ReceiptPrintEligibilityResponse PrintEligibility);

public sealed record ReceiptAuthorizationDecisionResponse(
    Guid ReceiptId, AuthorizationDecision AuthorizationDecision, PostingStatus PostingStatus,
    string DecisionActorId, DateTime DecisionAtUtc, string ExpectedVersion, Guid ClientRequestId,
    Guid? PostingRequestId, Guid? CanonicalJournalId, string? SafeMessage, bool PrintingAllowed);

public sealed record ReceiptPostingStatusResponse(
    Guid ReceiptId, Guid? PostingRequestId, AuthorizationDecision AuthorizationDecision,
    PostingStatus PostingStatus, Guid? CanonicalJournalId, string? SafeOutcomeCode,
    string? RecoveryReference, DateTime? UpdatedAtUtc, bool PrintingAllowed);

public sealed record ReceiptPostingStatusCallback(
    Guid ReceiptId, Guid PostingRequestId, string ReceiptVersionOrHash, string PayloadHash,
    string NewPostingStatus, Guid? CanonicalJournalId, string? SafeOutcomeCode,
    string? SafeMessage, string? RecoveryReference, DateTime OccurredAtUtc, string CorrelationId);

public sealed record ReceiptAuthorizationPageResponse(IReadOnlyList<ReceiptAuthorizationListItemResponse> Items, int TotalCount, int Page, int PageSize);
public sealed record ReceiptTraceResponse(Guid ReceiptId, IReadOnlyList<ReceiptAuthorizationAuditEntryResponse> AuditEntries, Guid? PostingRequestId, Guid? CanonicalJournalId, PostingStatus PostingStatus, bool PrintingAllowed);
public sealed record ReceiptAuthorizationPostStatusRequest(ReceiptPostingStatusCallback Callback);