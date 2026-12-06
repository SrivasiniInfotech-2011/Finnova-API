using Finnova.Models.Contracts.DebtCollectorMaster;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Repository.Repositories;
using Finnova.Service.CollectorMaster;
using Finnova.Service.CollectorMaster.Commands;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Finnova.Tests.Unit;

public class DebtCollectorMasterHandlerTests
{
    private static readonly Guid Lob = Guid.NewGuid();
    private static readonly Guid Branch = Guid.NewGuid();

    private sealed class Ctx
    {
        public required FinnovaDbContext Db { get; init; }
        public required DebtCollectorMasterRepository Repo { get; init; }
        public required CreateDebtCollectorCommandHandler Create { get; init; }
        public required UpdateDebtCollectorCommandHandler Update { get; init; }
        public required EntityMaster Entity { get; init; }
        public required UserAccount User { get; init; }
    }

    private static async Task<Ctx> NewAsync(DebtCollectorScopeMode mode = DebtCollectorScopeMode.LobBranch)
    {
        var db = new FinnovaDbContext(new DbContextOptionsBuilder<FinnovaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var entity = new EntityMaster { Code = "AGY01", Name = "Agency One", EntityType = EntityType.DebtCollector };
        var user = new UserAccount { UserCode = "U001", UserName = "ahmed", Name = "Ahmed", IsActive = true };
        db.Entities.Add(entity);
        db.Set<UserAccount>().Add(user);
        await db.SaveChangesAsync();

        var repo = new DebtCollectorMasterRepository(db);
        var lob = new Mock<ILineOfBusinessReferencePort>();
        lob.Setup(p => p.ExistsActiveAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var branch = new Mock<IBranchReferencePort>();
        branch.Setup(p => p.ExistsActiveAsync(Branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var checks = new CollectorChecks(repo, lob.Object, branch.Object,
            Options.Create(new DebtCollectorMasterOptions { ScopeMode = mode }));

        return new Ctx
        {
            Db = db, Repo = repo, Entity = entity, User = user,
            Create = new CreateDebtCollectorCommandHandler(repo, checks),
            Update = new UpdateDebtCollectorCommandHandler(repo, checks),
        };
    }

    private static CreateDebtCollectorCommand Employee(Ctx c, string code = "dc01") =>
        new(code, c.Entity.Id, DebtCollectorType.Employee, c.User.Id, null, null, Lob, Branch, null, null,
            new List<DebtCollectorTargetDto> { new(202612, null, 1_000_000, 2.5m, null) }, "admin-1");

    [Fact]
    public async Task Create_Employee_CopiesNameUppercasesCodeAndAudits()
    {
        var c = await NewAsync();
        var result = await c.Create.Handle(Employee(c), CancellationToken.None);

        Assert.Equal("DC01", result.Code);
        Assert.Equal("Ahmed", result.Name);
        Assert.Equal("AGY01", result.EntityCode);
        Assert.True(result.IsActive);
        Assert.Single(result.Targets);
        Assert.Equal(1, await c.Db.DebtCollectorAuditEntries.CountAsync(x => x.Action == DebtCollectorAuditAction.Create));
    }

    [Fact]
    public async Task DuplicateCode_And_SecondRowForSameEmployee_AreConflicts()
    {
        var c = await NewAsync();
        await c.Create.Handle(Employee(c), CancellationToken.None);
        await Assert.ThrowsAsync<DebtCollectorMasterConflictException>(() => c.Create.Handle(Employee(c, "DC01"), CancellationToken.None));
        await Assert.ThrowsAsync<DebtCollectorMasterConflictException>(() => c.Create.Handle(Employee(c, "DC02"), CancellationToken.None));
    }

    [Fact]
    public async Task ThirdParty_NeedsNameAndAddress()
    {
        var c = await NewAsync();
        var cmd = new CreateDebtCollectorCommand("TP01", c.Entity.Id, DebtCollectorType.ThirdParty, null, null, null,
            Lob, Branch, null, null, new List<DebtCollectorTargetDto>(), "admin-1");
        var ex = await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(cmd, CancellationToken.None));
        Assert.Contains("Name is required", ex.Message);
        Assert.Contains("Address is required", ex.Message);
    }

    [Fact]
    public async Task ScopeMustMatchMode()
    {
        var c = await NewAsync(DebtCollectorScopeMode.Company);
        await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(Employee(c), CancellationToken.None));
    }

    [Fact]
    public async Task InactiveEntity_IsRejected()
    {
        var c = await NewAsync();
        c.Entity.IsActive = false;
        c.Db.Entities.Update(c.Entity);
        await c.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(Employee(c), CancellationToken.None));
    }

    [Fact]
    public async Task Update_ReplacesTargets_AndKeepsCodeAndType()
    {
        var c = await NewAsync();
        var created = await c.Create.Handle(Employee(c), CancellationToken.None);

        var updated = await c.Update.Handle(new UpdateDebtCollectorCommand(
            created.Id, c.Entity.Id, c.User.Id, null, null, Lob, Branch, null, null,
            new List<DebtCollectorTargetDto> { new(202701, null, 5, 1, 0.5m), new(202702, null, 6, 1, null) }, "admin-2"), CancellationToken.None);

        Assert.Equal("DC01", updated.Code);
        Assert.Equal(DebtCollectorType.Employee, updated.CollectorType);
        Assert.Equal(new[] { 202701, 202702 }, updated.Targets.Select(t => t.Period));
        Assert.Equal(2, await c.Db.DebtCollectorTargets.CountAsync());
        Assert.Equal(1, await c.Db.DebtCollectorAuditEntries.CountAsync(x => x.Action == DebtCollectorAuditAction.Update));
    }

    [Fact]
    public async Task Escalation_CannotBeTheCollectorOrTheSamePerson()
    {
        var c = await NewAsync();
        var other = new UserAccount { UserCode = "U002", UserName = "khalid", Name = "Khalid", IsActive = true };
        c.Db.Set<UserAccount>().Add(other);
        await c.Db.SaveChangesAsync();

        var self = Employee(c) with { NextLevelUserId = c.User.Id };
        await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(self, CancellationToken.None));

        var same = Employee(c) with { NextLevelUserId = other.Id, SuperLevelUserId = other.Id };
        await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(same, CancellationToken.None));

        var fine = Employee(c) with { NextLevelUserId = other.Id };
        Assert.Equal(other.Id, (await c.Create.Handle(fine, CancellationToken.None)).NextLevelUserId);
    }
}
