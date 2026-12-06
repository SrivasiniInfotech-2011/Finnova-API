using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Service.AgingBucket.Resolution;
using Finnova.Service.DebtCollection.Engine;
using Xunit;

namespace Finnova.Tests.Unit;

public class DebtCollectorAllocationEngineTests
{
    private static readonly DebtCollectorAllocationEngine Engine = new();
    private static readonly Guid Lob = new(1, 0, 0, new byte[8]);
    private static readonly Guid BranchA = new(2, 0, 0, new byte[8]);
    private static readonly Guid BranchB = new(3, 0, 0, new byte[8]);
    private static readonly Guid C1 = new(11, 0, 0, new byte[8]);
    private static readonly Guid C2 = new(12, 0, 0, new byte[8]);
    private static readonly Guid C3 = new(13, 0, 0, new byte[8]);
    private static readonly IReadOnlyDictionary<Guid, CurrentAssignmentView> NoCurrent = new Dictionary<Guid, CurrentAssignmentView>();
    private static readonly IReadOnlyDictionary<Guid, int> NoLoad = new Dictionary<Guid, int>();

    private static AgingBucketSnapshot Snapshot() => AgingBucketSnapshot.From(new AgingBucketConfig
    {
        VersionNumber = 1, IsCurrent = true,
        DaySlabs =
        {
            new AgingDaySlab { Code = "B1", FromDay = 0, ToDay = 30, Category = BucketCategory.Dlinq },
            new AgingDaySlab { Code = "B2", FromDay = 31, ToDay = 90, Category = BucketCategory.Dlinq },
            new AgingDaySlab { Code = "B3", FromDay = 91, ToDay = 999, Category = BucketCategory.Legal },
        },
        ValueSlabs =
        {
            new AgingValueSlab { Severity = ValueSeverity.Low, FromValue = 0, ToValue = 10_000 },
            new AgingValueSlab { Severity = ValueSeverity.Medium, FromValue = 10_001, ToValue = 50_000 },
            new AgingValueSlab { Severity = ValueSeverity.High, FromValue = 50_001, ToValue = 200_000 },
            new AgingValueSlab { Severity = ValueSeverity.VeryHigh, FromValue = 200_001, ToValue = null },
        },
    });

    private static OverdueAccount Account(int n, int days = 10, decimal amount = 5_000m, Guid? branch = null) =>
        new(new Guid(100 + n, 0, 0, new byte[8]), Guid.Empty, branch ?? BranchA, Lob, days, amount, 2026, 12);

    private static AllocationRuleView Rule(string code, Guid collector, string slab = "B1", ValueSeverity? sev = null,
        Guid? branch = null, Guid? lob = null, int priority = 100, int? cap = null) =>
        new(Guid.NewGuid(), code, collector, slab, sev, lob, branch, priority, cap);

    private static IReadOnlyList<AllocationDecision> Run(
        IReadOnlyList<OverdueAccount> accounts, IReadOnlyList<AllocationRuleView> rules,
        IReadOnlyDictionary<Guid, CurrentAssignmentView>? current = null,
        IReadOnlyDictionary<Guid, int>? load = null, params Guid[] active) =>
        Engine.Decide(accounts, Snapshot(), rules, current ?? NoCurrent,
            (active.Length == 0 ? new[] { C1, C2, C3 } : active).ToHashSet(), load ?? NoLoad);

    [Fact]
    public void NoMatchingRule_IsUnassigned()
    {
        var d = Assert.Single(Run(new[] { Account(1) }, new[] { Rule("R1", C1, slab: "B2") }));
        Assert.Equal(AssignmentAction.Unassigned, d.Action);
        Assert.Equal(AssignmentReasonCodes.NoMatchingRule, d.ReasonCode);
    }

    [Fact]
    public void MoreSpecificRule_BeatsGeneralPool()
    {
        var rules = new[] { Rule("GEN", C1), Rule("BR", C2, branch: BranchA) };
        var d = Assert.Single(Run(new[] { Account(1) }, rules));
        Assert.Equal(C2, d.DebtCollectorId);
    }

    [Fact]
    public void SeverityRule_OnlyMatchesItsSeverity()
    {
        var rules = new[] { Rule("HI", C1, sev: ValueSeverity.High) };
        Assert.Equal(AssignmentAction.Unassigned, Run(new[] { Account(1, amount: 5_000m) }, rules)[0].Action);
        Assert.Equal(C1, Run(new[] { Account(1, amount: 60_000m) }, rules)[0].DebtCollectorId);
    }

