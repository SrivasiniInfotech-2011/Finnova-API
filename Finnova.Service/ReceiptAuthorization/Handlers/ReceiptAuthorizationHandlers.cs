using System.Text.Json;
using Finnova.Models.Contracts.ReceiptAuthorization;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.ReceiptAuthorization.Commands;
using Finnova.Service.ReceiptAuthorization.Domain;
using Finnova.Service.ReceiptAuthorization.Mappers;
using Finnova.Service.ReceiptAuthorization.Ports;
using Finnova.Service.ReceiptAuthorization.Queries;
using MediatR;

namespace Finnova.Service.ReceiptAuthorization.Handlers;

public sealed class GetReceiptAuthorizationReviewPageHandler(IReceiptAuthorizationRepository repository)
    : IRequestHandler<GetReceiptAuthorizationReviewPageQuery, ReceiptAuthorizationPageResponse>
{
    public async Task<ReceiptAuthorizationPageResponse> Handle(GetReceiptAuthorizationReviewPageQuery request, CancellationToken cancellationToken)
    {
        var (items, total) = await repository.GetReviewPageAsync(request.Filter, request.ActorId, cancellationToken);
        return new ReceiptAuthorizationPageResponse(items, total, request.Filter.Page, request.Filter.PageSize);
    }
}

public sealed class GetReceiptAuthorizationReviewHandler(IReceiptAuthorizationRepository repository)
    : IRequestHandler<GetReceiptAuthorizationReviewQuery, ReceiptAuthorizationReviewResponse>
{
    public async Task<ReceiptAuthorizationReviewResponse> Handle(GetReceiptAuthorizationReviewQuery request, CancellationToken cancellationToken) =>
        await repository.GetReviewAsync(request.ReceiptId, request.ActorId, cancellationToken)
        ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
}

public sealed class GetReceiptAuthorizationAuditHandler(IReceiptAuthorizationAuditRepository repository)
    : IRequestHandler<GetReceiptAuthorizationAuditQuery, IReadOnlyList<ReceiptAuthorizationAuditEntryResponse>>
{
    public Task<IReadOnlyList<ReceiptAuthorizationAuditEntryResponse>> Handle(GetReceiptAuthorizationAuditQuery request, CancellationToken cancellationToken) =>
        repository.GetByReceiptIdAsync(request.ReceiptId, cancellationToken);
}

