using Microsoft.Extensions.DependencyInjection;

namespace Finnova.Service.ReceiptAppropriation.Ports;

public static class ReceiptAppropriationAdapterRegistration
{
    public static IServiceCollection AddReceiptAppropriationAdapters(this IServiceCollection services)
    {
        // These fail-closed adapters keep the exposed API deterministic until each
        // authoritative owner supplies its production contract. They do not create
        // local receipt, due, rule, Advance Account, or scope data.
        services.AddScoped<IReceiptContextPort, UnconfiguredReceiptContextPort>();
        services.AddScoped<IPendingDuePort, UnconfiguredPendingDuePort>();
        services.AddScoped<IAppropriationRuleResolver, UnconfiguredAppropriationRuleResolver>();
        services.AddScoped<IAdvanceAccountPort, UnconfiguredAdvanceAccountPort>();
        services.AddScoped<IAppropriationScopeResolver, UnconfiguredAppropriationScopeResolver>();
        return services;
    }
}
