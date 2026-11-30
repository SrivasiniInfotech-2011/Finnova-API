using System.Security.Claims;
using Finnova.Models.Domain.Entities;
using Finnova.Service.Authorization;
using Finnova.Tests.Infrastructure;
using Xunit;

namespace Finnova.Tests.Unit;

public sealed class ProgramAccessServiceTests
{
    private static readonly Guid LobId = Guid.NewGuid();
    private static readonly Guid LocationId = Guid.NewGuid();
    private static readonly Guid OtherLocationId = Guid.NewGuid();

    private static ClaimsPrincipal User(Guid id, string role = "User") =>
        new(new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, id.ToString()),
                new Claim(ClaimTypes.Role, role)
            },
            "test"));

    private static (InMemoryUserManagementRepository Repository, Guid UserId, Guid ProgramId) Seed(
        bool canQuery = true,
        bool canAdd = false,
        bool canModify = false,
        bool canDelete = false,
        string programName = "LookupMaster",
        string roleCenterName = "System Admin")
    {
        var repository = new InMemoryUserManagementRepository();
        var userId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        repository.Users.Add(new UserAccount { Id = userId, IsActive = true });
        repository.Programs.Add(new ScreenProgram
        {
            Id = programId,
            ProgramName = programName,
            IsActive = true
        });
        repository.Lobs.Add(new LineOfBusiness { Id = LobId, IsActive = true });
        repository.Access.Add(new UserAccessAssignment
        {
            UserAccountId = userId,
            LineOfBusinessId = LobId,
            RoleCenterName = roleCenterName,
            ProgramId = programId,
            CanQuery = canQuery,
            CanAdd = canAdd,
            CanModify = canModify,
            CanDelete = canDelete
        });
        repository.Branches.Add(new UserBranchAssociation
        {
            UserAccountId = userId,
            LineOfBusinessId = LobId,
            LocationId = LocationId,
            BranchCode = "BRANCH"
        });
        return (repository, userId, programId);
    }

    private static ProgramAccessRequirement Requirement(ProgramAccessAction action) =>
        new("LookupMaster", ProgramAccessCatalog.SystemAdminRoleCenter, action);

    [Fact]
    public async Task AssignedUser_WithQueryAccess_IsAllowed()
    {
        var (repository, userId, _) = Seed();
        var service = new ProgramAccessService(repository);

        var result = await service.HasAccessAsync(User(userId), Requirement(ProgramAccessAction.Query), null, null);

        Assert.True(result);
    }

    [Fact]
    public async Task EntityMenuAccess_AllowsAssignedProgramWithoutCrudFlags()
    {
        var (repository, userId, _) = Seed(
            canQuery: false,
            canAdd: false,
            canModify: false,
            canDelete: false,
            programName: "EntityMaster",
            roleCenterName: "Origination");
        var service = new ProgramAccessService(repository);

        var result = await service.HasAccessAsync(
            User(userId), ProgramAccessCatalog.EntityMenu, null, null);

        Assert.True(result);
    }

    [Fact]
    public async Task UserWithoutAssignment_IsDenied()
    {
        var (repository, _, _) = Seed();
        var otherUserId = Guid.NewGuid();
        repository.Users.Add(new UserAccount { Id = otherUserId, IsActive = true });
        var service = new ProgramAccessService(repository);

        var result = await service.HasAccessAsync(User(otherUserId), Requirement(ProgramAccessAction.Query), null, null);

        Assert.False(result);
    }

    [Fact]
    public async Task ActionFlag_DeniesUnsupportedWrite()
    {
        var (repository, userId, _) = Seed(canAdd: false, canModify: false, canDelete: false);
        var service = new ProgramAccessService(repository);

        Assert.False(await service.HasAccessAsync(User(userId), Requirement(ProgramAccessAction.Add), null, null));
        Assert.False(await service.HasAccessAsync(User(userId), Requirement(ProgramAccessAction.Modify), null, null));
        Assert.False(await service.HasAccessAsync(User(userId), Requirement(ProgramAccessAction.Delete), null, null));
    }

    [Fact]
    public async Task BranchScope_DeniesOtherLocation_AndAllowsAssignedLocation()
    {
        var (repository, userId, _) = Seed();
        var service = new ProgramAccessService(repository);

        Assert.False(await service.HasAccessAsync(
            User(userId), Requirement(ProgramAccessAction.Query), LobId, OtherLocationId));
        Assert.True(await service.HasAccessAsync(
            User(userId), Requirement(ProgramAccessAction.Query), LobId, LocationId));
    }

    [Fact]
    public async Task AllBranchScope_AllowsRequestedLocation()
    {
        var (repository, userId, _) = Seed();
        repository.Branches[0].IsAll = true;
        repository.Branches[0].LocationId = null;
        repository.Branches[0].BranchCode = "ALL";
        var service = new ProgramAccessService(repository);

        var result = await service.HasAccessAsync(
            User(userId), Requirement(ProgramAccessAction.Query), LobId, OtherLocationId);

        Assert.True(result);
    }

    [Fact]
    public async Task ActiveGroupAssignment_IsEffective()
    {
        var repository = new InMemoryUserManagementRepository();
        var userId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        repository.Users.Add(new UserAccount { Id = userId, IsActive = true });
        repository.Groups.Add(new UserGroup
        {
            Id = groupId,
            IsActive = true,
            Members = { new UserGroupMember { UserAccountId = userId, UserGroupId = groupId } }
        });
        repository.Programs.Add(new ScreenProgram { Id = programId, ProgramName = "LookupMaster", IsActive = true });
        repository.Lobs.Add(new LineOfBusiness { Id = LobId, IsActive = true });
        repository.Access.Add(new UserAccessAssignment
        {
            UserGroupId = groupId,
            LineOfBusinessId = LobId,
            RoleCenterName = "System Admin",
            ProgramId = programId,
            CanQuery = true
        });
        repository.Branches.Add(new UserBranchAssociation
        {
            UserGroupId = groupId,
            LineOfBusinessId = LobId,
            IsAll = true,
            BranchCode = "ALL"
        });
        var service = new ProgramAccessService(repository);

        var result = await service.HasAccessAsync(User(userId), Requirement(ProgramAccessAction.Query), null, null);

        Assert.True(result);
    }

    [Fact]
    public async Task AdminRole_BypassesScreenAssignment()
    {
        var repository = new InMemoryUserManagementRepository();
        var service = new ProgramAccessService(repository);

        var result = await service.HasAccessAsync(
            User(Guid.NewGuid(), "Admin"), Requirement(ProgramAccessAction.Delete), null, null);

        Assert.True(result);
    }

    [Fact]
    public async Task MissingIdentity_IsDenied()
    {
        var (repository, _, _) = Seed();
        var service = new ProgramAccessService(repository);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "User") }, "test"));

        var result = await service.HasAccessAsync(principal, Requirement(ProgramAccessAction.Query), null, null);

        Assert.False(result);
    }
}
