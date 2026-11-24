using Finnova.Models.Contracts.ReceiptAuthorization;
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.ReceiptAuthorization.Ports;

public sealed record ReceiptWorkflowLineContext(Guid LineId, Guid CompanyId, Guid LineOfBusinessId, Guid CollectionBranchId, Guid AccountBranchId, string ReceiptType, string ReceiptFrom, string ValueDate);
public sealed record WorkflowEvaluationResult(bool AuthorizationRequired, Guid? RuleId, string? RuleVersion, int? Precedence, string? CashflowEventKey, string EvaluatedScope, string EnglishReason, bool ConfigurationConflict);
public sealed record AccountBranchContext(Guid LineId, Guid LoanAccountId, Guid CompanyId, Guid CollectionBranchId, Guid AccountBranchId, string AccountBranchCode, bool IsActiveLevelFive);
public sealed record InterBranchConfigurationResult(bool Found, bool Ambiguous, string? ConfigurationReference, string? FailureReason);
public sealed record JvePostingLine(Guid LineId, Guid LoanAccountId, Guid CollectionBranchId, Guid AccountBranchId, ReceiptBranchRelationship BranchRelationship, decimal Amount, string CurrencyCode, string ValueDate, string ComponentCode);
public sealed record PreparedJvePostingRequest(Guid RequestId, string SourceSystem, string EventType, string RuleKey, string SchemaVersion, Guid CompanyId, Guid CollectionBranchId, string ValueDate, string CurrencyCode, string PayloadJson, string PayloadHash);
public sealed record JvePostingRequestIdentity(Guid RequestId, string SchemaVersion, string PayloadHash);
public sealed record JveStatusObservation(Guid RequestId, string ReceiptVersionOrHash, string PayloadHash, PostingStatus Status, Guid? CanonicalJournalId, string? SafeOutcomeCode, string? RecoveryReference, DateTime OccurredAtUtc);

public interface IReceiptWorkflowRulePort
{
    Task<WorkflowEvaluationResult> ResolveAsync(Guid receiptId, IReadOnlyList<ReceiptWorkflowLineContext> lines, CancellationToken cancellationToken);
}

public interface IReceiptAccountBranchPort
{
    Task<IReadOnlyList<AccountBranchContext>> ResolveForAccountsAsync(IReadOnlyList<Guid> loanAccountIds, CancellationToken cancellationToken);
}

public interface IInterBranchConfigurationPort
{
    Task<InterBranchConfigurationResult> ResolveAsync(Guid companyId, Guid collectionBranchId, Guid accountBranchId, string currencyCode, string cashflowEventKey, CancellationToken cancellationToken);
}

public interface IApprovedJveSubmissionPort
{
    Task<PreparedJvePostingRequest> PrepareAsync(Guid receiptId, IReadOnlyList<JvePostingLine> lines, Guid companyId, Guid collectionBranchId, string valueDate, string schemaVersion, CancellationToken cancellationToken);
    Task<JvePostingRequestIdentity> InsertReadyRequestAsync(PreparedJvePostingRequest request, object transaction, CancellationToken cancellationToken);
}

public interface IReceiptPostingReconciliationPort
{
    Task<JveStatusObservation?> ReadCurrentAsync(Guid postingRequestId, CancellationToken cancellationToken);
}

public interface IReceiptScopePort
{
    Task<bool> CanReadAsync(string actorId, Guid companyId, Guid lineOfBusinessId, Guid collectionBranchId, CancellationToken cancellationToken);
    Task<bool> CanDecideAsync(string actorId, Guid companyId, Guid lineOfBusinessId, Guid collectionBranchId, CancellationToken cancellationToken);
    Task<bool> CanPrintAsync(string actorId, Guid companyId, Guid collectionBranchId, CancellationToken cancellationToken);
}