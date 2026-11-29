using Finnova.Models.Contracts.ChallanRuleSets;

namespace Finnova.Models.Contracts.ChallanRuleSets;

public interface IChallanRoutingResolver
{
    Task<ChallanRoutingSnapshot> ResolveAsync(
        ChallanRoutingResolveRequest request,
        CancellationToken cancellationToken = default);
}