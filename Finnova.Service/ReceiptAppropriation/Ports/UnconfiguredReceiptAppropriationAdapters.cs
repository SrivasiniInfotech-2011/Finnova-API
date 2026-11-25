using System.Security.Claims;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using LogicAppropriationResolutionStatus = Finnova.Service.AppropriationLogic.Ports.AppropriationResolutionStatus;
using LogicRuleResolver = Finnova.Service.AppropriationLogic.Ports.IAppropriationRuleResolver;

namespace Finnova.Service.ReceiptAppropriation.Ports;

internal sealed class UnconfiguredReceiptContextPort : IReceiptContextPort
{
    public Task<ReceiptContext?> GetAsync(Guid receiptId, CancellationToken ct) => throw MissingDependency();
    public Task<bool> CanAppropriateAsync(ReceiptContext receipt, CancellationToken ct) => throw MissingDependency();
    private static ReceiptAppropriationDependencyException MissingDependency() => new("The authoritative FINNOVA-61 Receipt adapter is not configured.");
}

internal sealed class UnconfiguredPendingDuePort : IPendingDuePort
{
    public Task<IReadOnlyList<PendingDueProjection>> GetEligibleAsync(ReceiptContext receipt, CancellationToken ct) => throw MissingDependency();
    public Task ReserveAsync(IReadOnlyList<DueReservation> reservations, CancellationToken ct) => throw MissingDependency();
    private static ReceiptAppropriationDependencyException MissingDependency() => new("The authoritative Pending Due ledger adapter is not configured.");
}

internal sealed class UnconfiguredAdvanceAccountPort : IAdvanceAccountPort
{
    public Task<AdvanceAccountProjection?> GetActiveAsync(Guid companyId, Guid customerId, CancellationToken ct) =>
        throw new ReceiptAppropriationDependencyException("The authoritative Advance Account adapter is not configured.");
}

internal sealed class UnconfiguredAppropriationScopeResolver : IAppropriationScopeResolver
{
    public Task<AuthorizationScope> ResolveAsync(ClaimsPrincipal user, CancellationToken ct) =>
        throw new ReceiptAppropriationDependencyException("The authoritative authorization scope adapter is not configured.");
    public bool CanAccess(AuthorizationScope scope, ReceiptContext receipt) =>
        throw new ReceiptAppropriationDependencyException("The authoritative authorization scope adapter is not configured.");
}

internal sealed class UnconfiguredAppropriationRuleResolver : IAppropriationRuleResolver
{
    public Task<AppropriationRuleResolutionResult> ResolveAsync(Guid companyId, Guid lineOfBusinessId, CancellationToken ct) =>
        throw new ReceiptAppropriationDependencyException("The authoritative FINNOVA-67 appropriation rule resolver is not configured.");
}

/// <summary>Maps the FINNOVA-67 resolver when its owner contract is supplied.</summary>
internal sealed class AppropriationRuleResolverAdapter(LogicRuleResolver resolver) : IAppropriationRuleResolver
{
    public async Task<AppropriationRuleResolutionResult> ResolveAsync(Guid companyId, Guid lineOfBusinessId, CancellationToken ct)
    {
        var resolved = await resolver.ResolveAsync(companyId, lineOfBusinessId, ct);
        if (resolved.Status != LogicAppropriationResolutionStatus.Resolved || resolved.Resolution is null)
        {
            return new(resolved.Status.ToString(), null, null, null, resolved.ResolverContractVersion, companyId, null, false, null, null, Array.Empty<RuleDetailProjection>(), resolved.ErrorCode);
        }

        var rule = resolved.Resolution.Rule;
        var details = rule.Details.Select(detail => new RuleDetailProjection(
            detail.Id,
            MapDueType(detail.DueType),
            detail.Percentage,
            detail.SequenceNumber,
            detail.CashFlowDueTypeCode)).ToArray();
        return new("Resolved", rule.RuleId, rule.Id, rule.VersionNumber, resolved.ResolverContractVersion, companyId,
            rule.LineOfBusinessId, resolved.Resolution.UsedGlobalFallback, rule.Direction, rule.FullDue, details, null);
    }

    private static CashFlowDueType MapDueType(AppropriationDueType type) => type switch
    {
        AppropriationDueType.Installment => CashFlowDueType.Installment,
        AppropriationDueType.Principal => CashFlowDueType.Principal,
        AppropriationDueType.Interest => CashFlowDueType.Interest,
        AppropriationDueType.Insurance => CashFlowDueType.Insurance,
        AppropriationDueType.Odi => CashFlowDueType.ODI,
        AppropriationDueType.BankCharges => CashFlowDueType.OtherCharges,
        _ => (CashFlowDueType)(int)type
    };
}