    [Fact]
    public void PoolIsBalancedByLoad()
    {
        var rules = new[] { Rule("R1", C1), Rule("R2", C2) };
        var decisions = Run(Enumerable.Range(1, 6).Select(i => Account(i)).ToList(), rules);
        Assert.Equal(3, decisions.Count(d => d.DebtCollectorId == C1));
        Assert.Equal(3, decisions.Count(d => d.DebtCollectorId == C2));
    }

    [Fact]
    public void ExistingLoad_IsRespected()
    {
        var rules = new[] { Rule("R1", C1), Rule("R2", C2) };
        var d = Assert.Single(Run(new[] { Account(1) }, rules, load: new Dictionary<Guid, int> { [C1] = 5 }));
        Assert.Equal(C2, d.DebtCollectorId);
    }

    [Fact]
    public void Capacity_IsNeverExceeded_AndOverflowIsUnassigned()
    {
        var rules = new[] { Rule("R1", C1, cap: 2) };
        var decisions = Run(Enumerable.Range(1, 4).Select(i => Account(i)).ToList(), rules);
        Assert.Equal(2, decisions.Count(d => d.Action == AssignmentAction.Assigned));
        Assert.Equal(2, decisions.Count(d => d.ReasonCode == AssignmentReasonCodes.CapacityExhausted));
    }

    [Fact]
    public void InactiveCollector_IsSkipped()
    {
        var rules = new[] { Rule("R1", C1), Rule("R2", C2) };
        var d = Assert.Single(Run(new[] { Account(1) }, rules, active: new[] { C2 }));
        Assert.Equal(C2, d.DebtCollectorId);
    }

    [Fact]
    public void SameSlabAndCollectorInPool_IsSticky()
    {
        var a = Account(1);
        var rules = new[] { Rule("R1", C1), Rule("R2", C2) };
        var current = new Dictionary<Guid, CurrentAssignmentView>
        {
            [a.AccountId] = new(Guid.NewGuid(), a.AccountId, C2, AssignmentSource.Auto, "B1", 0),
        };
        var d = Assert.Single(Run(new[] { a }, rules, current));
        Assert.Equal(AssignmentAction.Unchanged, d.Action);
        Assert.Equal(AssignmentReasonCodes.Sticky, d.ReasonCode);
    }

    [Fact]
    public void BucketChange_Reassigns()
    {
        var a = Account(1, days: 45);                                  // now B2
        var rules = new[] { Rule("R1", C1), Rule("R2", C2, slab: "B2") };
        var current = new Dictionary<Guid, CurrentAssignmentView>
        {
            [a.AccountId] = new(Guid.NewGuid(), a.AccountId, C1, AssignmentSource.Auto, "B1", 0),
        };
        var d = Assert.Single(Run(new[] { a }, rules, current));
        Assert.Equal(AssignmentAction.Reassigned, d.Action);
        Assert.Equal(C2, d.DebtCollectorId);
        Assert.Equal(C1, d.PreviousDebtCollectorId);
        Assert.Equal(AssignmentReasonCodes.BucketChanged, d.ReasonCode);
    }

    [Fact]
    public void ManualAssignment_IsLocked_UnlessCollectorInactive()
    {
        var a = Account(1);
        var rules = new[] { Rule("R1", C1) };
        var current = new Dictionary<Guid, CurrentAssignmentView>
        {
            [a.AccountId] = new(Guid.NewGuid(), a.AccountId, C3, AssignmentSource.Manual, "B1", 0),
        };

        var locked = Assert.Single(Run(new[] { a }, rules, current));                       // C3 active
        Assert.Equal(AssignmentReasonCodes.ManualLock, locked.ReasonCode);

        var moved = Assert.Single(Run(new[] { a }, rules, current, active: new[] { C1 }));   // C3 inactive
        Assert.Equal(AssignmentAction.Reassigned, moved.Action);
        Assert.Equal(AssignmentReasonCodes.CollectorInactive, moved.ReasonCode);
    }

    [Fact]
    public void Unassign_OfExistingAssignment_CarriesPreviousAssignmentId()
    {
        var a = Account(1);
        var current = new Dictionary<Guid, CurrentAssignmentView>
        {
            [a.AccountId] = new(Guid.NewGuid(), a.AccountId, C1, AssignmentSource.Auto, "B1", 0),
        };
        var d = Assert.Single(Run(new[] { a }, Array.Empty<AllocationRuleView>(), current));
        Assert.Equal(AssignmentAction.Unassigned, d.Action);
        Assert.Equal(current[a.AccountId].AssignmentId, d.PreviousAssignmentId);
    }