public sealed class GetReceiptPostingStatusHandler(IReceiptAuthorizationRepository repository)
    : IRequestHandler<GetReceiptPostingStatusQuery, ReceiptPostingStatusResponse>
{
    public async Task<ReceiptPostingStatusResponse> Handle(GetReceiptPostingStatusQuery request, CancellationToken cancellationToken)
    {
        var receipt = await repository.GetForDecisionAsync(request.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
        return new ReceiptPostingStatusResponse(receipt.Id, receipt.PostingRequestId, receipt.AuthorizationDecision,
            receipt.PostingStatus, receipt.CanonicalJournalId, receipt.PostingFailureCode, receipt.PostingRecoveryReference,
            receipt.PostingUpdatedAtUtc, receipt.AuthorizationDecision == AuthorizationDecision.Authorized &&
            receipt.PostingStatus == PostingStatus.Posted && receipt.CanonicalJournalId.HasValue);
    }
}

public sealed class GetReceiptTraceHandler(IReceiptAuthorizationAuditRepository repository)
    : IRequestHandler<GetReceiptTraceQuery, ReceiptTraceResponse>
{
    public async Task<ReceiptTraceResponse> Handle(GetReceiptTraceQuery request, CancellationToken cancellationToken) =>
        await repository.GetTraceAsync(request.ReceiptId, request.ActorId, cancellationToken)
        ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
}

public sealed class GetReceiptPrintEligibilityHandler(
    IReceiptAuthorizationRepository repository,
    IReceiptScopePort scopePort)
    : IRequestHandler<GetReceiptPrintEligibilityQuery, ReceiptPrintEligibilityResponse>
{
    public async Task<ReceiptPrintEligibilityResponse> Handle(GetReceiptPrintEligibilityQuery request, CancellationToken cancellationToken)
    {
        var receipt = await repository.GetForDecisionAsync(request.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
        var canPrintScope = await scopePort.CanPrintAsync(request.ActorId, receipt.CompanyId, receipt.BranchId, cancellationToken);
        var gate = ReceiptAuthorizationRules.EvaluatePrint(receipt.AuthorizationDecision, receipt.PostingStatus,
            receipt.CanonicalJournalId, receipt.CanonicalJournalId.HasValue && receipt.PostingFailureCode != "INTEGRITY_MISMATCH",
            receipt.PostingFailureCode == "INTEGRITY_MISMATCH", canPrintScope);
        return ReceiptAuthorizationMapper.Print(receipt.Id, gate.Allowed, gate.ReasonCode, gate.EnglishReason,
            receipt.PostingRequestId, receipt.CanonicalJournalId);
    }
}

public sealed class AuthorizeReceiptHandler(
    IReceiptAuthorizationRepository repository,
    IReceiptAuthorizationRequestRepository requestRepository,
    IReceiptAuthorizationAuditRepository auditRepository,
    IApplicationUnitOfWork unitOfWork,
    IReceiptWorkflowRulePort workflowPort,
    IReceiptAccountBranchPort accountBranchPort,
    IInterBranchConfigurationPort interBranchPort,
    IApprovedJveSubmissionPort jvePort)
    : IRequestHandler<AuthorizeReceiptCommand, ReceiptAuthorizationDecisionResponse>
{
    public async Task<ReceiptAuthorizationDecisionResponse> Handle(AuthorizeReceiptCommand command, CancellationToken cancellationToken)
    {
        var receipt = await repository.GetForDecisionAsync(command.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(command.ReceiptId);
        if (ReceiptAuthorizationRules.IsSelf(receipt.CreatedBy, command.ActorId))
            throw new ReceiptAuthorizationBusinessRuleException(ReceiptAuthorizationMessages.MakerCannotAuthorizeOwnReceipt,
                ReceiptAuthorizationRuleKeys.MakerCannotAuthorizeOwnReceipt);

        var lineContexts = receipt.Lines.OrderBy(x => x.LineNo)
            .Select(x => new ReceiptWorkflowLineContext(x.Id, receipt.CompanyId, receipt.LineOfBusinessId, receipt.BranchId,
                Guid.Empty, receipt.ReceiptType.ToString(), receipt.ReceiptFrom.ToString(), receipt.ValueDate.ToString("yyyy-MM-dd")))
            .ToArray();
        var workflow = await workflowPort.ResolveAsync(receipt.Id, lineContexts, cancellationToken);
        if (!workflow.AuthorizationRequired)
            throw new ReceiptAuthorizationBusinessRuleException("This receipt does not require authorization.", ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);

        var branches = await accountBranchPort.ResolveForAccountsAsync(receipt.Lines.Select(x => x.LoanAccountId).ToArray(), cancellationToken);
        var branchContexts = ReceiptBranchRules.Build(receipt.CompanyId, receipt.BranchId,
            receipt.Lines.OrderBy(x => x.LineNo).Select(x => (x.Id, x.LoanAccountId, x.Amount, x.ComponentCode)).ToArray(),
            branches, receipt.ValueDate.ToString("yyyy-MM-dd"));
        InterBranchContractValidator.Validate(branchContexts, receipt.DocAmount);
        foreach (var context in branchContexts.Where(x => x.Relationship == ReceiptBranchRelationship.InterBranch))
        {
            var configuration = await interBranchPort.ResolveAsync(receipt.CompanyId, context.CollectionBranchId,
                context.AccountBranchId, context.CurrencyCode, workflow.CashflowEventKey ?? string.Empty, cancellationToken);
            ReceiptBranchRules.EnsureInterBranchConfiguration(configuration);
        }

        var payload = new
        {
            receipt.Id, receipt.DocNo, receipt.DocDate, receipt.ValueDate, receipt.CompanyId, receipt.BranchId,
            receipt.CurrencyCode, receipt.DocAmount, receipt.CreatedBy, CheckerId = command.ActorId,
            WorkflowRuleId = workflow.RuleId, workflow.RuleVersion, SchemaVersion = "receipt-authorization-1",
            Lines = branchContexts
        };
        var requestHash = ReceiptAuthorizationPayloadHasher.Hash(payload);
        var prepared = await jvePort.PrepareAsync(receipt.Id, branchContexts.Select(x => new JvePostingLine(x.LineId,
            x.LoanAccountId, x.CollectionBranchId, x.AccountBranchId, x.Relationship, x.Amount, x.CurrencyCode,
            x.ValueDate, x.ComponentCode)).ToArray(), receipt.CompanyId, receipt.BranchId,
            receipt.ValueDate.ToString("yyyy-MM-dd"), "receipt-authorization-1", cancellationToken);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var prior = await requestRepository.GetByClientRequestIdAsync(command.Request.ClientRequestId, cancellationToken);
        if (prior is not null)
        {
            if (!string.Equals(prior.RequestHash, requestHash, StringComparison.Ordinal))
                throw new ReceiptAuthorizationConflictException("The client request id was already used for a different decision.", ReceiptAuthorizationRuleKeys.IdempotencyConflict);
            var replay = JsonSerializer.Deserialize<ReceiptAuthorizationDecisionResponse>(prior.ResponseSnapshotJson);
            if (replay is not null) return replay;
        }

        ReceiptAuthorizationRules.EnsureCanDecide(receipt.AuthorizationDecision, receipt.PostingStatus,
            command.Request.ExpectedVersion, Version(receipt));
        var inserted = await jvePort.InsertReadyRequestAsync(prepared, transaction, cancellationToken);
        var changed = await repository.CompareAndSetDecisionAsync(receipt.Id, command.Request.ExpectedVersion,
            AuthorizationDecision.PendingAuthorization, PostingStatus.NotSubmitted, AuthorizationDecision.Authorized,
            PostingStatus.PostingPending, cancellationToken);
        if (changed != 1)
            throw new ReceiptAuthorizationConflictException("The receipt was changed or already decided. Refresh and retry.", ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);

        var now = DateTime.UtcNow;
        var response = ReceiptAuthorizationMapper.Decision(receipt.Id, AuthorizationDecision.Authorized, PostingStatus.PostingPending,
            command.ActorId, now, command.Request.ExpectedVersion, command.Request.ClientRequestId, inserted.RequestId, null,
            "Receipt authorized; posting is pending.") with { PrintingAllowed = false };
        requestRepository.Add(new ReceiptAuthorizationRequest
        {
            ClientRequestId = command.Request.ClientRequestId, ReceiptId = receipt.Id, Action = ReceiptAuthorizationAction.Authorize,
            ExpectedVersion = command.Request.ExpectedVersion, RequestHash = requestHash, OutcomeStatus = "Authorized",
            AuthorizationDecision = AuthorizationDecision.Authorized, PostingStatus = PostingStatus.PostingPending,
            PostingRequestId = inserted.RequestId, ResponseSnapshotJson = JsonSerializer.Serialize(response), CompletedAtUtc = now
        });
        auditRepository.Add(new ReceiptAuthorizationAuditEntry
        {
            ReceiptId = receipt.Id, EntryKind = ReceiptAuthorizationAuditKind.AuthorizationDecision,
            PriorAuthorizationDecision = AuthorizationDecision.PendingAuthorization, NewAuthorizationDecision = AuthorizationDecision.Authorized,
            PriorPostingStatus = PostingStatus.NotSubmitted, NewPostingStatus = PostingStatus.PostingPending,
            MakerUserId = receipt.CreatedBy, CheckerUserId = command.ActorId, OccurredAtUtc = now,
            ExpectedVersion = command.Request.ExpectedVersion, ClientRequestId = command.Request.ClientRequestId,
            CorrelationId = command.CorrelationId, PostingRequestId = inserted.RequestId,
            SafeOutcomeCode = "AUTHORIZED", Reason = command.Request.DecisionReason, ChangeSummary = "Receipt authorized."
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    private static string Version(Receipt receipt) => receipt.RowVersion.Length == 0 ? string.Empty : Convert.ToBase64String(receipt.RowVersion);
}

public sealed class RejectReceiptHandler(
    IReceiptAuthorizationRepository repository,
    IReceiptAuthorizationRequestRepository requestRepository,
    IReceiptAuthorizationAuditRepository auditRepository,
    IApplicationUnitOfWork unitOfWork)
    : IRequestHandler<RejectReceiptCommand, ReceiptAuthorizationDecisionResponse>
{
    public async Task<ReceiptAuthorizationDecisionResponse> Handle(RejectReceiptCommand command, CancellationToken cancellationToken)
    {
        var receipt = await repository.GetForDecisionAsync(command.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(command.ReceiptId);
        var requestHash = ReceiptAuthorizationPayloadHasher.Hash(new { receipt.Id, command.Request.ClientRequestId,
            command.Request.ExpectedVersion, command.Request.Reason, Action = ReceiptAuthorizationAction.Reject });
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var prior = await requestRepository.GetByClientRequestIdAsync(command.Request.ClientRequestId, cancellationToken);
        if (prior is not null)
        {
            if (!string.Equals(prior.RequestHash, requestHash, StringComparison.Ordinal))
                throw new ReceiptAuthorizationConflictException("The client request id was already used for a different decision.", ReceiptAuthorizationRuleKeys.IdempotencyConflict);
            var replay = JsonSerializer.Deserialize<ReceiptAuthorizationDecisionResponse>(prior.ResponseSnapshotJson);
            if (replay is not null) return replay;
        }
        ReceiptAuthorizationRules.EnsureCanDecide(receipt.AuthorizationDecision, receipt.PostingStatus,
            command.Request.ExpectedVersion, Version(receipt));
        var changed = await repository.CompareAndSetDecisionAsync(receipt.Id, command.Request.ExpectedVersion,
            AuthorizationDecision.PendingAuthorization, PostingStatus.NotSubmitted, AuthorizationDecision.Rejected,
            PostingStatus.NotSubmitted, cancellationToken);
        if (changed != 1)
            throw new ReceiptAuthorizationConflictException("The receipt was changed or already decided. Refresh and retry.", ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);
        var now = DateTime.UtcNow;
        var response = ReceiptAuthorizationMapper.Decision(receipt.Id, AuthorizationDecision.Rejected, PostingStatus.NotSubmitted,
            command.ActorId, now, command.Request.ExpectedVersion, command.Request.ClientRequestId, null, null, command.Request.Reason);
        requestRepository.Add(new ReceiptAuthorizationRequest
        {
            ClientRequestId = command.Request.ClientRequestId, ReceiptId = receipt.Id, Action = ReceiptAuthorizationAction.Reject,
            ExpectedVersion = command.Request.ExpectedVersion, RequestHash = requestHash, OutcomeStatus = "Rejected",
            AuthorizationDecision = AuthorizationDecision.Rejected, PostingStatus = PostingStatus.NotSubmitted,
            ResponseSnapshotJson = JsonSerializer.Serialize(response), CompletedAtUtc = now
        });
        auditRepository.Add(new ReceiptAuthorizationAuditEntry
        {
            ReceiptId = receipt.Id, EntryKind = ReceiptAuthorizationAuditKind.AuthorizationDecision,
            PriorAuthorizationDecision = AuthorizationDecision.PendingAuthorization, NewAuthorizationDecision = AuthorizationDecision.Rejected,
            PriorPostingStatus = PostingStatus.NotSubmitted, NewPostingStatus = PostingStatus.NotSubmitted,
            MakerUserId = receipt.CreatedBy, CheckerUserId = command.ActorId, OccurredAtUtc = now,
            ExpectedVersion = command.Request.ExpectedVersion, ClientRequestId = command.Request.ClientRequestId,
            CorrelationId = command.CorrelationId, SafeOutcomeCode = "REJECTED", Reason = command.Request.Reason,
            ChangeSummary = "Receipt rejected."
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    private static string Version(Receipt receipt) => receipt.RowVersion.Length == 0 ? string.Empty : Convert.ToBase64String(receipt.RowVersion);
}
