using Finnova.Models.Contracts.DraweeBanks;
using Finnova.Models.Domain.Entities;
using Finnova.Repository.Context;
using Finnova.Repository.Repositories;
using Finnova.Service.DraweeBank.Commands.UpdateDraweeBank;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Finnova.Tests.Integration;

public class DraweeBankUpdateTests
{
    [Fact]
    public async Task Update_SynchronizesExistingAndNewChildrenAndRemovesOmittedBranches()
    {
        var databaseName = "DraweeBankUpdate-" + Guid.NewGuid();
        await using var context = CreateContext(databaseName);
        var bank = CreateBank();
        context.DraweeBanks.Add(bank);
        await context.SaveChangesAsync();

        var existingBranchId = bank.Branches.Single(branch => branch.PlaceCode == "MUM").Id;
        var handler = new UpdateDraweeBankCommandHandler(
            new DraweeBankRepository(context),
            new DraweeBankAuditRepository(context));
        var command = new UpdateDraweeBankCommand(
            bank.Id,
            "Updated Bank",
            new[]
            {
                new DraweeBranchRequest(
                    "MUM", "Mumbai Updated", "New address", "400002",
                    new DateTime(2025, 2, 1), new DateTime(2025, 12, 31)),
                new DraweeBranchRequest(
                    "BLR", "Bengaluru", "MG Road", "560001",
                    new DateTime(2025, 3, 1), null)
            },
            new RestrictionDetailRequest(
                4, new DateTime(2025, 1, 1), new DateTime(2025, 12, 31)),
            "admin");

        var response = await handler.Handle(command, CancellationToken.None);

        await using var verificationContext = CreateContext(databaseName);
        var savedBank = await verificationContext.DraweeBanks
            .Include(item => item.Branches)
            .Include(item => item.Restriction)
            .SingleAsync(item => item.Id == bank.Id);
        var savedMumbaiBranch = Assert.Single(savedBank.Branches, branch => branch.PlaceCode == "MUM");

        Assert.Equal("Updated Bank", response.BankName);
        Assert.Equal(existingBranchId, savedMumbaiBranch.Id);
        Assert.Equal("Mumbai Updated", savedMumbaiBranch.PlaceName);
        Assert.Equal(new DateTime(2025, 2, 1), savedMumbaiBranch.StartDate);
        Assert.Equal(new DateTime(2025, 12, 31), savedMumbaiBranch.EndDate);
        Assert.Contains(savedBank.Branches, branch => branch.PlaceCode == "BLR");
        Assert.DoesNotContain(savedBank.Branches, branch => branch.PlaceCode == "DEL");
        Assert.NotNull(savedBank.Restriction);
        Assert.Equal(4, savedBank.Restriction.ClearingDays);
        Assert.Equal(new DateTime(2025, 1, 1), savedBank.Restriction.StartDate);
        Assert.Equal(new DateTime(2025, 12, 31), savedBank.Restriction.EndDate);
        Assert.Single(await verificationContext.DraweeBankAuditEntries.ToListAsync());
    }

    [Fact]
    public async Task Update_UnchangedAggregateDoesNotWriteAudit()
    {
        var databaseName = "DraweeBankNoOpUpdate-" + Guid.NewGuid();
        await using var context = CreateContext(databaseName);
        var bank = CreateBank();
        context.DraweeBanks.Add(bank);
        await context.SaveChangesAsync();
        var originalUpdatedAt = bank.UpdatedAt;
        var restriction = bank.Restriction!;

        var handler = new UpdateDraweeBankCommandHandler(
            new DraweeBankRepository(context),
            new DraweeBankAuditRepository(context));
        await handler.Handle(new UpdateDraweeBankCommand(
            bank.Id,
            bank.BankName,
            bank.Branches.Select(branch => new DraweeBranchRequest(
                branch.PlaceCode, branch.PlaceName, branch.Address, branch.PostalCode,
                branch.StartDate, branch.EndDate)).ToArray(),
            new RestrictionDetailRequest(
                restriction.ClearingDays, restriction.StartDate, restriction.EndDate),
            "admin"), CancellationToken.None);

        Assert.Equal(originalUpdatedAt, bank.UpdatedAt);
        Assert.Empty(await context.DraweeBankAuditEntries.ToListAsync());
    }

    [Fact]
    public async Task Update_AddsRestrictionWhenAggregateDoesNotHaveOne()
    {
        var databaseName = "DraweeBankAddRestriction-" + Guid.NewGuid();
        await using var context = CreateContext(databaseName);
        var bank = CreateBank();
        bank.Restriction = null;
        context.DraweeBanks.Add(bank);
        await context.SaveChangesAsync();

        var handler = new UpdateDraweeBankCommandHandler(
            new DraweeBankRepository(context),
            new DraweeBankAuditRepository(context));
        await handler.Handle(new UpdateDraweeBankCommand(
            bank.Id,
            bank.BankName,
            bank.Branches.Select(branch => new DraweeBranchRequest(
                branch.PlaceCode, branch.PlaceName, branch.Address, branch.PostalCode,
                branch.StartDate, branch.EndDate)).ToArray(),
            new RestrictionDetailRequest(
                3, new DateTime(2025, 1, 1), new DateTime(2025, 12, 31)),
            "admin"), CancellationToken.None);

        await using var verificationContext = CreateContext(databaseName);
        var savedBank = await verificationContext.DraweeBanks
            .Include(item => item.Restriction)
            .SingleAsync(item => item.Id == bank.Id);

        Assert.NotNull(savedBank.Restriction);
        Assert.Equal(3, savedBank.Restriction.ClearingDays);
        Assert.Equal(new DateTime(2025, 1, 1), savedBank.Restriction.StartDate);
        Assert.Equal(new DateTime(2025, 12, 31), savedBank.Restriction.EndDate);
    }

    private static FinnovaDbContext CreateContext(string databaseName)
    {
        var options = new DbContextOptionsBuilder<FinnovaDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        return new FinnovaDbContext(options);
    }

    private static DraweeBank CreateBank()
    {
        var bank = new DraweeBank
        {
            BankCode = "HDFC",
            BankName = "HDFC Bank Ltd"
        };
        bank.Branches =
        [
            new DraweeBranch
            {
                DraweeBankId = bank.Id,
                PlaceCode = "MUM",
                PlaceName = "Mumbai",
                Address = "Fort",
                PostalCode = "400001",
                StartDate = new DateTime(2024, 1, 1),
                EndDate = new DateTime(2024, 12, 31)
            },
            new DraweeBranch
            {
                DraweeBankId = bank.Id,
                PlaceCode = "DEL",
                PlaceName = "Delhi",
                Address = "Connaught Place",
                PostalCode = "110001",
                StartDate = new DateTime(2024, 1, 1)
            }
        ];
        bank.Restriction = new RestrictionDetail
        {
            DraweeBankId = bank.Id,
            ClearingDays = 2,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(2024, 12, 31)
        };
        return bank;
    }
}
