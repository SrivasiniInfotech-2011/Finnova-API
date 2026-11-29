using Finnova.Models.Contracts.ChallanRuleSets;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.ChallanRuleSet.Domain;

namespace Finnova.Service.ChallanRuleSet;

public sealed class ChallanRoutingResolverService(IChallanRuleSetRepository repository) : IChallanRoutingResolver
{
    public async Task<ChallanRoutingSnapshot> ResolveAsync(ChallanRoutingResolveRequest request, CancellationToken cancellationToken = default)
    {
        var candidates = await repository.GetActiveForResolutionAsync(request.LineOfBusinessId, request.BranchId, request.DepositBankAccountId, request.EvaluationDate, cancellationToken);
        if (candidates.Count == 0)
            throw new ChallanRuleSetConfigurationException("No active challan rule exists for this LOB and Location.");
        if (candidates.Count != 1)
            throw new ChallanRuleSetConfigurationException("Multiple active challan rules exist for this LOB and Location.");
        var set = candidates[0];
        return ChallanRuleSetResolver.Resolve(set, set.DraweeBankRows.ToArray(), request.DraweeBankKey, DateTime.UtcNow, request.CorrelationId);
    }
}
