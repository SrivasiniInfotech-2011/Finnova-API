using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Repository.Repositories;
using Finnova.Service.DebtCollection;
using Finnova.Service.DebtCollection.Commands;
using Finnova.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace Finnova.Tests.Unit;

public class AllocationRuleHandlerTests
{
    private static async Task<(CreateAllocationRuleCommandHandler Handler, FinnovaDbContext Db, DebtCollectorMaster Collector, DebtCollectionRepository Repo)> NewAsync()
    {
        var db = new FinnovaDbContext(new DbContextOptionsBuilder<FinnovaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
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
            DaySlabs = { new AgingDaySlab { Code = "B1", Description = "Slab B1", FromDay = 0, ToDay = 30, Category = BucketCategory.Dlinq } },
        }, null, CancellationToken.None);

        var repo = new DebtCollectionRepository(db);
        var guard = new AllocationRuleGuard(repo, aging, Mock.Of<ILineOfBusinessReferencePort>(), Mock.Of<IBranchReferencePort>());
        return (new CreateAllocationRuleCommandHandler(repo, guard), db, collector, repo);
    }

    private static CreateAllocationRuleCommand Cmd(Guid collector, string code = "R1", string slab = "B1") =>
        new(code, collector, slab, null, null, null, null, null, null, "admin-1");

    [Fact]
    public async Task Create_PersistsWithDefaults_AndWritesAudit()
    {
        var (handler, db, collector, _) = await NewAsync();
        var result = await handler.Handle(Cmd(collector.Id), CancellationToken.None);

        Assert.Equal(100, result.Priority);
        Assert.True(result.IsActive);
        Assert.Equal("DC-01", result.DebtCollectorCode);
        Assert.Equal(1, await db.DebtCollectorRuleAuditEntries.CountAsync(x => x.Action == AllocationRuleAuditAction.Create));
    }

    [Fact]
    public async Task DuplicateCode_IsConflict()
    {
        var (handler, _, collector, _) = await NewAsync();
        await handler.Handle(Cmd(collector.Id), CancellationToken.None);
        await Assert.ThrowsAsync<DebtCollectionConflictException>(() =>
            handler.Handle(Cmd(collector.Id), CancellationToken.None));   // same code and same criteria
    }

    [Fact]
    public async Task UnknownSlab_IsValidationError()
    {
        var (handler, _, collector, _) = await NewAsync();
        await Assert.ThrowsAsync<DebtCollectionValidationException>(() =>
            handler.Handle(Cmd(collector.Id, slab: "NOPE"), CancellationToken.None));
    }

    [Fact]
    public async Task InactiveCollector_IsValidationError()
    {
        var (handler, db, collector, _) = await NewAsync();
        collector.IsActive = false;
        db.DebtCollectorMasters.Update(collector);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<DebtCollectionValidationException>(() =>
            handler.Handle(Cmd(collector.Id), CancellationToken.None));
    }

    [Fact]
    public void Validator_RejectsBadPriorityAndCapacity()
    {
        var cmd = new CreateAllocationRuleCommand("R1", Guid.NewGuid(), "B1", null, null, null, 0, 0, null, "admin-1");
        var result = new CreateAllocationRuleCommandValidator().Validate(cmd);
        Assert.False(result.IsValid);
        Assert.Equal(2, result.Errors.Count);
    }
}
