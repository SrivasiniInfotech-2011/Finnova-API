using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Contracts.DocumentNumberControl;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Repository.Repositories;
using Finnova.Models.Domain.ValueObjects;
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
        public required EditRemarkCommandHandler Edit { get; init; }
        public required AddRemarkImagesCommandHandler AddImages { get; init; }
        public required DeleteRemarkImageCommandHandler DeleteImage { get; init; }
        public required GetRemarkImageQueryHandler GetImage { get; init; }
        public required FakeDiaryLookups Lookups { get; init; }
        public required InMemoryDiaryImageStore Store { get; init; }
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
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).AddInterceptors(new RowVersionStampInterceptor())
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
        var lookups = new FakeDiaryLookups();
        var store = new InMemoryDiaryImageStore();
        return new Ctx
        {
            Lookups = lookups, Store = store,
            Edit = new EditRemarkCommandHandler(repo, new FixedClock(), lookups),
            AddImages = new AddRemarkImagesCommandHandler(repo, store, new FixedClock()),
            DeleteImage = new DeleteRemarkImageCommandHandler(repo, new FixedClock()),
            GetImage = new GetRemarkImageQueryHandler(repo, store),
            Db = db, Repo = repo, Mediator = mediator, Account = account, Collector = collector, Colleague = colleague, Branch = branch,
            Issued = issued,
            Create = new CreateRemarkCommandHandler(repo, mediator.Object, new FixedClock(), lookups),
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

    // ---------------- Lookup Master catalogue (FINNOVA-70 change request) ----------------

    [Fact]
    public async Task References_ReadTheCatalogueFromLookupMaster()
    {
        var c = await NewAsync();
        c.Lookups.Add(DiaryRules.TypeLookupType, "Legal", "Legal action");
        c.Lookups.Add(DiaryRules.SubTypeLookupType, "Legal.Notice", "Legal notice");
        var refs = await new GetDiaryReferencesQueryHandler(c.Repo, new FixedClock(), c.Lookups)
            .Handle(new GetDiaryReferencesQuery(c.Collector.Id), default);
        Assert.Equal(new[] { "CRS", "Collections", "Delinquency", "General", "Legal" }, refs.RemarkTypes.Select(t => t.Code));
        Assert.Contains(refs.RemarkTypes.Single(t => t.Code == "Collections").SubTypes, s => s.Code == "PTP" && s.Label == "PTP");
        var legal = refs.RemarkTypes.Single(t => t.Code == "Legal");
        Assert.Equal("Legal action", legal.Label);
        Assert.Equal("Notice", legal.SubTypes.Single().Code);
    }

    [Fact]
    public async Task Create_AcceptsAnAdministratorAddedType_AndRejectsARemovedOne()
    {
        var c = await NewAsync();
        c.Lookups.Add(DiaryRules.TypeLookupType, "Legal", "Legal");
        c.Lookups.Add(DiaryRules.SubTypeLookupType, "Legal.Notice", "Notice");
        var ok = await c.Create.Handle(new CreateRemarkCommand(Req(c) with { RemarkType = "Legal", RemarkSubType = "Notice" }, c.Collector.Id, null), default);
        Assert.Equal("Legal", ok.RemarkType);

        c.Lookups.Remove(DiaryRules.SubTypeLookupType, "Collections.PTP");           // deactivated in Lookup Master
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() => c.Create.Handle(new CreateRemarkCommand(Req(c), c.Collector.Id, null), default));
        // a sub-type of another type is not valid for this type
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() => c.Create.Handle(
            new CreateRemarkCommand(Req(c) with { RemarkType = "CRS", RemarkSubType = "PTP" }, c.Collector.Id, null), default));
    }

    // ---------------- Edit ----------------

    private static async Task<RemarkResponse> OpenTask(Ctx c, RemarkVisibility vis = RemarkVisibility.General)
        => await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.SelfFollowUp, vis, new DateOnly(2026, 11, 20)), c.Collector.Id, null), default);

    private static EditRemarkRequest EditReq(RemarkResponse r, string? type = null, string? sub = null, string? comments = null,
        RemarkVisibility? vis = null, DateOnly? date = null, bool keepDate = true, string? rowVersion = null)
        => new(type ?? r.RemarkType, sub ?? r.RemarkSubType, comments ?? r.Comments, vis ?? r.Visibility,
            keepDate ? r.NextActionDate : date, rowVersion ?? r.RowVersion);

    [Fact]
    public async Task Edit_ByTheAuthor_ChangesTheRemark_KeepsTheReference_AndWritesAnImmutableHistoryRow()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        var edited = await c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, "CRS", "Query", "Customer disputes", RemarkVisibility.Confidential, new DateOnly(2026, 11, 25), false), c.Collector.Id), default);

        Assert.Equal(r.ReferenceNumber, edited.ReferenceNumber);
        Assert.Equal(("CRS", "Query", "Customer disputes", RemarkVisibility.Confidential, new DateOnly(2026, 11, 25)),
            (edited.RemarkType, edited.RemarkSubType, edited.Comments, edited.Visibility, edited.NextActionDate));
        Assert.Equal(1, edited.EditCount);

        var detail = await new GetRemarkDetailQueryHandler(c.Repo, new FixedClock()).Handle(new GetRemarkDetailQuery(r.Id, c.Collector.Id), default);
        var edit = Assert.Single(detail.Edits);
        Assert.Equal(c.Collector.Id, edit.EditorUserId);
        Assert.Equal("Collections", edit.OldValues["remarkType"]);
        Assert.Equal("CRS", edit.NewValues["remarkType"]);
        Assert.Equal("2026-11-20", edit.OldValues["nextActionDate"]);
        Assert.Equal("2026-11-25", edit.NewValues["nextActionDate"]);
        Assert.Equal(new DateTime(2026, 11, 10, 6, 0, 0, DateTimeKind.Utc), edit.EditedAtUtc);
    }

    [Fact]
    public async Task Edit_WithNoChange_WritesNoHistory()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        var same = await c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r), c.Collector.Id), default);
        Assert.Equal(0, same.EditCount);
        Assert.Empty(c.Db.DebtCollectorRemarkEdits);
    }

    [Fact]
    public async Task Edit_ByAnotherUser_IsForbidden_EvenForTheAssignee()
    {
        var c = await NewAsync();
        var r = await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.AssignCall, date: new DateOnly(2026, 11, 20),
            branch: c.Branch.Id, user: c.Colleague.Id), c.Collector.Id, null), default);
        await Assert.ThrowsAsync<DebtCollectorDiaryForbiddenException>(() =>
            c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, comments: "hijack"), c.Colleague.Id), default));
        Assert.Empty(c.Db.DebtCollectorRemarkEdits);
    }

    [Fact]
    public async Task Edit_OfAConfidentialRemark_ByAnOutsider_IsNotFound()
    {
        var c = await NewAsync();
        var r = await OpenTask(c, RemarkVisibility.Confidential);
        await Assert.ThrowsAsync<DebtCollectorDiaryNotFoundException>(() =>
            c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, comments: "x"), c.Colleague.Id), default));
    }

    [Fact]
    public async Task Edit_AfterTheTaskIsClosedOrReassigned_IsRejectedWith409()
    {
        var c = await NewAsync();
        var closed = await OpenTask(c);
        var afterClose = await c.Close.Handle(new CloseRemarkCommand(closed.Id, null, c.Collector.Id), default);
        await Assert.ThrowsAsync<DebtCollectorDiaryConflictException>(() =>
            c.Edit.Handle(new EditRemarkCommand(closed.Id, EditReq(afterClose, comments: "late"), c.Collector.Id), default));

        var first = await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.AssignCall, date: new DateOnly(2026, 11, 20),
            branch: c.Branch.Id, user: c.Colleague.Id), c.Collector.Id, null), default);
        await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.SelfFollowUp, date: new DateOnly(2026, 11, 25), parent: first.Id), c.Colleague.Id, null), default);
        var reloaded = (await c.Repo.GetRemarkAsync(first.Id, default))!;
        Assert.Equal(RemarkTaskStatus.Reassigned, reloaded.TaskStatus);
        await Assert.ThrowsAsync<DebtCollectorDiaryConflictException>(() =>
            c.Edit.Handle(new EditRemarkCommand(first.Id, EditReq(first, comments: "late"), c.Collector.Id), default));
    }

    [Fact]
    public async Task Edit_WithAStaleRowVersion_IsRejectedWith409_AndTheSecondEditDoesNotOverwrite()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        var first = await c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, comments: "first"), c.Collector.Id), default);
        Assert.NotEqual(r.RowVersion, first.RowVersion);
        await Assert.ThrowsAsync<DebtCollectorDiaryConflictException>(() =>
            c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, comments: "second, from the old copy"), c.Collector.Id), default));
        Assert.Equal("first", (await c.Repo.GetRemarkAsync(r.Id, default))!.Comments);
        Assert.Single(c.Db.DebtCollectorRemarkEdits);
        // with the fresh version the next edit goes through
        var third = await c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(first, comments: "third"), c.Collector.Id), default);
        Assert.Equal(2, third.EditCount);
    }

    [Fact]
    public async Task SetExpectedRowVersion_MakesAStaleSaveFailInTheDatabase()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        var row = (await c.Repo.GetRemarkAsync(r.Id, default))!;
        c.Repo.SetExpectedRowVersion(row, Convert.FromBase64String(r.RowVersion).Select(b => (byte)(b ^ 0xFF)).ToArray());
        row.Comments = "changed";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => c.Repo.SaveAsync(default));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64!")]
    public async Task Edit_WithoutAValidRowVersion_IsRejectedWith400(string version)
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() =>
            c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, comments: "x", rowVersion: version), c.Collector.Id), default));
    }

    [Fact]
    public async Task Edit_AppliesTheCreateRules_ToCommentsTypeAndDate()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() => c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, comments: " "), c.Collector.Id), default));
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() => c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, comments: new string('x', 501)), c.Collector.Id), default));
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() => c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, sub: "Nope"), c.Collector.Id), default));
        var today = await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() =>
            c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, date: new DateOnly(2026, 11, 10), keepDate: false), c.Collector.Id), default));
        Assert.Equal("Next Action Date must be a future date", today.Message);
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() =>   // a follow-up needs its date
            c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, date: null, keepDate: false), c.Collector.Id), default));
        Assert.Empty(c.Db.DebtCollectorRemarkEdits);
    }

    [Fact]
    public async Task Edit_OfCommentsOnly_IsAllowedWhenTheUnchangedDateIsNowOverdue_AndAnUnchangedInactiveTypeStaysValid()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        var row = (await c.Repo.GetRemarkAsync(r.Id, default))!;
        row.NextActionDate = new DateOnly(2026, 11, 5);                                // overdue now
        await c.Db.SaveChangesAsync();
        c.Lookups.Remove(DiaryRules.SubTypeLookupType, "Collections.PTP");              // type deactivated since the remark was written
        var current = (await c.Repo.GetRemarkAsync(r.Id, default))!;
        var dto = (await new GetRemarkDetailQueryHandler(c.Repo, new FixedClock()).Handle(new GetRemarkDetailQuery(r.Id, c.Collector.Id), default)).Remark;
        Assert.Equal(current.NextActionDate, dto.NextActionDate);

        var edited = await c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(dto, comments: "Customer called back"), c.Collector.Id), default);
        Assert.Equal("Customer called back", edited.Comments);
        Assert.Equal("PTP", edited.RemarkSubType);
    }

    [Fact]
    public async Task Edit_ByACollectorWhoLostTheAssignment_IsForbidden()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        c.Db.DebtCollectorMasters.Add(new DebtCollectorMaster { Code = "DC1", Name = "C", EntityId = Guid.NewGuid(), UserAccountId = c.Collector.Id, CreatedBy = "t", UpdatedBy = "t" });
        await c.Db.SaveChangesAsync();                                                  // now a collector, with no assignment to the account
        await Assert.ThrowsAsync<DebtCollectorDiaryForbiddenException>(() =>
            c.Edit.Handle(new EditRemarkCommand(r.Id, EditReq(r, comments: "x"), c.Collector.Id), default));
    }

    // ---------------- Images ----------------

    private static readonly byte[] Jpg = { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4 };
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2 };
    private static DiaryImageUpload Up(string name = "photo.jpg", string? type = "image/jpeg", byte[]? bytes = null) => new(name, type, bytes ?? Jpg);

    [Fact]
    public async Task AddImages_StoresBytesInTheStore_AndOnlyMetadataAndKeyInTheDatabase()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        var added = await c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { Up(), Up("scan.png", "image/png", Png) }, c.Collector.Id), default);

        Assert.Equal(2, added.Count);
        Assert.Equal(new[] { "image/jpeg", "image/png" }, added.Select(a => a.ContentType));
        Assert.Equal(2, c.Store.Blobs.Count);
        var row = c.Db.DebtCollectorRemarkImages.First(i => i.FileName == "photo.jpg");
        Assert.Equal(Jpg.Length, row.SizeBytes);
        Assert.Equal(64, row.ContentHash.Length);
        Assert.True(c.Store.Blobs.ContainsKey(row.StorageKey));
        var detail = await new GetRemarkDetailQueryHandler(c.Repo, new FixedClock()).Handle(new GetRemarkDetailQuery(r.Id, c.Collector.Id), default);
        Assert.Equal(2, detail.Images.Count);
        Assert.True(detail.CanEdit);
        Assert.Equal(2, detail.Remark.ImageCount);
    }

    [Theory]
    [InlineData("a.jpg", "image/jpeg", "png")]          // png bytes declared as jpeg
    [InlineData("a.pdf", "application/pdf", "jpg")]     // not an image type
    [InlineData("a.gif", "image/gif", "jpg")]
    [InlineData("a.jpg", null, "jpg")]
    [InlineData("a.jpg", "image/jpeg", "empty")]
    [InlineData("a.jpg", "image/jpeg", "text")]         // no magic bytes
    [InlineData("a.jpg", "image/jpeg", "big")]          // over 5 MB
    public async Task AddImages_RejectsWrongTypeMagicBytesEmptyAndOversize_AndStoresNothing(string name, string? type, string kind)
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        var bytes = kind switch
        {
            "png" => Png, "empty" => Array.Empty<byte>(), "text" => new byte[] { 1, 2, 3, 4 },
            "big" => new byte[DiaryRules.MaxImageBytes + 1].Select((_, i) => i < 3 ? new byte[] { 0xFF, 0xD8, 0xFF }[i] : (byte)0).ToArray(),
            _ => Jpg,
        };
        await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() =>
            c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { new DiaryImageUpload(name, type, bytes) }, c.Collector.Id), default));
        Assert.Empty(c.Store.Blobs);
        Assert.Empty(c.Db.DebtCollectorRemarkImages);
    }

    [Fact]
    public async Task AddImages_ExactlyFiveMegabytes_IsAccepted_AndASixthImageIsRejected()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        var five = new byte[DiaryRules.MaxImageBytes];
        Jpg.CopyTo(five, 0);
        await c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { new DiaryImageUpload("big.jpg", "image/jpeg", five) }, c.Collector.Id), default);
        await c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, Enumerable.Range(0, 4).Select(_ => Up()).ToList(), c.Collector.Id), default);
        var ex = await Assert.ThrowsAsync<DebtCollectorDiaryValidationException>(() =>
            c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { Up() }, c.Collector.Id), default));
        Assert.Contains("at most 5", ex.Message);
        Assert.Equal(5, c.Db.DebtCollectorRemarkImages.Count());
    }

    [Fact]
    public async Task AddImages_AnotherUserOrAClosedTask_IsRejected()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        await Assert.ThrowsAsync<DebtCollectorDiaryForbiddenException>(() =>
            c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { Up() }, c.Colleague.Id), default));
        await c.Close.Handle(new CloseRemarkCommand(r.Id, null, c.Collector.Id), default);
        await Assert.ThrowsAsync<DebtCollectorDiaryConflictException>(() =>
            c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { Up() }, c.Collector.Id), default));
        Assert.Empty(c.Db.DebtCollectorRemarkImages);
    }

    [Fact]
    public async Task AddImages_WhenStorageFails_SavesNoRowsAndRemovesWhatWasStored()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        await c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { Up() }, c.Collector.Id), default);
        c.Store.FailPuts = true;
        await Assert.ThrowsAsync<DebtCollectorDiaryStorageException>(() =>
            c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { Up("two.jpg") }, c.Collector.Id), default));
        Assert.Single(c.Db.DebtCollectorRemarkImages);
        Assert.Single(c.Store.Blobs);
    }

    [Fact]
    public async Task GetImage_FollowsTheVisibilityOfTheRemark()
    {
        var c = await NewAsync();
        var other = User("C3");
        c.Db.UserAccounts.Add(other);
        await c.Db.SaveChangesAsync();
        var r = await c.Create.Handle(new CreateRemarkCommand(Req(c, RemarkActionType.AssignCall, RemarkVisibility.Confidential,
            new DateOnly(2026, 11, 20), c.Branch.Id, c.Colleague.Id), c.Collector.Id, null), default);
        var img = (await c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { Up() }, c.Collector.Id), default)).Single();

        foreach (var who in new[] { c.Collector.Id, c.Colleague.Id })                  // sender and assignee
        {
            var content = await c.GetImage.Handle(new GetRemarkImageQuery(r.Id, img.Id, who), default);
            Assert.Equal("image/jpeg", content.ContentType);
            using var ms = new MemoryStream();
            await content.Content.CopyToAsync(ms);
            Assert.Equal(Jpg, ms.ToArray());
        }
        await Assert.ThrowsAsync<DebtCollectorDiaryNotFoundException>(() => c.GetImage.Handle(new GetRemarkImageQuery(r.Id, img.Id, other.Id), default));
        await Assert.ThrowsAsync<DebtCollectorDiaryNotFoundException>(() => c.GetImage.Handle(new GetRemarkImageQuery(r.Id, Guid.NewGuid(), c.Collector.Id), default));
    }

    [Fact]
    public async Task DeleteImage_IsASoftDelete_ByTheAuthorOnly_AndHidesTheImage()
    {
        var c = await NewAsync();
        var r = await OpenTask(c);
        var img = (await c.AddImages.Handle(new AddRemarkImagesCommand(r.Id, new[] { Up() }, c.Collector.Id), default)).Single();

        await Assert.ThrowsAsync<DebtCollectorDiaryForbiddenException>(() => c.DeleteImage.Handle(new DeleteRemarkImageCommand(r.Id, img.Id, c.Colleague.Id), default));
        await c.DeleteImage.Handle(new DeleteRemarkImageCommand(r.Id, img.Id, c.Collector.Id), default);

        var row = c.Db.DebtCollectorRemarkImages.Single();
        Assert.True(row.IsDeleted);
        Assert.Equal(c.Collector.Id, row.DeletedByUserId);
        Assert.NotNull(row.DeletedAtUtc);
        Assert.Single(c.Store.Blobs);                                                  // bytes are kept
        await Assert.ThrowsAsync<DebtCollectorDiaryNotFoundException>(() => c.GetImage.Handle(new GetRemarkImageQuery(r.Id, img.Id, c.Collector.Id), default));
        await Assert.ThrowsAsync<DebtCollectorDiaryNotFoundException>(() => c.DeleteImage.Handle(new DeleteRemarkImageCommand(r.Id, img.Id, c.Collector.Id), default));
        var detail = await new GetRemarkDetailQueryHandler(c.Repo, new FixedClock()).Handle(new GetRemarkDetailQuery(r.Id, c.Collector.Id), default);
        Assert.Empty(detail.Images);
        Assert.Equal(0, detail.Remark.ImageCount);
    }
}
