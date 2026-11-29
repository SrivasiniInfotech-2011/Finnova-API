using Finnova.Models.Contracts.ChallanRuleSets;
using Finnova.Models.Domain.Entities;
using ChallanRuleSetEntity = Finnova.Models.Domain.Entities.ChallanRuleSet;
using Finnova.Models.Domain.Exceptions;

namespace Finnova.Service.ChallanRuleSet.Domain;

public static class ChallanRuleSetResolver
{
    public static ChallanRoutingSnapshot Resolve(
        ChallanRuleSetEntity set,
        IReadOnlyCollection<DraweeBankMappingRow> rows,
        string incomingKey,
        DateTime resolvedAtUtc,
        string correlationId)
    {
        if (!set.IsActive)
            throw new ChallanRuleSetConfigurationException("No active challan rule exists for this LOB and Location.");

        var normalized = DraweeBankKeyNormalizer.Normalize(incomingKey);
        var applicable = rows.Where(row => row.IsActive).ToArray();
        var explicitRows = applicable.Where(row => !row.IsOthers && row.DraweeBankKey == normalized).ToArray();
        var candidates = explicitRows.Length > 0
            ? explicitRows
            : applicable.Where(row => row.IsOthers).ToArray();

        if (candidates.Length == 0)
            throw new ChallanRuleSetConfigurationException("No active challan rule exists for this LOB and Location.");
        if (candidates.Length != 1)
            throw new ChallanRuleSetConfigurationException("Multiple active challan rules exist for this LOB and Location.");

        var row = candidates[0];
        return new ChallanRoutingSnapshot(
            set.Id,
            set.RunningRuleVersion,
            row.DraweeBankKey,
            row.IsOthers,
            set.DepositBankAccountId,
            set.DepositBankCode,
            set.DepositBankNameSnapshot,
            set.AccountNumberSnapshot,
            set.DepositBankBranchSnapshot,
            set.MicrCodeSnapshot,
            set.GlCodeSnapshot,
            set.SlCodeSnapshot,
            resolvedAtUtc,
            correlationId);
    }
}