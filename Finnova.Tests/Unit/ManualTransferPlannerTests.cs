using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Service.CollectorMaster.Rules;
using Finnova.Service.DueTransfer;
using Xunit;

namespace Finnova.Tests.Unit;

public class ManualTransferPlannerTests
{
    private static Guid G(int n) => new(n, 0, 0, new byte[8]);
    private static readonly Guid Lob = G(1), BranchA = G(2), BranchB = G(3), From = G(10), To = G(11), Other = G(12);

    private static TransferAccount Acct(int n, Guid? branch = null, string slab = "B1") =>
        new(G(100 + n), G(200 + n), Lob, branch ?? BranchA, null, From, slab, 1_000m);

    private static Dictionary<Guid, TransferCollector> Collectors(params TransferCollector[] c) => c.ToDictionary(x => x.Id);

    [Fact]
    public void ToCollector_CoveredAccounts_AreMoved()
    {
        var plan = ManualTransferPlanner.PlanToCollector(
            new[] { Acct(1), Acct(2) }, To, Collectors(new TransferCollector(To, Lob, BranchA)));
        Assert.True(plan.IsValid);
        Assert.Equal(2, plan.Moves.Count);
        Assert.All(plan.Moves, m => Assert.Equal(AssignmentReasonCodes.ManualTransfer, m.ReasonCode));
    }

    [Fact]
    public void ToCollector_OutsideScope_IsRejectedNamingAccounts()
    {
        var plan = ManualTransferPlanner.PlanToCollector(
            new[] { Acct(1, BranchB) }, To, Collectors(new TransferCollector(To, Lob, BranchA)));
        Assert.False(plan.IsValid);
        Assert.Contains("does not cover", plan.Errors[0]);
    }

    [Fact]
    public void ToCollector_SameAsSource_OrInactive_IsRejected()
    {
        Assert.False(ManualTransferPlanner.PlanToCollector(
            new[] { Acct(1) }, From, Collectors(new TransferCollector(From, null, null))).IsValid);
        Assert.False(ManualTransferPlanner.PlanToCollector(new[] { Acct(1) }, To, Collectors()).IsValid);
    }

    private static readonly Dictionary<string, BucketCategory> Slabs = new() { ["B1"] = BucketCategory.Legal, ["B2"] = BucketCategory.Dlinq };

    [Fact]
    public void ToCategory_PicksLowestLoadRuleOfThatCategory()
    {
        var rules = new[]
        {
            new TransferRule(G(1001), "R1", To, "B1", null, null, null, 100),
            new TransferRule(G(1002), "R2", Other, "B1", null, null, null, 100),
            new TransferRule(G(1003), "R3", Other, "B2", null, null, null, 1),   // wrong category, ignored
        };
        var collectors = Collectors(new TransferCollector(To, null, null), new TransferCollector(Other, null, null));
        var plan = ManualTransferPlanner.PlanToCategory(
            new[] { Acct(1), Acct(2) }, BucketCategory.Legal, rules, Slabs, collectors,
            new Dictionary<Guid, int> { [To] = 5 });

        Assert.True(plan.IsValid);
        Assert.All(plan.Moves, m => Assert.Equal(Other, m.ToCollectorId));   // To has the heavier load
        Assert.All(plan.Moves, m => Assert.Equal(AssignmentReasonCodes.ManualCategory, m.ReasonCode));
    }

    [Fact]
    public void ToCategory_WithoutAnyRule_IsNotPossible()
    {
        var plan = ManualTransferPlanner.PlanToCategory(
            new[] { Acct(1) }, BucketCategory.Repos, Array.Empty<TransferRule>(), Slabs,
            Collectors(new TransferCollector(To, null, null)), new Dictionary<Guid, int>());
        Assert.True(plan.CategoryNotPossible);
        Assert.Equal(ManualTransferPlanner.CategoryNotPossibleMessage, plan.Errors[0]);
    }

    [Fact]
    public void ToCategory_SkipsTheSourceCollector()
    {
        var rules = new[] { new TransferRule(G(1001), "R1", From, "B1", null, null, null, 1) };
        var plan = ManualTransferPlanner.PlanToCategory(
            new[] { Acct(1) }, BucketCategory.Legal, rules, Slabs,
            Collectors(new TransferCollector(From, null, null)), new Dictionary<Guid, int>());
        Assert.True(plan.CategoryNotPossible);
    }

    // Feature: debt-collector-dues-reassignment, Property 1: scope and completeness of category plans.
    [Property(MaxTest = 100)]
    public Property CategoryPlan_StaysInScope_AndMovesEveryAccount(int seed)
    {
        var rnd = new System.Random(seed);
        var branches = new[] { BranchA, BranchB };
        var collectors = Enumerable.Range(0, 4).Select(i => new TransferCollector(
            G(20 + i), rnd.Next(2) == 0 ? null : Lob, rnd.Next(3) == 0 ? null : branches[rnd.Next(2)])).ToList();
        var rules = collectors.Select((c, i) => new TransferRule(
            G(2000 + i), $"R{i}", c.Id, rnd.Next(2) == 0 ? "B1" : "B2", null, rnd.Next(3) == 0 ? null : branches[rnd.Next(2)],
            null, rnd.Next(1, 5))).ToList();
        var accounts = Enumerable.Range(1, 30).Select(i => Acct(i, branches[rnd.Next(2)])).ToList();

        var plan = ManualTransferPlanner.PlanToCategory(
            accounts, BucketCategory.Legal, rules, Slabs, collectors.ToDictionary(c => c.Id), new Dictionary<Guid, int>());

        if (!plan.IsValid) return true.ToProperty();                 // "not possible" is allowed; only valid plans are checked
        var byId = collectors.ToDictionary(c => c.Id);
        var inScope = plan.Moves.All(m =>
            DebtCollectorScope.Covers(byId[m.ToCollectorId].LobId, byId[m.ToCollectorId].BranchId, m.Account.LobId, m.Account.BranchId));
        return (inScope && plan.Moves.Count == accounts.Count).ToProperty();
    }
}
