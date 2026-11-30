using Finnova.Models.Domain.Entities;
using Finnova.Service.UserManagement.Queries.References;
using Finnova.Tests.Infrastructure;
using Xunit;

namespace Finnova.Tests.Unit;

public class RoleCenterReferenceQueryHandlerTests
{
    [Fact]
    public async Task GetRoleCenters_ReturnsActiveDatabaseRowsWithoutAllSentinel()
    {
        var repository = new InMemoryUserManagementRepository();
        repository.RoleCenters.AddRange(new[]
        {
            new RoleCenter { Name = "System Admin", IsActive = true },
            new RoleCenter { Name = "Inactive", IsActive = false },
            new RoleCenter { Name = "Origination", IsActive = true },
        });
        var handler = new GetRoleCentersQueryHandler(repository);

        var result = await handler.Handle(new GetRoleCentersQuery(), CancellationToken.None);

        Assert.Equal(new[] { "Origination", "System Admin" }, result.Select(item => item.Code));
        Assert.All(result, item => Assert.Equal(item.Code, item.Label));
    }

    [Fact]
    public async Task GetRoleCenterPrograms_ReturnsOnlyProgramsMappedToTheSelectedRoleCenter()
    {
        var repository = new InMemoryUserManagementRepository();
        var systemAdmin = new RoleCenter { Id = new Guid("00000000-0000-0000-0003-000000000001"), Name = "System Admin" };
        var origination = new RoleCenter { Id = new Guid("00000000-0000-0000-0003-000000000002"), Name = "Origination" };
        var operations = new RoleCenter { Id = new Guid("00000000-0000-0000-0003-000000000003"), Name = "Operations" };
        var courtMaster = new ScreenProgram
        {
            Id = new Guid("00000000-0000-0000-0001-000000000005"),
            ProgramName = "CourtMaster", DisplayName = "Court Master", IsActive = true
        };
        var applicationProcessing = new ScreenProgram
        {
            Id = new Guid("00000000-0000-0000-0001-000000000017"),
            ProgramName = "ApplicationProcessing", DisplayName = "Application Processing", IsActive = true
        };
        var receiptProcessing = new ScreenProgram
        {
            Id = new Guid("00000000-0000-0000-0001-000000000023"),
            ProgramName = "ReceiptProcessing", DisplayName = "Receipt Processing", IsActive = true
        };
        var inactiveProgram = new ScreenProgram
        {
            Id = Guid.NewGuid(), ProgramName = "InactiveProgram", DisplayName = "Inactive", IsActive = false
        };
        repository.RoleCenters.AddRange(new[] { systemAdmin, origination, operations });
        repository.Programs.AddRange(new[] { courtMaster, applicationProcessing, receiptProcessing, inactiveProgram });
        repository.RoleCenterProgramMappings.AddRange(new[]
        {
            new RoleCenterProgram { RoleCenterId = systemAdmin.Id, ProgramId = courtMaster.Id },
            new RoleCenterProgram { RoleCenterId = origination.Id, ProgramId = applicationProcessing.Id },
            new RoleCenterProgram { RoleCenterId = operations.Id, ProgramId = receiptProcessing.Id },
            new RoleCenterProgram { RoleCenterId = operations.Id, ProgramId = inactiveProgram.Id },
        });
        var handler = new GetRoleCenterProgramsQueryHandler(repository);

        var result = await handler.Handle(
            new GetRoleCenterProgramsQuery("Operations"), CancellationToken.None);

        Assert.Equal(new[] { "ReceiptProcessing" }, result.Select(row => row.ProgramName));
        Assert.All(result, row =>
        {
            Assert.Equal("Operations", row.RoleCenterName);
            Assert.False(row.CanAdd);
            Assert.False(row.CanModify);
            Assert.False(row.CanQuery);
            Assert.False(row.CanDelete);
        });
        Assert.Contains((await handler.Handle(
            new GetRoleCenterProgramsQuery("System Admin"), CancellationToken.None)),
            row => row.ProgramName == "CourtMaster");
        Assert.DoesNotContain(result, row => row.ProgramName == "CourtMaster");
    }
}
