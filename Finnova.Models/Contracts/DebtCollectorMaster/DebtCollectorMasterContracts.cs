using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.DebtCollectorMaster;

public sealed record DebtCollectorTargetDto(
    int Period, Guid? LineOfBusinessId, decimal TargetAmount, decimal CommissionPercent, decimal? SpecialCommissionPercent);

public sealed record CreateDebtCollectorRequest(
    string Code, Guid EntityId, DebtCollectorType CollectorType, Guid? UserAccountId,
    string? Name, string? Address, Guid? LineOfBusinessId, Guid? BranchId,
    Guid? NextLevelUserId, Guid? SuperLevelUserId, List<DebtCollectorTargetDto>? Targets);

public sealed record UpdateDebtCollectorRequest(
    Guid EntityId, Guid? UserAccountId, string? Name, string? Address, Guid? LineOfBusinessId, Guid? BranchId,
    Guid? NextLevelUserId, Guid? SuperLevelUserId, List<DebtCollectorTargetDto>? Targets);

public sealed record DebtCollectorTargetResponse(
    Guid Id, int Period, Guid? LineOfBusinessId, decimal TargetAmount, decimal CommissionPercent, decimal? SpecialCommissionPercent);

public sealed record DebtCollectorResponse(
    Guid Id, string Code, Guid EntityId, string EntityCode, string EntityName, DebtCollectorType CollectorType,
    Guid? UserAccountId, string Name, string? Address, Guid? LineOfBusinessId, Guid? BranchId,
    Guid? NextLevelUserId, Guid? SuperLevelUserId, bool IsActive, DateTime CreatedAtUtc, DateTime UpdatedAtUtc,
    List<DebtCollectorTargetResponse> Targets);

public sealed record DebtCollectorAuditResponse(
    Guid Id, Guid CollectorId, string Action, string? OldValues, string? NewValues,
    string Summary, string ChangedBy, DateTime ChangedAtUtc);

public sealed record MasterOption(Guid Id, string Code, string Label);

public sealed record DebtCollectorMasterReferencesResponse(
    List<MasterOption> Entities, List<MasterOption> Users, List<MasterOption> LinesOfBusiness,
    List<MasterOption> Branches, string ScopeMode);
