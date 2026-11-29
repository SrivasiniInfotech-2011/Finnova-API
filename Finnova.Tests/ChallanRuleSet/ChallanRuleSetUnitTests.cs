using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Exceptions;
using Finnova.Service.ChallanRuleSet.Domain;
using ChallanRuleSetEntity = Finnova.Models.Domain.Entities.ChallanRuleSet;
using Xunit;

namespace Finnova.Tests.ChallanRuleSet;

public sealed class ChallanRuleSetUnitTests
{
    [Fact]
    public void Others_alias_is_canonicalized()
        => Assert.Equal("OTHERS", DraweeBankKeyNormalizer.Normalize("  others "));

    [Fact]
    public void Invalid_key_is_rejected()
        => Assert.Throws<ChallanRuleSetValidationException>(() => DraweeBankKeyNormalizer.Normalize("HDFC-BANK"));

    [Fact]
    public void Explicit_row_wins_over_others()
    {
        var set = new ChallanRuleSetEntity { DepositBankCode = "HDFC", DepositBankAccountId = Guid.NewGuid(), DepositBankNameSnapshot = "HDFC Bank", AccountNumberSnapshot = "1234567890" };
        var explicitRow = new DraweeBankMappingRow { ChallanRuleSetId = set.Id, DraweeBankKey = "HDFC", IsOthers = false };
        var othersRow = new DraweeBankMappingRow { ChallanRuleSetId = set.Id, DraweeBankKey = "OTHERS", IsOthers = true };
        set.DraweeBankRows.Add(explicitRow);
        set.DraweeBankRows.Add(othersRow);
        var result = ChallanRuleSetResolver.Resolve(set, set.DraweeBankRows.ToArray(), "hdfc", DateTime.UtcNow, "test");
        Assert.Equal("HDFC", result.MatchedDraweeBankKey);
        Assert.False(result.UsedOthers);
    }

    [Fact]
    public void Missing_row_fails_closed()
    {
        var set = new ChallanRuleSetEntity { DepositBankCode = "HDFC", DepositBankAccountId = Guid.NewGuid(), DepositBankNameSnapshot = "HDFC Bank", AccountNumberSnapshot = "1234567890" };
        Assert.Throws<ChallanRuleSetConfigurationException>(() => ChallanRuleSetResolver.Resolve(set, Array.Empty<DraweeBankMappingRow>(), "SBI", DateTime.UtcNow, "test"));
    }
}