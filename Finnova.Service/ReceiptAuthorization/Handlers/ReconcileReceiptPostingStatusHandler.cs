using Finnova.Models.Contracts.ReceiptAuthorization;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.ReceiptAuthorization.Commands;
using Finnova.Service.ReceiptAuthorization.Ports;
using MediatR;

namespace Finnova.Service.ReceiptAuthorization.Handlers;

public sealed class ReconcileReceiptPostingStatusHandler(
    IReceiptPostingReconciliationRepository repository,
    IReceiptPostingReconciliationPort reconciliationPort,
    IReceiptAuthorizationAuditRepository auditRepository,
    IApplicationUnitOfWork unitOfWork)
    : IRequestHandler<ReconcileReceiptPostingStatusCommand, ReceiptPostingStatusResponse>
{
    public async Task<ReceiptPostingStatusResponse> Handle(ReconcileReceiptPostingStatusCommand command, CancellationToken cancellationToken)
    {
        var callback = command.Request.Callback;
        var receipt = await repository.GetForReconciliationAsync(command.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(command.ReceiptId);

        if (receipt.AuthorizationDecision != AuthorizationDecision.Authorized || receipt.PostingRequestId != callback.PostingRequestId)
            await RejectIntegrityAsync(receipt, command, ReceiptAuthorizationRuleKeys.PostingIdentityMismatch, cancellationToken);
        if (!string.Equals(receipt.PostingPayloadHash, callback.PayloadHash, StringComparison.Ordinal) ||
            !string.Equals(Version(receipt.RowVersion), callback.ReceiptVersionOrHash, StringComparison.Ordinal))
            await RejectIntegrityAsync(receipt, command, ReceiptAuthorizationRuleKeys.PostingIdentityMismatch, cancellationToken);
        if (!TryMapStatus(callback.NewPostingStatus, out var next) || !IsAllowedTransition(receipt.PostingStatus, next))
            await RejectIntegrityAsync(receipt, command, ReceiptAuthorizationRuleKeys.InvalidAuthorizationState, cancellationToken);
        if (next == PostingStatus.Posted && !callback.CanonicalJournalId.HasValue)
            await RejectIntegrityAsync(receipt, command, ReceiptAuthorizationRuleKeys.PostingIdentityMismatch, cancellationToken);
        if (next != PostingStatus.Posted && callback.CanonicalJournalId.HasValue)
            await RejectIntegrityAsync(receipt, command, ReceiptAuthorizationRuleKeys.PostingIdentityMismatch, cancellationToken);

        var authoritative = await reconciliationPort.ReadCurrentAsync(callback.PostingRequestId, cancellationToken);
        if (authoritative is null || !Matches(authoritative, callback, next))
            await RejectIntegrityAsync(receipt, command, ReceiptAuthorizationRuleKeys.PostingIdentityMismatch, cancellationToken);

        if (receipt.PostingStatus == next)
            return ToResponse(receipt, callback.SafeOutcomeCode, callback.RecoveryReference);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var changed = await repository.ApplyStatusCompareAndSetAsync(receipt.Id, callback.PostingRequestId,
            callback.ReceiptVersionOrHash, callback.PayloadHash, receipt.PostingStatus, next, callback.CanonicalJournalId,
            callback.SafeOutcomeCode, callback.SafeMessage, callback.RecoveryReference, cancellationToken);
        if (changed != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new ReceiptAuthorizationConflictException("The receipt changed while posting status was reconciled. Refresh and retry.",
                ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);
        }

        auditRepository.Add(new ReceiptAuthorizationAuditEntry
        {
            ReceiptId = receipt.Id, EntryKind = ReceiptAuthorizationAuditKind.PostingLifecycle,
            PriorAuthorizationDecision = receipt.AuthorizationDecision, NewAuthorizationDecision = receipt.AuthorizationDecision,
            PriorPostingStatus = receipt.PostingStatus, NewPostingStatus = next, MakerUserId = receipt.CreatedBy,
            OccurredAtUtc = callback.OccurredAtUtc, ExpectedVersion = callback.ReceiptVersionOrHash,
            CorrelationId = command.CorrelationId, PostingRequestId = callback.PostingRequestId,
            CanonicalJournalId = callback.CanonicalJournalId, SafeOutcomeCode = callback.SafeOutcomeCode,
            Reason = callback.SafeMessage, ChangeSummary = "Posting status reconciled."
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var current = await repository.GetForReconciliationAsync(receipt.Id, cancellationToken)
            ?? throw new ReceiptAuthorizationConflictException("The receipt could not be reloaded after posting reconciliation.",
                ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(current, current.PostingFailureCode, current.PostingRecoveryReference);
    }

    private async Task RejectIntegrityAsync(Receipt receipt, ReconcileReceiptPostingStatusCommand command,
        string code, CancellationToken cancellationToken)
    {
        auditRepository.Add(new ReceiptAuthorizationAuditEntry
        {
            ReceiptId = receipt.Id, EntryKind = ReceiptAuthorizationAuditKind.IntegrityAlert,
            PriorAuthorizationDecision = receipt.AuthorizationDecision, NewAuthorizationDecision = receipt.AuthorizationDecision,
            PriorPostingStatus = receipt.PostingStatus, NewPostingStatus = receipt.PostingStatus, MakerUserId = receipt.CreatedBy,
            OccurredAtUtc = command.Request.Callback.OccurredAtUtc, ExpectedVersion = command.Request.Callback.ReceiptVersionOrHash,
            CorrelationId = command.CorrelationId, PostingRequestId = command.Request.Callback.PostingRequestId,
            SafeOutcomeCode = code, ChangeSummary = "Posting status integrity check failed."
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        throw new ReceiptAuthorizationConflictException("The posting status callback failed integrity validation.", code);
    }

    private static bool Matches(JveStatusObservation observation, ReceiptPostingStatusCallback callback, PostingStatus status)
        => observation.RequestId == callback.PostingRequestId &&
           observation.Status == status &&
           string.Equals(observation.ReceiptVersionOrHash, callback.ReceiptVersionOrHash, StringComparison.Ordinal) &&
           string.Equals(observation.PayloadHash, callback.PayloadHash, StringComparison.Ordinal) &&
           observation.CanonicalJournalId == callback.CanonicalJournalId &&
           string.Equals(observation.SafeOutcomeCode, callback.SafeOutcomeCode, StringComparison.Ordinal) &&
           string.Equals(observation.RecoveryReference, callback.RecoveryReference, StringComparison.Ordinal);

    private static bool IsAllowedTransition(PostingStatus current, PostingStatus next)
        => current == next || current switch
        {
            PostingStatus.PostingPending => next is PostingStatus.RetryPending or PostingStatus.Failed or PostingStatus.Posted,
            PostingStatus.RetryPending => next is PostingStatus.PostingPending or PostingStatus.Failed or PostingStatus.Posted,
            PostingStatus.Failed => next is PostingStatus.RetryPending or PostingStatus.Failed,
            _ => false
        };

    private static bool TryMapStatus(string value, out PostingStatus status)
    {
        status = value switch
        {
            "RetryPending" => PostingStatus.RetryPending,
            "Failed" or "DeadLetter" => PostingStatus.Failed,
            "Posted" => PostingStatus.Posted,
            _ => PostingStatus.NotSubmitted
        };
        return value is "RetryPending" or "Failed" or "DeadLetter" or "Posted";
    }

    private static string Version(byte[] value) => value.Length == 0 ? string.Empty : Convert.ToBase64String(value);

    private static ReceiptPostingStatusResponse ToResponse(Receipt receipt, string? code, string? recovery) =>
        new(receipt.Id, receipt.PostingRequestId, receipt.AuthorizationDecision, receipt.PostingStatus,
            receipt.CanonicalJournalId, code, recovery, receipt.PostingUpdatedAtUtc,
            receipt.AuthorizationDecision == AuthorizationDecision.Authorized && receipt.PostingStatus == PostingStatus.Posted && receipt.CanonicalJournalId.HasValue);
}
