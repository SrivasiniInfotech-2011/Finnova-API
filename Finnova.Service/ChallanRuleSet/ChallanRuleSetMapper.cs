using Finnova.Models.Contracts.ChallanRuleSets;
using Finnova.Models.Domain.Entities;
using ChallanRuleSetEntity = Finnova.Models.Domain.Entities.ChallanRuleSet;

namespace Finnova.Service.ChallanRuleSet;

public static class ChallanRuleSetMapper
{
    public static ChallanRuleSetResponse ToResponse(this ChallanRuleSetEntity set, string lobName, string locationName)
        => new(set.Id, set.LineOfBusinessId, lobName, set.BranchId, locationName, set.DepositBankCode,
            set.DepositBankAccountId, set.DepositBankNameSnapshot, set.AccountNumberSnapshot, set.IsActive,
            set.EffectiveFrom, set.EffectiveTo, set.RunningRuleVersion,
            set.DraweeBankRows.Where(row => row.IsActive).OrderBy(row => row.DraweeBankKey)
                .Select(row => new ChallanRuleSetRowResponse(row.Id, row.DraweeBankKey, row.IsOthers, row.IsActive)).ToArray(),
            set.CreatedAtUtc, set.UpdatedAtUtc);
}