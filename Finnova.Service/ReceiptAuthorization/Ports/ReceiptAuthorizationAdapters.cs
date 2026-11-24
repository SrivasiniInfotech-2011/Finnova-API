using Finnova.Models.Domain.Exceptions;

namespace Finnova.Service.ReceiptAuthorization.Ports;

public sealed class UnconfiguredReceiptWorkflowRulePort : IReceiptWorkflowRulePort
{
    public Task<WorkflowEvaluationResult> ResolveAsync(Guid receiptId, IReadOnlyList<ReceiptWorkflowLineContext> lines, CancellationToken cancellationToken)
        => throw new ReceiptAuthorizationDependencyException("Receipt workflow rule adapter is not configured.");
}

public sealed class UnconfiguredReceiptAccountBranchPort : IReceiptAccountBranchPort
{
    public Task<IReadOnlyList<AccountBranchContext>> ResolveForAccountsAsync(IReadOnlyList<Guid> loanAccountIds, CancellationToken cancellationToken)
        => throw new ReceiptAuthorizationDependencyException("Receipt account-branch adapter is not configured.");
}

public sealed class UnconfiguredInterBranchConfigurationPort : IInterBranchConfigurationPort
{
    public Task<InterBranchConfigurationResult> ResolveAsync(Guid companyId, Guid collectionBranchId, Guid accountBranchId, string currencyCode, string cashflowEventKey, CancellationToken cancellationToken)
        => throw new ReceiptAuthorizationDependencyException("Inter-branch configuration adapter is not configured.");
}

public sealed class UnconfiguredApprovedJveSubmissionPort : IApprovedJveSubmissionPort
{
    public Task<PreparedJvePostingRequest> PrepareAsync(Guid receiptId, IReadOnlyList<JvePostingLine> lines, Guid companyId,
        Guid collectionBranchId, string valueDate, string schemaVersion, CancellationToken cancellationToken)
        => throw new ReceiptAuthorizationDependencyException("Approved JVE submission adapter is not configured.");

    public Task<JvePostingRequestIdentity> InsertReadyRequestAsync(PreparedJvePostingRequest request, object transaction,
        CancellationToken cancellationToken)
        => throw new ReceiptAuthorizationDependencyException("Approved JVE submission adapter is not configured.");
}

public sealed class UnconfiguredReceiptPostingReconciliationPort : IReceiptPostingReconciliationPort
{
    public Task<JveStatusObservation?> ReadCurrentAsync(Guid postingRequestId, CancellationToken cancellationToken)
        => throw new ReceiptAuthorizationDependencyException("Receipt posting reconciliation adapter is not configured.");
}

public sealed class UnconfiguredReceiptScopePort : IReceiptScopePort
{
    public Task<bool> CanReadAsync(string actorId, Guid companyId, Guid lineOfBusinessId, Guid collectionBranchId, CancellationToken cancellationToken)
        => throw new ReceiptAuthorizationDependencyException("Receipt scope adapter is not configured.");

    public Task<bool> CanDecideAsync(string actorId, Guid companyId, Guid lineOfBusinessId, Guid collectionBranchId, CancellationToken cancellationToken)
        => throw new ReceiptAuthorizationDependencyException("Receipt scope adapter is not configured.");

    public Task<bool> CanPrintAsync(string actorId, Guid companyId, Guid collectionBranchId, CancellationToken cancellationToken)
        => throw new ReceiptAuthorizationDependencyException("Receipt scope adapter is not configured.");
}