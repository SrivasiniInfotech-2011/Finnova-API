using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.DueTransfer;

public sealed record TransferCandidate(
    Guid AccountId, string? AccountDisplay, Guid BranchId, string DaySlabCode, ValueSeverity Severity,
    int OverdueDays, decimal OverdueAmount, string Source, BucketCategory? CategoryOverride);

public sealed record TransferCandidatesResponse(
    Guid LineOfBusinessId, Guid? BranchId, Guid DebtCollectorId, string DebtCollectorCode, string DebtCollectorName,
    int PeriodYear, int PeriodMonth, int TotalCount, decimal TotalAmount,
    List<TransferCandidate> Items, int Page, int PageSize, int TotalPages);

public sealed record TransferTargetOption(Guid Id, string Code, string Name);

public sealed record MoveDuesRequest(
    Guid LineOfBusinessId, Guid? BranchId, Guid FromDebtCollectorId,
    Guid? ToDebtCollectorId, BucketCategory? ToCategory,
    bool SelectAll, List<Guid>? AccountIds, string? Remarks);

public sealed record TransferResponse(
    Guid Id, string IdempotencyKey, Guid LineOfBusinessId, Guid? BranchId,
    Guid FromDebtCollectorId, string? FromDebtCollectorCode, Guid? ToDebtCollectorId, string? ToDebtCollectorCode,
    BucketCategory? ToCategory, int DemandPeriodYear, int DemandPeriodMonth, DateOnly EffectiveDate,
    string Remarks, int AccountCount, decimal TotalAmount, string ActorId, DateTime CreatedAtUtc);

public sealed record TransferLineResponse(
    Guid AccountId, string? AccountDisplay, string? FromDebtCollectorCode, string? ToDebtCollectorCode,
    string? DaySlabCode, int? OverdueDays, decimal? OverdueAmount, string ReasonCode);

public sealed record TransferDetailResponse(TransferResponse Transfer, List<TransferLineResponse> Lines);
