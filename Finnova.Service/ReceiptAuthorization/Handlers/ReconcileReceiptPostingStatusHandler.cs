using Finnova.Models.Contracts.ReceiptAuthorization;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.ReceiptAuthorization.Commands;
using Finnova.Service.ReceiptAuthorization.Mappers;
using MediatR;

namespace Finnova.Service.ReceiptAuthorization.Handlers;

public sealed class ReconcileReceiptPostingStatusHandler(
    IReceiptPostingReconciliationRepository repository,
    IReceiptAuthorizationAuditRepository auditRepository,
    IApplicationUnitOfWork unitOfWork)
    : IRequestHandler<ReconcileReceiptPostingStatusCommand, ReceiptPostingStatusResponse>
{
    public async Task<ReceiptPostingStatusResponse> Handle(ReconcileReceiptPostingStatusCommand command, CancellationToken cancellationToken)
    {
        var callback = command.Request.Callback;
        var receipt = await repository.GetForReconciliationAsync(command.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(command.ReceiptId);
        if (receipt.PostingRequestId != callback.PostingRequestId || receipt.PostingPayloadHash != callback.PayloadHash)
            return await RecordIntegrityAlertAsync(receipt, command, "POSTING_IDENTITY_MISMATCH", cancellationToken);

        if (!TryMapStatus(callback.NewPostingStatus, out var next) ||
            (next == PostingStatus.Posted && !callback.CanonicalJournalId.HasValue))
            return await RecordIntegrityAlertAsync(receipt, command, "POSTING_STATUS_INVALID", cancellationToken);

        if (receipt.PostingStatus == next)
            return ToResponse(receipt, callback.SafeOutcomeCode, callback.RecoveryReference);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var changed = await repository.ApplyStatusCompareAndSetAsync(receipt.Id, callback.PostingRequestId,
            callback.ReceiptVersionOrHash, callback.PayloadHash, receipt.PostingStatus, next, callback.CanonicalJournalId,
            callback.SafeOutcomeCode, callback.RecoveryReference, cancellationToken);
        if (changed != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            var current = await repository.GetForReconciliationAsync(receipt.Id, cancellationToken) ?? receipt;
            return ToResponse(current, current.PostingFailureCode, current.PostingRecoveryReference);
        }

        auditRepository.Add(new Finnova.Models.Domain.Entities.ReceiptAuthorizationAuditEntry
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
        await transaction.CommitAsync(cancellationToken);
        receipt.PostingStatus = next;
        receipt.CanonicalJournalId = callback.CanonicalJournalId;
        receipt.PostingFailureCode = callback.SafeOutcomeCode;
        receipt.PostingRecoveryReference = callback.RecoveryReference;
        return ToResponse(receipt, callback.SafeOutcomeCode, callback.RecoveryReference);
    }

    private async Task<ReceiptPostingStatusResponse> RecordIntegrityAlertAsync(
        Finnova.Models.Domain.Entities.Receipt receipt, ReconcileReceiptPostingStatusCommand command,
        string code, CancellationToken cancellationToken)
    {
        auditRepository.Add(new Finnova.Models.Domain.Entities.ReceiptAuthorizationAuditEntry
        {
            ReceiptId = receipt.Id, EntryKind = ReceiptAuthorizationAuditKind.IntegrityAlert,
            PriorAuthorizationDecision = receipt.AuthorizationDecision, NewAuthorizationDecision = receipt.AuthorizationDecision,
            PriorPostingStatus = receipt.PostingStatus, NewPostingStatus = receipt.PostingStatus, MakerUserId = receipt.CreatedBy,
            OccurredAtUtc = command.Request.Callback.OccurredAtUtc, ExpectedVersion = command.Request.Callback.ReceiptVersionOrHash,
            CorrelationId = command.CorrelationId, PostingRequestId = command.Request.Callback.PostingRequestId,
            SafeOutcomeCode = code, ChangeSummary = "Posting status integrity check failed."
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToResponse(receipt, code, receipt.PostingRecoveryReference);
    }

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

    private static ReceiptPostingStatusResponse ToResponse(Finnova.Models.Domain.Entities.Receipt receipt, string? code, string? recovery) =>
        new(receipt.Id, receipt.PostingRequestId, receipt.AuthorizationDecision, receipt.PostingStatus,
            receipt.CanonicalJournalId, code, recovery, receipt.PostingUpdatedAtUtc,
            receipt.AuthorizationDecision == AuthorizationDecision.Authorized && receipt.PostingStatus == PostingStatus.Posted && receipt.CanonicalJournalId.HasValue);
}
