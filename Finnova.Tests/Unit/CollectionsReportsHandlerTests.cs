using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Repository.Repositories;
using Finnova.Service.CollectionsReports;
using Finnova.Service.CollectionsReports.Commands;
using Finnova.Service.CollectionsReports.Snapshots;
using Finnova.Service.DemandProcessing.Ports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Finnova.Tests.Unit;

public class CollectionsReportsHandlerTests
{
    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow { get; set; } = new(2026, 12, 7, 2, 30, 0, DateTimeKind.Utc);
    }

    private static FinnovaDbContext NewDb() => new(new DbContextOptionsBuilder<FinnovaDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);

    // ---- snapshot builder ----
    private static readonly Guid Lob = Guid.NewGuid();

    private static DemandPeriodRef Period(Guid revision) =>
        new(Lob, 2026, 10, true, new[] { revision }, new DateOnly(2026, 11, 2));

    private static (OdSnapshotBuilder Builder, FinnovaDbContext Db) NewBuilder(params OverdueAccount[] accounts)
    {
        var db = NewDb();
        var source = new Mock<IOverdueAccountSource>();
        source.Setup(s => s.ReadAsync(It.IsAny<DemandPeriodRef>(), null, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(accounts);
        var builder = new OdSnapshotBuilder(source.Object, new CollectionsReportRepository(db),
            Options.Create(new CollectionsReportOptions { SnapshotBatchSize = 100 }), NullLogger<OdSnapshotBuilder>.Instance);
        return (builder, db);
    }

    [Fact]
    public async Task Snapshot_StoresOverdueSinceFromTheCalculatorDays()
    {
        var acc = new OverdueAccount(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Lob, 65, 1500m, 2026, 10);
        var (builder, db) = NewBuilder(acc);

        var result = await builder.BuildAsync(Period(Guid.NewGuid()), "system:od-snapshot", default);

        Assert.Equal("Created", result.Outcome);
        Assert.Equal(new DateOnly(2026, 11, 3), result.AsOfDate);   // Run Date + 1
        var row = await db.OdSnapshotRows.SingleAsync();
        Assert.Equal(new DateOnly(2026, 11, 3).AddDays(-65), row.OverdueSinceDate);
        Assert.Equal(1500m, row.OverdueAmount);
        Assert.Equal(1500m, (await db.OdSnapshots.SingleAsync()).TotalOverdue);
    }

    [Fact]
    public async Task Snapshot_SameDemandRevisions_IsANoOp_AndNewRevisionsReplaceIt()
    {
        var acc = new OverdueAccount(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Lob, 10, 100m, 2026, 10);
        var (builder, db) = NewBuilder(acc);
        var revision = Guid.NewGuid();

        Assert.Equal("Created", (await builder.BuildAsync(Period(revision), "a", default)).Outcome);
        Assert.Equal("Unchanged", (await builder.BuildAsync(Period(revision), "a", default)).Outcome);
        Assert.Equal("Rebuilt", (await builder.BuildAsync(Period(Guid.NewGuid()), "a", default)).Outcome);

        Assert.Single(await db.OdSnapshots.ToListAsync());
        Assert.Single(await db.OdSnapshotRows.ToListAsync());
    }

    // ---- cheque return ----
    private static async Task<(RecordChequeReturnCommandHandler Handler, FinnovaDbContext Db, Receipt Receipt)> NewReturnHostAsync(
        ReceiptMode mode = ReceiptMode.Cheque)
    {
        var db = NewDb();
        var account = Guid.NewGuid();
        var receipt = new Receipt
        {
            DocNo = "RC-001", Mode = mode, DocDate = new DateOnly(2026, 12, 1), DocAmount = 1000m, CustomerCode = "C1",
            CustomerName = "Customer", LineOfBusinessId = Lob, BranchId = Guid.NewGuid(),
            Lines = { new ReceiptLine { LineNo = 1, LoanAccountId = account, PrimeAccountNo = "AC001", Amount = 1000m } },
            Cheque = new ReceiptChequeDetail { InstrumentNo = "123456", InstrumentDate = new DateOnly(2026, 12, 1), DraweeBankId = Guid.NewGuid(), DraweeBankName = "Bank One" }
        };
        db.Receipts.Add(receipt);
        await db.SaveChangesAsync();
        return (new RecordChequeReturnCommandHandler(new CollectionsReportRepository(db), new FixedClock()), db, receipt);
    }

    [Fact]
    public async Task ChequeReturn_FirstThenRepeat_GetsSequences_AndSetsIsBounced()
    {
        var (handler, db, receipt) = await NewReturnHostAsync();

        var first = await handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "FUNDS_INSUFFICIENT", null, "u1"), default);
        var again = await handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 6), "ACCOUNT_CLOSED", "second", "u1"), default);

        Assert.Equal(1, first.ReturnSequence);
        Assert.True(first.IsFirstTimeReturn);
        Assert.Equal(2, again.ReturnSequence);
        Assert.False(again.IsFirstTimeReturn);
        Assert.True((await db.Receipts.SingleAsync()).IsBounced);
    }

    [Fact]
    public async Task ChequeReturn_Rejections()
    {
        var (handler, _, receipt) = await NewReturnHostAsync();
        await handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default);

        await Assert.ThrowsAsync<CollectionsReportConflictException>(() =>
            handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default));
        await Assert.ThrowsAsync<CollectionsReportValidationException>(() =>
            handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 20), "OTHER", null, "u1"), default));   // future
        await Assert.ThrowsAsync<CollectionsReportValidationException>(() =>
            handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 11, 20), "OTHER", null, "u1"), default));   // before the receipt
        await Assert.ThrowsAsync<CollectionsReportNotFoundException>(() =>
            handler.Handle(new RecordChequeReturnCommand(Guid.NewGuid(), new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default));
    }

    [Fact]
    public async Task ChequeReturn_CashReceipt_IsRejected()
    {
        var (handler, _, receipt) = await NewReturnHostAsync(ReceiptMode.Cash);
        await Assert.ThrowsAsync<CollectionsReportValidationException>(() =>
            handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default));
    }

    [Fact]
    public async Task ChequeReturn_StoresTheActiveCollectorOfTheAccount()
    {
        var (handler, db, receipt) = await NewReturnHostAsync();
        var collector = Guid.NewGuid();
        db.DebtCollectorAssignments.Add(new DebtCollectorAssignment
        {
            AccountId = receipt.Lines[0].LoanAccountId, DebtCollectorId = collector, Status = AssignmentStatus.Active,
            DaySlabCode = "B1", AssignedBy = "t"
        });
        await db.SaveChangesAsync();

        var result = await handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default);
        Assert.Equal(collector, result.DebtCollectorId);
    }
}