    [Fact]
    public void Releases_OnlyForOverdueGoneAssignmentsOfOlderOrSamePeriod()
    {
        var gone = new CurrentAssignmentView(Guid.NewGuid(), Guid.NewGuid(), C1, AssignmentSource.Auto, "B1", 100);
        var still = new CurrentAssignmentView(Guid.NewGuid(), Guid.NewGuid(), C1, AssignmentSource.Auto, "B1", 100);
        var newer = new CurrentAssignmentView(Guid.NewGuid(), Guid.NewGuid(), C1, AssignmentSource.Auto, "B1", 101);

        var releases = Engine.DecideReleases(new[] { gone, still, newer },
            new HashSet<Guid> { still.AccountId }, runPeriodIndex: 100);

        Assert.Equal(gone.AccountId, Assert.Single(releases).AccountId);
    }

    // ---------- properties ----------
    private static (List<OverdueAccount> Accounts, List<AllocationRuleView> Rules, HashSet<Guid> Active) Scenario(int seed)
    {
        var rnd = new System.Random(seed);
        var collectors = new[] { C1, C2, C3 };
        var branches = new[] { BranchA, BranchB, new Guid(4, 0, 0, new byte[8]) };
        var slabs = new[] { "B1", "B2", "B3" };
        var severities = new ValueSeverity?[] { null, ValueSeverity.Low, ValueSeverity.Medium, ValueSeverity.High, ValueSeverity.VeryHigh };

        var rules = Enumerable.Range(0, 6).Select(i => new AllocationRuleView(
            Guid.NewGuid(), $"R{i}", collectors[rnd.Next(3)], slabs[rnd.Next(3)], severities[rnd.Next(severities.Length)],
            rnd.Next(2) == 0 ? null : Lob, rnd.Next(2) == 0 ? null : branches[rnd.Next(3)],
            rnd.Next(1, 6), rnd.Next(2) == 0 ? null : rnd.Next(1, 7))).ToList();

        var accounts = Enumerable.Range(0, 40).Select(i => new OverdueAccount(
            new Guid(1000 + i, 0, 0, new byte[8]), Guid.Empty, branches[rnd.Next(3)], Lob,
            rnd.Next(1, 400), rnd.Next(100, 300_000), 2026, 12)).ToList();

        var active = collectors.Where(_ => rnd.Next(5) != 0).ToHashSet();
        return (accounts, rules, active);
    }

    // Feature: debt-collector-auto-assignment, Property 1: criteria, capacity, determinism, idempotence.
    [Property(MaxTest = 100)]
    public Property Engine_Satisfies_Criteria_Capacity_Determinism_And_Idempotence(int seed)
    {
        var (accounts, rules, active) = Scenario(seed);
        var snapshot = Snapshot();
        var first = Engine.Decide(accounts, snapshot, rules, NoCurrent, active, NoLoad);
        var again = Engine.Decide(accounts, snapshot, rules, NoCurrent, active, NoLoad);

        var deterministic = first.SequenceEqual(again);

        var byId = rules.ToDictionary(r => r.Id);
        var criteria = first.Where(d => d.Action == AssignmentAction.Assigned).All(d =>
        {
            var r = byId[d.RuleId!.Value];
            var c = snapshot.Classify(d.Account.OverdueDays, d.Account.OverdueAmount)!;
            return active.Contains(r.DebtCollectorId) && d.DebtCollectorId == r.DebtCollectorId
                && r.DaySlabCode == c.DaySlabCode && (r.Severity is null || r.Severity == c.Severity)
                && (r.LineOfBusinessId is null || r.LineOfBusinessId == d.Account.LineOfBusinessId)
                && (r.BranchId is null || r.BranchId == d.Account.BranchId);
        });

        var running = new Dictionary<Guid, int>();
        var capacity = true;
        foreach (var d in first.Where(x => x.Action == AssignmentAction.Assigned))
        {
            var c = d.DebtCollectorId!.Value;
            running[c] = running.GetValueOrDefault(c) + 1;
            var cap = byId[d.RuleId!.Value].MaxActiveAccounts;
            if (cap is not null && running[c] > cap) capacity = false;
        }

        // Idempotence: feed the result back as current state; nothing may move.
        var current = first.Where(d => d.Action == AssignmentAction.Assigned).ToDictionary(
            d => d.Account.AccountId,
            d => new CurrentAssignmentView(Guid.NewGuid(), d.Account.AccountId, d.DebtCollectorId!.Value,
                AssignmentSource.Auto, d.DaySlabCode!, OverdueAgeCalculator.PeriodIndex(2026, 12)));
        var second = Engine.Decide(accounts, snapshot, rules, current, active, running);
        var stable = second.All(d => d.Action is AssignmentAction.Unchanged or AssignmentAction.Unassigned);

        return (deterministic && criteria && capacity && stable).ToProperty();
    }
}
