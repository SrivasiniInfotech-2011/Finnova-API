using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Contracts.DebtCollectorMaster;
using Finnova.Models.Domain.Enums;
using Finnova.Service.CollectorMaster.Rules;
using Xunit;

namespace Finnova.Tests.Unit;

public class DebtCollectorMasterRulesTests
{
    private static readonly Guid Lob = Guid.NewGuid();
    private static readonly Guid Branch = Guid.NewGuid();

    [Theory]
    [InlineData("DC01", true)]
    [InlineData("dc-01_a", true)]
    [InlineData("", false)]
    [InlineData("TOOLONG12345", false)]
    [InlineData("DC 01", false)]
    public void Code_Rules(string code, bool ok) => Assert.Equal(ok, DebtCollectorMasterRules.IsValidCode(code));

    [Fact]
    public void Code_IsStoredUpperCaseTrimmed() => Assert.Equal("DC01", DebtCollectorMasterRules.NormalizeCode("  dc01 "));

    [Theory]
    [InlineData(DebtCollectorScopeMode.Company, false, false, true)]
    [InlineData(DebtCollectorScopeMode.Company, true, false, false)]
    [InlineData(DebtCollectorScopeMode.Lob, true, false, true)]
    [InlineData(DebtCollectorScopeMode.Lob, true, true, false)]
    [InlineData(DebtCollectorScopeMode.Branch, false, true, true)]
    [InlineData(DebtCollectorScopeMode.Branch, true, true, false)]
    [InlineData(DebtCollectorScopeMode.LobBranch, true, true, true)]
    [InlineData(DebtCollectorScopeMode.LobBranch, true, false, false)]
    public void Scope_MustMatchMode(DebtCollectorScopeMode mode, bool hasLob, bool hasBranch, bool ok)
    {
        var error = DebtCollectorMasterRules.ValidateScope(mode, hasLob ? Lob : null, hasBranch ? Branch : null);
        Assert.Equal(ok, error is null);
    }

    [Theory]
    [InlineData(202612, true)]
    [InlineData(202613, false)]
    [InlineData(202600, false)]
    [InlineData(2026, false)]          // yearly entry
    [InlineData(20261, false)]
    [InlineData(199912, false)]
    public void Period_MustBeMonthly(int period, bool ok) => Assert.Equal(ok, DebtCollectorMasterRules.IsValidPeriod(period));

    [Fact]
    public void Targets_RejectBadPeriodDuplicatesAndRates()
    {
        var rows = new List<DebtCollectorTargetDto>
        {
            new(2026, null, 100, 2, null),                // yearly
            new(202612, null, 100, 2, null),
            new(202612, null, 200, 120, 5),               // duplicate, commission over 100
            new(202611, null, -1, 2, null),               // negative target
        };
        var errors = DebtCollectorMasterRules.ValidateTargets(rows, null);
        Assert.Contains(DebtCollectorMasterRules.PeriodMessage, errors);
        Assert.Contains(errors, e => e.Contains("more than once"));
        Assert.Contains(errors, e => e.Contains("Commission %"));
        Assert.Contains(errors, e => e.Contains("Target amount"));
    }

    [Fact]
    public void Targets_ValidSetHasNoErrors() =>
        Assert.Empty(DebtCollectorMasterRules.ValidateTargets(new List<DebtCollectorTargetDto>
        { new(202611, null, 1_000_000, 2.5m, null), new(202612, null, 1_200_000, 2.5m, 1) }, null));

    [Fact]
    public void Targets_RowLobMustMatchCollectorLob()
    {
        var errors = DebtCollectorMasterRules.ValidateTargets(
            new List<DebtCollectorTargetDto> { new(202612, Guid.NewGuid(), 1, 1, null) }, Lob);
        Assert.Single(errors);
    }

    // Feature: debt-collector-master, Property 1: Covers is true exactly when each non-blank field equals the account's.
    [Property(MaxTest = 100)]
    public Property Covers_MatchesDefinition(byte cLob, byte cBranch, byte aLob, byte aBranch)
    {
        Guid? G(byte b) => b % 4 == 0 ? null : new Guid(b, 0, 0, new byte[8]);   // 0 means blank
        var accountLob = new Guid(aLob % 3 + 1, 0, 0, new byte[8]);
        var accountBranch = new Guid(aBranch % 3 + 1, 0, 0, new byte[8]);
        var collectorLob = G((byte)(cLob % 4 == 0 ? 0 : cLob % 3 + 1));
        var collectorBranch = G((byte)(cBranch % 4 == 0 ? 0 : cBranch % 3 + 1));

        var expected = (collectorLob is null || collectorLob == accountLob)
                       && (collectorBranch is null || collectorBranch == accountBranch);
        return (DebtCollectorScope.Covers(collectorLob, collectorBranch, accountLob, accountBranch) == expected).ToProperty();
    }
}
