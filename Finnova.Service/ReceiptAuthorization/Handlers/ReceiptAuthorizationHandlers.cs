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

public sealed class GetReceiptAuthorizationReviewPageHandler(
    IReceiptAuthorizationRepository repository,
    IReceiptScopePort scopePort)
    : IRequestHandler<GetReceiptAuthorizationReviewPageQuery, ReceiptAuthorizationPageResponse>
{
    public async Task<ReceiptAuthorizationPageResponse> Handle(GetReceiptAuthorizationReviewPageQuery request, CancellationToken cancellationToken)
    {
        var candidates = await repository.GetReviewScopeCandidatesAsync(request.Filter, cancellationToken);
        var allowed = new HashSet<Guid>();
        foreach (var candidate in candidates)
        {
            if (await scopePort.CanReadAsync(request.ActorId, candidate.CompanyId, candidate.LineOfBusinessId,
                    candidate.CollectionBranchId, cancellationToken))
                allowed.Add(candidate.ReceiptId);
        }

        var (items, total) = await repository.GetReviewPageForReceiptIdsAsync(request.Filter, allowed, cancellationToken);
        return new ReceiptAuthorizationPageResponse(items, total, request.Filter.Page, request.Filter.PageSize);
    }
}

public sealed class GetReceiptAuthorizationReviewHandler(
    IReceiptAuthorizationRepository repository,
    IReceiptScopePort scopePort,
    IReceiptWorkflowRulePort workflowPort,
    IReceiptAccountBranchPort accountBranchPort)
    : IRequestHandler<GetReceiptAuthorizationReviewQuery, ReceiptAuthorizationReviewResponse>
{
    public async Task<ReceiptAuthorizationReviewResponse> Handle(GetReceiptAuthorizationReviewQuery request, CancellationToken cancellationToken)
    {
        var candidate = await repository.GetScopeCandidateAsync(request.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
        if (!await scopePort.CanReadAsync(request.ActorId, candidate.CompanyId, candidate.LineOfBusinessId,
                candidate.CollectionBranchId, cancellationToken))
            throw new ReceiptAuthorizationForbiddenException("You are not authorized to read this receipt.");

        var review = await repository.GetReviewAsync(request.ReceiptId, request.ActorId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
        if (review.AuthorizationDecision != AuthorizationDecision.PendingAuthorization || !review.AuthorizationRequired)
            throw new ReceiptAuthorizationBusinessRuleException("This receipt is not pending authorization.", ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);

        var branches = await accountBranchPort.ResolveForAccountsAsync(review.Lines.Select(x => x.LoanAccountId).ToArray(), cancellationToken);
        var branchContexts = ReceiptBranchRules.Build(candidate.CompanyId, candidate.CollectionBranchId,
            review.Lines.OrderBy(x => x.LineNo).Select(x => (x.LineId, x.LoanAccountId, x.Amount, x.ComponentCode)).ToArray(),
            branches, review.ValueDate.ToString("yyyy-MM-dd"));
        var workflowLines = branchContexts.Select(x => new ReceiptWorkflowLineContext(x.LineId, candidate.CompanyId,
            candidate.LineOfBusinessId, x.CollectionBranchId, x.AccountBranchId, review.ReceiptType, review.ReceiptMode,
            review.ValueDate.ToString("yyyy-MM-dd"))).ToArray();
        var workflow = await workflowPort.ResolveAsync(review.ReceiptId, workflowLines, cancellationToken);
        if (!workflow.AuthorizationRequired || workflow.ConfigurationConflict)
            throw new ReceiptAuthorizationBusinessRuleException("Workflow configuration does not require or cannot safely determine authorization.",
                workflow.ConfigurationConflict ? ReceiptAuthorizationRuleKeys.WorkflowConfigurationConflict : ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);

        var branchByLine = branchContexts.ToDictionary(x => x.LineId);
        var branchByAccount = branches.ToDictionary(x => x.LoanAccountId);
        var lines = review.Lines.Select(line =>
        {
            var branch = branchByLine[line.LineId];
            var accountBranch = branchByAccount[line.LoanAccountId];
            return line with { AccountBranchId = branch.AccountBranchId, AccountBranchCode = accountBranch.AccountBranchCode,
                BranchRelationship = branch.Relationship };
        }).ToArray();
        return review with { WorkflowRuleId = workflow.RuleId, WorkflowRuleVersion = workflow.RuleVersion, Lines = lines };
    }
}

public sealed class GetReceiptAuthorizationAuditHandler(
    IReceiptAuthorizationAuditRepository repository,
    IReceiptAuthorizationRepository receiptRepository,
    IReceiptScopePort scopePort)
    : IRequestHandler<GetReceiptAuthorizationAuditQuery, IReadOnlyList<ReceiptAuthorizationAuditEntryResponse>>
{
    public async Task<IReadOnlyList<ReceiptAuthorizationAuditEntryResponse>> Handle(GetReceiptAuthorizationAuditQuery request, CancellationToken cancellationToken)
    {
        await ReceiptAuthorizationReadScope.EnsureAsync(receiptRepository, scopePort, request.ReceiptId, request.ActorId, cancellationToken);
        return await repository.GetByReceiptIdAsync(request.ReceiptId, cancellationToken);
    }
}

public sealed class GetReceiptPostingStatusHandler(
    IReceiptAuthorizationRepository repository,
    IReceiptScopePort scopePort)
    : IRequestHandler<GetReceiptPostingStatusQuery, ReceiptPostingStatusResponse>
{
    public async Task<ReceiptPostingStatusResponse> Handle(GetReceiptPostingStatusQuery request, CancellationToken cancellationToken)
    {
        var candidate = await repository.GetScopeCandidateAsync(request.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
        if (!await scopePort.CanReadAsync(request.ActorId, candidate.CompanyId, candidate.LineOfBusinessId, candidate.CollectionBranchId, cancellationToken))
            throw new ReceiptAuthorizationForbiddenException("You are not authorized to read this receipt.");
        var receipt = await repository.GetForDecisionAsync(request.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
        return new ReceiptPostingStatusResponse(receipt.Id, receipt.PostingRequestId, receipt.AuthorizationDecision,
            receipt.PostingStatus, receipt.CanonicalJournalId, receipt.PostingFailureCode, receipt.PostingRecoveryReference,
            receipt.PostingUpdatedAtUtc, receipt.AuthorizationDecision == AuthorizationDecision.Authorized &&
            receipt.PostingStatus == PostingStatus.Posted && receipt.CanonicalJournalId.HasValue);
    }
}

public sealed class GetReceiptTraceHandler(
    IReceiptAuthorizationAuditRepository repository,
    IReceiptAuthorizationRepository receiptRepository,
    IReceiptScopePort scopePort)
    : IRequestHandler<GetReceiptTraceQuery, ReceiptTraceResponse>
{
    public async Task<ReceiptTraceResponse> Handle(GetReceiptTraceQuery request, CancellationToken cancellationToken)
    {
        await ReceiptAuthorizationReadScope.EnsureAsync(receiptRepository, scopePort, request.ReceiptId, request.ActorId, cancellationToken);
        return await repository.GetTraceAsync(request.ReceiptId, request.ActorId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
    }
}

internal static class ReceiptAuthorizationReadScope
{
    public static async Task EnsureAsync(IReceiptAuthorizationRepository repository, IReceiptScopePort scopePort,
        Guid receiptId, string actorId, CancellationToken cancellationToken)
    {
        var candidate = await repository.GetScopeCandidateAsync(receiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(receiptId);
        if (!await scopePort.CanReadAsync(actorId, candidate.CompanyId, candidate.LineOfBusinessId, candidate.CollectionBranchId, cancellationToken))
            throw new ReceiptAuthorizationForbiddenException("You are not authorized to read this receipt.");
    }
}

public sealed class GetReceiptPrintEligibilityHandler(
    IReceiptAuthorizationRepository repository,
    IReceiptScopePort scopePort)
    : IRequestHandler<GetReceiptPrintEligibilityQuery, ReceiptPrintEligibilityResponse>
{
    public async Task<ReceiptPrintEligibilityResponse> Handle(GetReceiptPrintEligibilityQuery request, CancellationToken cancellationToken)
    {
        var candidate = await repository.GetScopeCandidateAsync(request.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
        if (!await scopePort.CanPrintAsync(request.ActorId, candidate.CompanyId, candidate.CollectionBranchId, cancellationToken))
            throw new ReceiptAuthorizationForbiddenException("You are not authorized to print this receipt.");

        var receipt = await repository.GetForDecisionAsync(request.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(request.ReceiptId);
        var gate = ReceiptAuthorizationRules.EvaluatePrint(receipt.AuthorizationDecision, receipt.PostingStatus,
            receipt.CanonicalJournalId, receipt.PrintingUnlockedAtUtc.HasValue && receipt.PostingFailureCode != "INTEGRITY_MISMATCH",
            receipt.PostingFailureCode == "INTEGRITY_MISMATCH", true);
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
    IApprovedJveSubmissionPort jvePort,
    IReceiptScopePort scopePort)
    : IRequestHandler<AuthorizeReceiptCommand, ReceiptAuthorizationDecisionResponse>
{
    public async Task<ReceiptAuthorizationDecisionResponse> Handle(AuthorizeReceiptCommand command, CancellationToken cancellationToken)
    {
        var receipt = await repository.GetForDecisionAsync(command.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(command.ReceiptId);
        if (!await scopePort.CanDecideAsync(command.ActorId, receipt.CompanyId, receipt.LineOfBusinessId, receipt.BranchId, cancellationToken))
            throw new ReceiptAuthorizationForbiddenException("You are not authorized to decide this receipt.");
        if (ReceiptAuthorizationRules.IsSelf(receipt.CreatedBy, command.ActorId))
            throw new ReceiptAuthorizationBusinessRuleException(ReceiptAuthorizationMessages.MakerCannotAuthorizeOwnReceipt,
                ReceiptAuthorizationRuleKeys.MakerCannotAuthorizeOwnReceipt);

        var branches = await accountBranchPort.ResolveForAccountsAsync(receipt.Lines.Select(x => x.LoanAccountId).ToArray(), cancellationToken);
        var branchContexts = ReceiptBranchRules.Build(receipt.CompanyId, receipt.BranchId,
            receipt.Lines.OrderBy(x => x.LineNo).Select(x => (x.Id, x.LoanAccountId, x.Amount, x.ComponentCode)).ToArray(),
            branches, receipt.ValueDate.ToString("yyyy-MM-dd"));
        InterBranchContractValidator.Validate(branchContexts, receipt.DocAmount);

        var lineContexts = branchContexts.Select(x => new ReceiptWorkflowLineContext(x.LineId, receipt.CompanyId,
            receipt.LineOfBusinessId, x.CollectionBranchId, x.AccountBranchId, receipt.ReceiptType.ToString(),
            receipt.ReceiptFrom.ToString(), receipt.ValueDate.ToString("yyyy-MM-dd"))).ToArray();
        var workflow = await workflowPort.ResolveAsync(receipt.Id, lineContexts, cancellationToken);
        if (!workflow.AuthorizationRequired || workflow.ConfigurationConflict)
            throw new ReceiptAuthorizationBusinessRuleException(
                workflow.ConfigurationConflict
                    ? "Workflow configuration is conflicting."
                    : "This receipt does not require authorization.",
                workflow.ConfigurationConflict
                    ? ReceiptAuthorizationRuleKeys.WorkflowConfigurationConflict
                    : ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);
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
        var now = DateTime.UtcNow;
        var changed = await repository.CompareAndSetDecisionAsync(receipt.Id, command.Request.ExpectedVersion,
            AuthorizationDecision.PendingAuthorization, PostingStatus.NotSubmitted, AuthorizationDecision.Authorized,
            PostingStatus.PostingPending, command.ActorId, now, command.Request.DecisionReason, workflow.RuleId,
            workflow.RuleVersion, inserted.RequestId, prepared.SchemaVersion, prepared.PayloadHash, cancellationToken);
        if (changed != 1)
            throw new ReceiptAuthorizationConflictException("The receipt was changed or already decided. Refresh and retry.",
                ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);
        var response = ReceiptAuthorizationMapper.Decision(receipt.Id, AuthorizationDecision.Authorized, PostingStatus.PostingPending,
            command.ActorId, now, command.Request.ExpectedVersion, command.Request.ClientRequestId, inserted.RequestId, null,
            "Receipt authorized; posting is pending.") with { PrintingAllowed = false };
        var requestRecord = new ReceiptAuthorizationRequest
        {
            ClientRequestId = command.Request.ClientRequestId, ReceiptId = receipt.Id, Action = ReceiptAuthorizationAction.Authorize,
            ExpectedVersion = command.Request.ExpectedVersion, RequestHash = requestHash, OutcomeStatus = "Authorized",
            AuthorizationDecision = AuthorizationDecision.Authorized, PostingStatus = PostingStatus.PostingPending,
            PostingRequestId = inserted.RequestId, ResponseSnapshotJson = string.Empty, CompletedAtUtc = now
        };
        requestRepository.Add(requestRecord);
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
        var updated = await repository.GetForDecisionAsync(receipt.Id, cancellationToken)
            ?? throw new ReceiptAuthorizationConflictException("The receipt could not be reloaded after authorization.", ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);
        response = response with { ExpectedVersion = Version(updated) };
        requestRecord.ResponseSnapshotJson = JsonSerializer.Serialize(response);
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
    IApplicationUnitOfWork unitOfWork,
    IReceiptScopePort scopePort)
    : IRequestHandler<RejectReceiptCommand, ReceiptAuthorizationDecisionResponse>
{
    public async Task<ReceiptAuthorizationDecisionResponse> Handle(RejectReceiptCommand command, CancellationToken cancellationToken)
    {
        var receipt = await repository.GetForDecisionAsync(command.ReceiptId, cancellationToken)
            ?? throw ReceiptAuthorizationNotFoundException.ForReceipt(command.ReceiptId);
        if (!await scopePort.CanDecideAsync(command.ActorId, receipt.CompanyId, receipt.LineOfBusinessId, receipt.BranchId, cancellationToken))
            throw new ReceiptAuthorizationForbiddenException("You are not authorized to decide this receipt.");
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
        var now = DateTime.UtcNow;
        var changed = await repository.CompareAndSetDecisionAsync(receipt.Id, command.Request.ExpectedVersion,
            AuthorizationDecision.PendingAuthorization, PostingStatus.NotSubmitted, AuthorizationDecision.Rejected,
            PostingStatus.NotSubmitted, command.ActorId, now, command.Request.Reason, null, null, null, null, null, cancellationToken);
        if (changed != 1)
            throw new ReceiptAuthorizationConflictException("The receipt was changed or already decided. Refresh and retry.", ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);
        var response = ReceiptAuthorizationMapper.Decision(receipt.Id, AuthorizationDecision.Rejected, PostingStatus.NotSubmitted,
            command.ActorId, now, command.Request.ExpectedVersion, command.Request.ClientRequestId, null, null, command.Request.Reason);
        var requestRecord = new ReceiptAuthorizationRequest
        {
            ClientRequestId = command.Request.ClientRequestId, ReceiptId = receipt.Id, Action = ReceiptAuthorizationAction.Reject,
            ExpectedVersion = command.Request.ExpectedVersion, RequestHash = requestHash, OutcomeStatus = "Rejected",
            AuthorizationDecision = AuthorizationDecision.Rejected, PostingStatus = PostingStatus.NotSubmitted,
            ResponseSnapshotJson = string.Empty, CompletedAtUtc = now
        };
        requestRepository.Add(requestRecord);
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
        var updated = await repository.GetForDecisionAsync(receipt.Id, cancellationToken)
            ?? throw new ReceiptAuthorizationConflictException("The receipt could not be reloaded after rejection.", ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);
        response = response with { ExpectedVersion = Version(updated) };
        requestRecord.ResponseSnapshotJson = JsonSerializer.Serialize(response);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    private static string Version(Receipt receipt) => receipt.RowVersion.Length == 0 ? string.Empty : Convert.ToBase64String(receipt.RowVersion);
}
