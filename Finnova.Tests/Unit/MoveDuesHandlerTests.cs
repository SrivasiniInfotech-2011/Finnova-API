using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Repository.Repositories;
using Finnova.Service.DemandProcessing.Ports;
using Finnova.Service.DueTransfer.Commands;
using Finnova.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using Xunit;

namespace Finnova.Tests.Unit;

public class MoveDuesHandlerTests
{
    private static readonly Guid Lob = Guid.NewGuid();
    private static readonly Guid Branch = Guid.NewGuid();

    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow => new(2026, 12, 2, 6, 0, 0, DateTimeKind.Utc);   // 11:30 on 2 December, Asia/Kolkata
    }

    private sealed class Ctx
    {
        public required FinnovaDbContext Db { get; init; }
        public required MoveDuesCommandHandler Handler { get; init; }
        public required DebtCollectorMaster From { get; init; }
        public required DebtCollectorMaster To { get; init; }
        public required List<DebtCollectorAssignment> Assignments { get; init; }
    }

    private static async Task<Ctx> NewAsync(bool withLegalRule = true)
    {
        var db = new FinnovaDbContext(new DbContextOptionsBuilder<FinnovaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);

        var entity = new EntityMaster { Code = "AGY01", Name = "Agency", EntityType = EntityType.DebtCollector };
        db.Entities.Add(entity);
        DebtCollectorMaster Collector(string code) => new()
        {
            Code = code, Name = code, EntityId = entity.Id, CollectorType = DebtCollectorType.ThirdParty,
            LineOfBusinessId = Lob, BranchId = Branch, CreatedBy = "t", UpdatedBy = "t",
        };
        var from = Collector("DC-01");
        var to = Collector("DC-02");
        db.DebtCollectorMasters.AddRange(from, to);

        var assignments = Enumerable.Range(1, 3).Select(i => new DebtCollectorAssignment
        {
            AccountId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), BranchId = Branch, LineOfBusinessId = Lob,
            DebtCollectorId = from.Id, DaySlabCode = "B1", Severity = ValueSeverity.Low, OverdueDays = 30 + i,
            OverdueAmount = 1_000m * i, DemandPeriodYear = 2026, DemandPeriodMonth = 11, Status = AssignmentStatus.Active,
            Source = AssignmentSource.Auto, AssignedBy = "system", BucketConfigVersion = 1,
        }).ToList();
        db.DebtCollectorAssignments.AddRange(assignments);

        if (withLegalRule)
            db.DebtCollectorAllocationRules.Add(new DebtCollectorAllocationRule
            {
                Code = "R1", DebtCollectorId = to.Id, DaySlabCode = "B1", CreatedBy = "t", UpdatedBy = "t",
            });
        await db.SaveChangesAsync();

        var aging = new InMemoryAgingBucketRepository();
        await aging.PublishAsync(new AgingBucketConfig
        {
            DaySlabs = { new AgingDaySlab { Code = "B1", FromDay = 0, ToDay = 999, Category = BucketCategory.Legal } },
        }, null, CancellationToken.None);

        var period = new DemandPeriodRef(Lob, 2026, 11, true, new[] { Guid.NewGuid() }, new DateOnly(2026, 12, 1));
        var source = new Mock<IOverdueAccountSource>();
        source.Setup(s => s.GetLatestCompletedAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(period);
        source.Setup(s => s.FindCompletedAsync(Lob, 2026, 11, It.IsAny<CancellationToken>())).ReturnsAsync(period);
        var lob = new Mock<ILineOfBusinessReferencePort>();
        lob.Setup(p => p.ExistsActiveAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var branch = new Mock<IBranchReferencePort>();
        branch.Setup(p => p.ExistsActiveAsync(Branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var handler = new MoveDuesCommandHandler(new DebtCollectorTransferRepository(db), new DebtCollectionRepository(db),
            source.Object, aging, lob.Object, branch.Object, new FixedClock());
        return new Ctx { Db = db, Handler = handler, From = from, To = to, Assignments = assignments };
    }

    private static MoveDuesCommand ToCollector(Ctx c, bool all = true, IReadOnlyList<Guid>? ids = null, string? key = "k1") =>
        new(Lob, Branch, c.From.Id, c.To.Id, null, all, ids, "Resigned", key, "admin-1", "corr-1");

    [Fact]
    public async Task MoveToCollector_ReplacesAssignments_WritesHistoryAndHeader()
    {
        var c = await NewAsync();
        var result = await c.Handler.Handle(ToCollector(c), CancellationToken.None);

        Assert.Equal(3, result.Transfer.AccountCount);
        Assert.Equal(6_000m, result.Transfer.TotalAmount);
        Assert.Equal(new DateOnly(2026, 12, 2), result.Transfer.EffectiveDate);
        Assert.Equal(3, await c.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Superseded));
        Assert.Equal(3, await c.Db.DebtCollectorAssignments.CountAsync(x =>
            x.Status == AssignmentStatus.Active && x.DebtCollectorId == c.To.Id && x.Source == AssignmentSource.Manual));
        Assert.Equal(3, await c.Db.DebtCollectorAssignmentHistory.CountAsync(x =>
            x.Action == AssignmentAction.ManualReassigned && x.TransferId == result.Transfer.Id
            && x.PreviousDebtCollectorId == c.From.Id && x.NewDebtCollectorId == c.To.Id && x.Remarks == "Resigned"));
        Assert.Equal(3, result.Lines.Count);
    }

    [Fact]
    public async Task SameIdempotencyKey_ReturnsStoredTransfer_WithoutRepeating()
    {
        var c = await NewAsync();
        var first = await c.Handler.Handle(ToCollector(c, key: "same"), CancellationToken.None);
        var second = await c.Handler.Handle(ToCollector(c, key: "same"), CancellationToken.None);

        Assert.Equal(first.Transfer.Id, second.Transfer.Id);
        Assert.Equal(1, await c.Db.DebtCollectorDueTransfers.CountAsync());
        Assert.Equal(3, await c.Db.DebtCollectorAssignmentHistory.CountAsync());
    }

    [Fact]
    public async Task StaleSelection_IsConflict_AndChangesNothing()
    {
        var c = await NewAsync();
        var ids = new List<Guid> { c.Assignments[0].AccountId, Guid.NewGuid() };   // second account is not held by the source
        await Assert.ThrowsAsync<DueTransferConflictException>(() =>
            c.Handler.Handle(ToCollector(c, all: false, ids: ids), CancellationToken.None));
        Assert.Equal(3, await c.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Active));
        Assert.Equal(0, await c.Db.DebtCollectorDueTransfers.CountAsync());
    }

    [Fact]
    public async Task TargetThatDoesNotCoverBranch_IsRejected()
    {
        var c = await NewAsync();
        c.To.BranchId = Guid.NewGuid();
        c.Db.DebtCollectorMasters.Update(c.To);
        await c.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DueTransferValidationException>(() => c.Handler.Handle(ToCollector(c), CancellationToken.None));
    }

    [Fact]
    public async Task MoveToCategory_UsesRuleCollector_AndStoresOverride()
    {
        var c = await NewAsync();
        var cmd = new MoveDuesCommand(Lob, Branch, c.From.Id, null, BucketCategory.Legal, true, null, "Escalated", "k2", "admin-1", "corr");
        var result = await c.Handler.Handle(cmd, CancellationToken.None);

        Assert.Equal(BucketCategory.Legal, result.Transfer.ToCategory);
        Assert.All(c.Db.DebtCollectorAssignments.Where(x => x.Status == AssignmentStatus.Active),
            a => { Assert.Equal(c.To.Id, a.DebtCollectorId); Assert.Equal(BucketCategory.Legal, a.CategoryOverride); });
        Assert.All(c.Db.DebtCollectorAssignmentHistory, h => Assert.Equal("MANUAL_CATEGORY", h.ReasonCode));
    }

    [Fact]
    public async Task MoveToCategory_WithoutRule_IsConflict()
    {
        var c = await NewAsync(withLegalRule: false);
        var cmd = new MoveDuesCommand(Lob, Branch, c.From.Id, null, BucketCategory.Legal, true, null, "Escalated", "k3", "admin-1", "corr");
        var ex = await Assert.ThrowsAsync<DueTransferConflictException>(() => c.Handler.Handle(cmd, CancellationToken.None));
        Assert.Contains("not possible", ex.Message);
    }

    [Fact]
    public void Validator_RequiresExactlyOneTarget_Remarks_AndSelection()
    {
        var v = new MoveDuesCommandValidator();
        var both = new MoveDuesCommand(Lob, null, Guid.NewGuid(), Guid.NewGuid(), BucketCategory.Legal, true, null, "x", null, "a", "c");
        var none = both with { ToDebtCollectorId = null, ToCategory = null };
        var noRemarks = both with { ToCategory = null, Remarks = " " };
        var noSelection = both with { ToCategory = null, SelectAll = false, AccountIds = new List<Guid>() };
        Assert.False(v.Validate(both).IsValid);
        Assert.False(v.Validate(none).IsValid);
        Assert.False(v.Validate(noRemarks).IsValid);
        Assert.False(v.Validate(noSelection).IsValid);
        Assert.True(v.Validate(both with { ToCategory = null }).IsValid);
    }
}
