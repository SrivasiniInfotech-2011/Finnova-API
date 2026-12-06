using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Contracts.DocumentNumberControl;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Repository.Repositories;
using Finnova.Service.CollectorDiary.Commands;
using Finnova.Service.CollectorDiary.Queries;
using Finnova.Service.DemandProcessing.Ports;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using Xunit;

namespace Finnova.Tests.Unit;

public class DebtCollectorDiaryHandlerTests
{
    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow => new(2026, 11, 10, 6, 0, 0, DateTimeKind.Utc);   // 10 November 2026, Asia/Kolkata
    }

    private sealed class Ctx
    {
        public required FinnovaDbContext Db { get; init; }
        public required IDebtCollectorDiaryRepository Repo { get; init; }
        public required Mock<IMediator> Mediator { get; init; }
        public required CreateRemarkCommandHandler Create { get; init; }
        public required CloseRemarkCommandHandler Close { get; init; }
        public required LoanAccount Account { get; init; }
        public required UserAccount Collector { get; init; }
        public required UserAccount Colleague { get; init; }
        public required Location Branch { get; init; }
        public required int[] Issued { get; init; }
    }

    private static UserAccount User(string code) => new() { UserCode = code, UserName = code.ToLower(), Name = $"User {code}", PasswordHash = "x" };

    private static async Task<Ctx> NewAsync(bool numbering = true)
    {
        var db = new FinnovaDbContext(new DbContextOptionsBuilder<FinnovaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        var lob = new LineOfBusiness { LOB_Name = "Vehicle", LOB_Description = "Vehicle" };
        var branch = new Location { Code = "BR1", Name = "Chennai", Level = 5 };
        var collector = User("C1");
        var colleague = User("C2");
        var account = new LoanAccount
        {
            AccountNumber = "ACC-889021", AccountName = "A", CustomerNameSnapshot = "Ravi Kumar",
            LineOfBusinessId = lob.Id, BranchId = branch.Id, Status = AccountStatus.Active,
        };
        db.AddRange(lob, branch, collector, colleague, account);
        db.UserBranchAssociations.Add(new UserBranchAssociation { UserAccountId = colleague.Id, LineOfBusinessId = lob.Id, LocationId = branch.Id, BranchCode = "BR1" });
        await db.SaveChangesAsync();

        var repo = new DebtCollectorDiaryRepository(db);
        var mediator = new Mock<IMediator>();
        var issued = new int[1];
        var send = mediator.Setup(m => m.Send(
            It.IsAny<Finnova.Service.DocumentNumberControl.Commands.IssueNumber.IssueNumberCommand>(), It.IsAny<CancellationToken>()));
        if (numbering)
            send.ReturnsAsync(() => new IssuedNumberResponse(
                Guid.NewGuid(), "DebtCollectorDiary", (15557 + issued[0]++).ToString(), 1, DateTime.UtcNow, "DD", null));
        else
            send.ThrowsAsync(new NumberingSchemeNotFoundException("DebtCollectorDiary"));
        return new Ctx
        {
            Db = db, Repo = repo, Mediator = mediator, Account = account, Collector = collector, Colleague = colleague, Branch = branch,
            Issued = issued,
            Create = new CreateRemarkCommandHandler(repo, mediator.Object, new FixedClock()),
            Close = new CloseRemarkCommandHandler(repo, new FixedClock()),
        };
    }

    private static CreateRemarkRequest Req(Ctx c, RemarkActionType action = RemarkActionType.RemarksOnly,
        RemarkVisibility vis = RemarkVisibility.General, DateOnly? date = null, Guid? branch = null, Guid? user = null,
        Guid? parent = null, string comments = "Customer promised to pay", string? cheque = null)
        => new(c.Account.Id, "Collections", "PTP", comments, action, vis, branch, user, null, null, date, cheque, parent);

    [Fact]
    public async Task FirstRemark_CreatesDiaryAndReference001_SecondIs002()
    {
        var c = await NewAsync();
        var first = await c.Create.Handle(new CreateRemarkCommand(Req(c), c.Collector.Id, null), default);
        var second = await c.Create.Handle(new CreateRemarkCommand(
            Req(c, RemarkActionType.SelfFollowUp, date: new DateOnly(2026, 11, 20)), c.Collector.Id, null), default);

        Assert.Equal("15557-001", first.ReferenceNumber);
        Assert.Equal("15557-002", second.ReferenceNumber);
        Assert.Equal(1, c.Issued[0]);                                              // one diary number for the account
        Assert.Equal(RemarkTaskStatus.Pending, second.TaskStatus);
        Assert.Equal(c.Collector.Id, second.AssignedUserId);
        Assert.Equal(new DateOnly(2026, 11, 20), second.NextActionDate);
    }

    [Fact]
    public async Task SelfFollowUp_AppearsInTheCollectorsPendingList()
    {
        var c = await NewAsync();
        await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.SelfFollowUp, date: new DateOnly(2026, 11, 20)), c.Collector.Id, null), default);
        var h = new SearchRemarksQueryHandler(c.Repo, new FixedClock());
        var page = await h.Handle(new SearchRemarksQuery(c.Collector.Id, RemarkListMode.Inbox, null, null, null, null, null, true, null, 1, 20), default);
        Assert.Single(page.Data);
        Assert.Equal(new DateOnly(2026, 11, 20), page.Data[0].NextActionDate);
        Assert.False(page.Data[0].IsOverdue);
    }

    [Theory]
    [InlineData(10)]   // today
    [InlineData(5)]    // past
    public async Task NextActionDateOnOrBeforeToday_IsRejected(int day)
    {
        var c = await NewAsync();
        var ex = await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() =>
            c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.SelfFollowUp, date: new DateOnly(2026, 11, day)), c.Collector.Id, null), default));
        Assert.Equal("Next Action Date must be a future date", ex.Message);
        Assert.Empty(c.Db.DebtCollectorRemarks);
    }

    [Fact]
    public async Task AssignCall_NeedsBranchAndEligibleUser_AndLandsInTheirInbox()
    {
        var c = await NewAsync();
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() =>
            c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.AssignCall, date: new DateOnly(2026, 11, 20)), c.Collector.Id, null), default));
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() =>   // collector has no access to the branch
            c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.AssignCall, date: new DateOnly(2026, 11, 20),
                branch: c.Branch.Id, user: c.Collector.Id), c.Collector.Id, null), default));

        var r = await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.AssignCall, date: new DateOnly(2026, 11, 20),
            branch: c.Branch.Id, user: c.Colleague.Id), c.Collector.Id, null), default);
        Assert.Equal("Chennai", r.AssignedBranchName);

        var inbox = await new SearchRemarksQueryHandler(c.Repo, new FixedClock()).Handle(
            new SearchRemarksQuery(c.Colleague.Id, RemarkListMode.Inbox, null, null, null, null, null, false, null, 1, 20), default);
        Assert.Single(inbox.Data);
        var outbox = await new SearchRemarksQueryHandler(c.Repo, new FixedClock()).Handle(
            new SearchRemarksQuery(c.Collector.Id, RemarkListMode.Outbox, null, null, null, null, null, false, null, 1, 20), default);
        Assert.Single(outbox.Data);
    }

    [Fact]
    public async Task ConfidentialRemark_IsHiddenFromOtherUsers_ButVisibleToSenderAndAssignee()
    {
        var c = await NewAsync();
        var other = User("C3");
        c.Db.UserAccounts.Add(other);
        await c.Db.SaveChangesAsync();
        var r = await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.AssignCall, RemarkVisibility.Confidential,
            new DateOnly(2026, 11, 20), c.Branch.Id, c.Colleague.Id), c.Collector.Id, null), default);

        var search = new SearchRemarksQueryHandler(c.Repo, new FixedClock());
        Task<int> Count(Guid who) => search.Handle(new SearchRemarksQuery(
            who, RemarkListMode.Query, "ACC-889021", null, null, null, null, false, null, 1, 20), default).ContinueWith(t => t.Result.Total);
        Assert.Equal(1, await Count(c.Collector.Id));
        Assert.Equal(1, await Count(c.Colleague.Id));
        Assert.Equal(0, await Count(other.Id));
        await Assert.ThrowsAsync<DebtCollectorDiaryNotFoundException>(() =>
            new GetRemarkDetailQueryHandler(c.Repo, new FixedClock()).Handle(new GetRemarkDetailQuery(r.Id, other.Id), default));
    }

    [Fact]
    public async Task GeneralRemark_IsVisibleToEveryone()
    {
        var c = await NewAsync();
        await c.Create.Handle(new CreateRemarkCommand(Req(c), c.Collector.Id, null), default);
        var page = await new SearchRemarksQueryHandler(c.Repo, new FixedClock()).Handle(
            new SearchRemarksQuery(Guid.NewGuid(), RemarkListMode.Query, null, null, "Ravi", null, null, false, null, 1, 20), default);
        Assert.Single(page.Data);
    }

    [Fact]
    public async Task Collector_CannotWriteToAnAccountAssignedToSomeoneElse()
    {
        var c = await NewAsync();
        var master = new DebtCollectorMaster { Code = "DC1", Name = "C", EntityId = Guid.NewGuid(), UserAccountId = c.Collector.Id, CreatedBy = "t", UpdatedBy = "t" };
        c.Db.DebtCollectorMasters.Add(master);
        await c.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DebtCollectorDiaryForbiddenException>(() =>
            c.Create.Handle(new CreateRemarkCommand(Req(c), c.Collector.Id, null), default));

        c.Db.DebtCollectorAssignments.Add(new DebtCollectorAssignment
        {
            AccountId = c.Account.Id, DebtCollectorId = master.Id, Status = AssignmentStatus.Active, DaySlabCode = "B1",
        });
        await c.Db.SaveChangesAsync();
        var r = await c.Create.Handle(new CreateRemarkCommand(Req(c), c.Collector.Id, null), default);
        Assert.Equal("15557-001", r.ReferenceNumber);
    }

    [Fact]
    public async Task MissingNumberingScheme_Returns503Exception_AndSavesNothing()
    {
        var c = await NewAsync(numbering: false);
        await Assert.ThrowsAsync<DebtCollectorDiaryNumberingException>(() =>
            c.Create.Handle(new CreateRemarkCommand(Req(c), c.Collector.Id, null), default));
        Assert.Empty(c.Db.DebtCollectorDiaries);
        Assert.Empty(c.Db.DebtCollectorRemarks);
    }

    [Fact]
    public async Task SameIdempotencyKey_ReturnsTheStoredRemark()
    {
        var c = await NewAsync();
        var a = await c.Create.Handle(new CreateRemarkCommand(Req(c), c.Collector.Id, "key-1"), default);
        var b = await c.Create.Handle(new CreateRemarkCommand(Req(c), c.Collector.Id, "key-1"), default);
        Assert.Equal(a.Id, b.Id);
        Assert.Single(c.Db.DebtCollectorRemarks);
    }

    [Fact]
    public async Task Reassign_ClosesParentTask_AndOnlyTheAssigneeMayAct()
    {
        var c = await NewAsync();
        var first = await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.AssignCall, date: new DateOnly(2026, 11, 20),
            branch: c.Branch.Id, user: c.Colleague.Id), c.Collector.Id, null), default);

        await Assert.ThrowsAsync<DebtCollectorDiaryForbiddenException>(() =>
            c.Create.Handle(new CreateRemarkCommand(Req(c, parent: first.Id), c.Collector.Id, null), default));

        var self = await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.SelfFollowUp, date: new DateOnly(2026, 11, 25), parent: first.Id),
            c.Colleague.Id, null), default);
        Assert.Equal("15557-002", self.ReferenceNumber);
        Assert.Equal(RemarkTaskStatus.Reassigned, (await c.Repo.GetRemarkAsync(first.Id, default))!.TaskStatus);
        await Assert.ThrowsAsync<DebtCollectorDiaryConflictException>(() =>
            c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.SelfFollowUp, date: new DateOnly(2026, 11, 26), parent: first.Id),
                c.Colleague.Id, null), default));
    }

    [Fact]
    public async Task Close_ClosesPendingCall_OnceOnly_AndRecordsEvent()
    {
        var c = await NewAsync();
        var r = await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.SelfFollowUp, date: new DateOnly(2026, 11, 20)), c.Collector.Id, null), default);
        var closed = await c.Close.Handle(new CloseRemarkCommand(r.Id, "Paid", c.Collector.Id), default);
        Assert.Equal(RemarkTaskStatus.Closed, closed.TaskStatus);
        await Assert.ThrowsAsync<DebtCollectorDiaryConflictException>(() => c.Close.Handle(new CloseRemarkCommand(r.Id, null, c.Collector.Id), default));
        var detail = await new GetRemarkDetailQueryHandler(c.Repo, new FixedClock()).Handle(new GetRemarkDetailQuery(r.Id, c.Collector.Id), default);
        Assert.Contains(detail.Events, e => e.EventType == RemarkEventType.Closed && e.Note == "Paid");
    }

    [Fact]
    public async Task Validation_RejectsBlankLongAndUnknownType()
    {
        var c = await NewAsync();
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() => c.Create.Handle(new CreateRemarkCommand(Req(c, comments: "  "), c.Collector.Id, null), default));
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() => c.Create.Handle(new CreateRemarkCommand(Req(c, comments: new string('x', 501)), c.Collector.Id, null), default));
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() => c.Create.Handle(
            new CreateRemarkCommand(Req(c) with { RemarkSubType = "Nope" }, c.Collector.Id, null), default));
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() => c.Create.Handle(new CreateRemarkCommand(Req(c, cheque: "123456"), c.Collector.Id, null), default));
    }

    [Fact]
    public async Task Odi_ReadsLatestDemandRows_AndSoaCombinesDemandsAndReceipts()
    {
        var c = await NewAsync();
        var runRev = Guid.NewGuid();
        foreach (var (m, odi, due) in new[] { (9, 50m, 1000m), (10, 120m, 1000m) })
        {
            var batch = new DemandBatch { DemandRunRevisionId = runRev, PeriodYear = 2026, PeriodMonth = m, Frequency = "Monthly", RevisionNumber = 1 };
            c.Db.DemandBatches.Add(batch);
            c.Db.DemandRows.Add(new DemandRow
            {
                DemandBatchId = batch.Id, DemandRunRevisionId = runRev, AccountId = c.Account.Id, CurrentDue = due, Arrears = 500, Odi = odi,
                OtherCharges = 0, TotalCharges = odi, TotalDemand = due + 500 + odi, AccountDisplay = "x", CustomerDisplay = "y",
            });
        }
        var receipt = new Receipt { DocNo = "R1", DocDate = new DateOnly(2026, 10, 5) };
        c.Db.Receipts.Add(receipt);
        c.Db.ReceiptLines.Add(new ReceiptLine { ReceiptId = receipt.Id, LoanAccountId = c.Account.Id, ComponentCode = "EMI", Amount = 1000m });
        await c.Db.SaveChangesAsync();

        var odiResult = await new GetOdiQueryHandler(c.Repo).Handle(new GetOdiQuery(c.Account.Id), default);
        Assert.Equal(120m, odiResult.LatestOdi);
        Assert.Equal(10, odiResult.LatestPeriodMonth);
        Assert.Equal(2, odiResult.Rows.Count);

        var soa = await new GetSoaQueryHandler(c.Repo).Handle(new GetSoaQuery(c.Account.Id), default);
        Assert.Equal(1000m + 50m + 1000m + 120m, soa.TotalDebit);   // 2 instalments + 2 charge lines
        Assert.Equal(1000m, soa.TotalCredit);
        Assert.Equal(soa.TotalDebit - soa.TotalCredit, soa.ClosingBalance);
        Assert.Equal(soa.ClosingBalance, soa.Lines[^1].Balance);
    }
}
