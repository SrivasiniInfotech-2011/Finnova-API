using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Domain.Entities;
using Finnova.Service.ChallanRuleSet.Domain;
using ChallanRuleSetEntity = Finnova.Models.Domain.Entities.ChallanRuleSet;

namespace Finnova.Tests.ChallanRuleSet;

public sealed class ChallanRuleSetPropertyTests
{
    // Feature: challan-rule-engine-deposit-bank-mapping, Property 1: Key normalization is idempotent
    [Property(MaxTest = 100)]
    public Property Key_normalization_is_idempotent(NonEmptyString value)
    {
        var candidate = new string(value.Get.Where(char.IsLetterOrDigit).ToArray());
        if (candidate.Length == 0) return true.ToProperty();
        var once = DraweeBankKeyNormalizer.Normalize(candidate);
        return (once == DraweeBankKeyNormalizer.Normalize(once)).ToProperty();
    }

    // Feature: challan-rule-engine-deposit-bank-mapping, Property 3: Explicit mapping precedes OTHERS fallback
    [Property(MaxTest = 100)]
    public Property Explicit_mapping_precedes_others(PositiveInt seed)
    {
        var key = $"BANK{seed.Get}";
        var set = new ChallanRuleSetEntity { DepositBankCode = "HDFC", DepositBankAccountId = Guid.NewGuid(), DepositBankNameSnapshot = "HDFC Bank", AccountNumberSnapshot = "1234567890" };
        set.DraweeBankRows.Add(new DraweeBankMappingRow { ChallanRuleSetId = set.Id, DraweeBankKey = key });
        set.DraweeBankRows.Add(new DraweeBankMappingRow { ChallanRuleSetId = set.Id, DraweeBankKey = "OTHERS", IsOthers = true });
        var result = ChallanRuleSetResolver.Resolve(set, set.DraweeBankRows.ToArray(), key.ToLowerInvariant(), DateTime.UtcNow, "pbt");
        return (!result.UsedOthers && result.MatchedDraweeBankKey == key).ToProperty();
    }
}