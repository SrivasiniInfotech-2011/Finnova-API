using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Repository.Repositories;
using Finnova.Service.DebtCollection;
using Finnova.Service.DebtCollection.Commands;
using Finnova.Service.DemandProcessing.Ports;
using Finnova.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Finnova.Tests.Unit;

public class StartAssignmentRunHandlerTests
{
    private static readonly Guid Lob = Guid.NewGuid();

    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow { get; set; } = new(2026, 12, 5, 6, 0, 0, DateTimeKind.Utc);
    }

    private sealed class Host
    {
        public required FinnovaDbContext Db { get; init; }
        public required DebtCollectionRepository Repo { get; init; }
        public required Mock<IOverdueAccountSource> Source { get; init; }
        public required StartAssignmentRunCommandHandler Handler { get; init; }
        public required DebtCollectorMaster Collector { get; init; }
        public required List<OverdueAccount> Accounts { get; init; }
    }

    private static async Task<Host> NewHostAsync(int accountCount = 3)
    {
        var db = new FinnovaDbContext(new DbContextOptionsBuilder<FinnovaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        var repo = new DebtCollectionRepository(db);

        var entity = new EntityMaster { Code = "AGY01", Name = "Agency One", EntityType = EntityType.DebtCollector };
        db.Entities.Add(entity);
        var collector = new DebtCollectorMaster
        {
            Code = "DC-01", Name = "Collector One", EntityId = entity.Id, CollectorType = DebtCollectorType.ThirdParty,
            CreatedBy = "t", UpdatedBy = "t",
        };
        db.DebtCollectorMasters.Add(collector);
        await db.SaveChangesAsync();

        var aging = new InMemoryAgingBucketRepository();
        await aging.PublishAsync(new AgingBucketConfig
        {
            DaySlabs = { new AgingDaySlab { Code = "B1", Description = "Slab B1", FromDay = 0, ToDay = 999, Category = BucketCategory.Dlinq } },
            ValueSlabs =
            {
                new AgingValueSlab { Severity = ValueSeverity.Low, FromValue = 0, ToValue = 10 },
                new AgingValueSlab { Severity = ValueSeverity.Medium, FromValue = 11, ToValue = 20 },
                new AgingValueSlab { Severity = ValueSeverity.High, FromValue = 21, ToValue = 30 },
                new AgingValueSlab { Severity = ValueSeverity.VeryHigh, FromValue = 31, ToValue = null },
            },
        }, null, CancellationToken.None);

        await repo.AddRuleAsync(new DebtCollectorAllocationRule
        {
            Code = "R1", DebtCollectorId = collector.Id, DaySlabCode = "B1", CreatedBy = "t", UpdatedBy = "t",
        }, CancellationToken.None);

        var period = new DemandPeriodRef(Lob, 2026, 12, true, new[] { Guid.NewGuid() }, new DateOnly(2026, 12, 1));
        var accounts = Enumerable.Range(1, accountCount).Select(i => new OverdueAccount(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Lob, 20 + i, 1_000m, 2026, 12)).ToList();

        var source = new Mock<IOverdueAccountSource>();
        source.Setup(s => s.GetLatestCompletedAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(period);
        source.Setup(s => s.ReadAsync(period, null, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(accounts);

        var lob = new Mock<ILineOfBusinessReferencePort>();
        lob.Setup(p => p.ExistsActiveAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var branch = new Mock<IBranchReferencePort>();

        var handler = new StartAssignmentRunCommandHandler(aging, source.Object, repo, lob.Object, branch.Object,
            new FixedClock(), Options.Create(new DebtCollectionOptions()),
            NullLogger<StartAssignmentRunCommandHandler>.Instance);

        return new Host { Db = db, Repo = repo, Source = source, Handler = handler, Collector = collector, Accounts = accounts };
    }

    private static StartAssignmentRunCommand Command(string? key = "k1", bool dryRun = false) =>
        new(Lob, null, null, null, dryRun, key, AssignmentRunTrigger.Manual, "admin-1", "corr-1");

    [Fact]
    public async Task Run_CreatesAssignmentsAndHistory()
    {
        var h = await NewHostAsync();
        var result = await h.Handler.Handle(Command(), CancellationToken.None);

        Assert.Equal("Completed", result.Run.Status);
        Assert.Equal(3, result.Run.Assigned);
        Assert.Equal(3, await h.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Active));
        Assert.Equal(3, await h.Db.DebtCollectorAssignmentHistory.CountAsync(x => x.Action == AssignmentAction.Assigned));
        Assert.All(h.Db.DebtCollectorAssignments, a => Assert.Equal(h.Collector.Id, a.DebtCollectorId));
    }

    [Fact]
    public async Task SameKey_ReturnsStoredRun_AndWritesNothingMore()
    {
        var h = await NewHostAsync();
        var first = await h.Handler.Handle(Command("same"), CancellationToken.None);
        var second = await h.Handler.Handle(Command("same"), CancellationToken.None);

        Assert.Equal(first.Run.Id, second.Run.Id);
        Assert.Equal(3, await h.Db.DebtCollectorAssignments.CountAsync());
        Assert.Equal(1, await h.Db.DebtCollectorAssignmentRuns.CountAsync());
    }

    [Fact]
    public async Task SecondRunWithNewKey_ChangesNothing()
    {
        var h = await NewHostAsync();
        await h.Handler.Handle(Command("a"), CancellationToken.None);
        var again = await h.Handler.Handle(Command("b"), CancellationToken.None);

        Assert.Equal(0, again.Run.Assigned);
        Assert.Equal(3, again.Run.Unchanged);
        Assert.Equal(3, await h.Db.DebtCollectorAssignments.CountAsync());
        Assert.Equal(3, await h.Db.DebtCollectorAssignmentHistory.CountAsync());
    }

    [Fact]
    public async Task DryRun_ReturnsDecisions_AndSavesNothing()
    {
        var h = await NewHostAsync();
        var result = await h.Handler.Handle(Command(dryRun: true), CancellationToken.None);

        Assert.True(result.Run.IsDryRun);
        Assert.Equal(3, result.Decisions.Count);
        Assert.Equal(0, await h.Db.DebtCollectorAssignments.CountAsync());
        Assert.Equal(0, await h.Db.DebtCollectorAssignmentRuns.CountAsync());
    }

    [Fact]
    public async Task AccountWithoutArrears_IsReleased()
    {
        var h = await NewHostAsync();
        await h.Handler.Handle(Command("a"), CancellationToken.None);

        var period = new DemandPeriodRef(Lob, 2026, 12, true, new[] { Guid.NewGuid() }, new DateOnly(2026, 12, 1));
        h.Source.Setup(s => s.GetLatestCompletedAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(period);
        h.Source.Setup(s => s.ReadAsync(period, null, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(h.Accounts.Skip(1).ToList());                       // first account cured

        var result = await h.Handler.Handle(Command("b"), CancellationToken.None);

        Assert.Equal(1, result.Run.Released);
        Assert.Equal(1, await h.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Released));
        Assert.Equal(1, await h.Db.DebtCollectorAssignmentHistory.CountAsync(x => x.Action == AssignmentAction.Released));
    }

    [Fact]
    public async Task PartiallyFailedDemandRun_DoesNotRelease()
    {
        var h = await NewHostAsync();
        await h.Handler.Handle(Command("a"), CancellationToken.None);

        var period = new DemandPeriodRef(Lob, 2026, 12, false, new[] { Guid.NewGuid() }, new DateOnly(2026, 12, 1));
        h.Source.Setup(s => s.GetLatestCompletedAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(period);
        h.Source.Setup(s => s.ReadAsync(period, null, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OverdueAccount>());

        var result = await h.Handler.Handle(Command("b"), CancellationToken.None);

        Assert.Equal(0, result.Run.Released);
        Assert.Equal(3, await h.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Active));
    }

    [Fact]
    public async Task NoAgingConfiguration_IsConflict()
    {
        var h = await NewHostAsync();
        var handler = new StartAssignmentRunCommandHandler(new InMemoryAgingBucketRepository(), h.Source.Object, h.Repo,
            Mock.Of<ILineOfBusinessReferencePort>(p => p.ExistsActiveAsync(Lob, It.IsAny<CancellationToken>()) == Task.FromResult(true)),
            Mock.Of<IBranchReferencePort>(), new FixedClock(), Options.Create(new DebtCollectionOptions()),
            NullLogger<StartAssignmentRunCommandHandler>.Instance);

        await Assert.ThrowsAsync<DebtCollectionConflictException>(() => handler.Handle(Command(), CancellationToken.None));
    }
}
