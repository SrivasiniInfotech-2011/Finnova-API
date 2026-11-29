namespace Finnova.Models.Contracts.ChallanRuleSets;

public sealed record ChallanRuleSetRowRequest(string DraweeBankKey);
public sealed record CreateChallanRuleSetRequest(Guid LineOfBusinessId, Guid BranchId, string DepositBankCode, bool IsActive, DateOnly EffectiveFrom, DateOnly? EffectiveTo, IReadOnlyList<ChallanRuleSetRowRequest> DraweeBankRows, string IdempotencyKey);
public sealed record UpdateChallanRuleSetRequest(Guid BranchId, string DepositBankCode, bool IsActive, DateOnly EffectiveFrom, DateOnly? EffectiveTo, IReadOnlyList<ChallanRuleSetRowRequest> DraweeBankRows, long ExpectedRuleVersion, string IdempotencyKey);
public sealed record SetChallanRuleSetActiveRequest(long ExpectedRuleVersion, string IdempotencyKey);
public sealed record ChallanRuleSetRowResponse(Guid Id, string DraweeBankKey, bool IsOthers, bool IsActive);
public sealed record ChallanRuleSetResponse(Guid Id, Guid LineOfBusinessId, string LineOfBusinessName, Guid BranchId, string LocationName, string DepositBankCode, Guid DepositBankAccountId, string DepositBankName, string AccountNumber, bool IsActive, DateOnly EffectiveFrom, DateOnly? EffectiveTo, long RunningRuleVersion, IReadOnlyList<ChallanRuleSetRowResponse> DraweeBankRows, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);
public sealed record PagedChallanRuleSetResponse(IReadOnlyList<ChallanRuleSetResponse> Items, int Page, int PageSize, int TotalCount);
public sealed record GetChallanRuleSetsQueryRequest(string? Search, bool? IsActive, int Page, int PageSize);
public sealed record ChallanRuleSetAuditResponse(Guid Id, Guid ChallanRuleSetId, Guid? MappingRowId, string Operation, string? BeforeSnapshot, string? AfterSnapshot, string ChangedBy, DateTime ChangedAtUtc, long RuleVersion);
public sealed record LineOfBusinessOption(Guid Id, string DisplayName, bool IsActive);
public sealed record LocationOption(Guid BranchId, string DisplayName, int Level, bool IsActive);
public sealed record DepositBankCodeOption(string DepositBankCode, Guid DepositBankAccountId, string DepositBankName, string AccountNumber, bool IsActive);
public sealed record ChallanRoutingResolveRequest(Guid LineOfBusinessId, Guid BranchId, Guid DepositBankAccountId, string DraweeBankKey, DateOnly EvaluationDate, string CorrelationId);
public sealed record ChallanRoutingSnapshot(Guid ChallanRuleSetId, long RuleVersion, string MatchedDraweeBankKey, bool UsedOthers, Guid DepositBankAccountId, string DepositBankCode, string DepositBankName, string AccountNumber, string? DepositBankBranch, string? MicrCode, string? GlCode, string? SlCode, DateTime ResolvedAtUtc, string CorrelationId);
