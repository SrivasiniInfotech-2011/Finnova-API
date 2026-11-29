# Implementation Tasks — Authorization Policy Access

**Scope:** backend only (`e:\Finnova\Finnova-API`). Do not modify the database, migrations, frontend, lookup scripts, or unrelated working-tree files. Apply the tasks in order. Every `MODIFY` block is an exact replacement or insertion location.

## 1. Backend authorization contracts

### 1.1 CREATE `Finnova.Service/Authorization/ProgramAccessAction.cs`

```csharp
namespace Finnova.Service.Authorization;

public enum ProgramAccessAction
{
    Query = 0,
    Add = 1,
    Modify = 2,
    Delete = 3
}
```

### 1.2 CREATE `Finnova.Service/Authorization/ProgramAccessPolicyNames.cs`

```csharp
namespace Finnova.Service.Authorization;

public static class ProgramAccessPolicyNames
{
    public const string GlobalAdministrative = "GlobalAdministrative";

    public const string LookupQuery = "ProgramAccess.LookupMaster.Query";
    public const string LookupAdd = "ProgramAccess.LookupMaster.Add";
    public const string LookupModify = "ProgramAccess.LookupMaster.Modify";
    public const string LookupDelete = "ProgramAccess.LookupMaster.Delete";

    public const string NationalityQuery = "ProgramAccess.NationalityMaster.Query";
    public const string NationalityAdd = "ProgramAccess.NationalityMaster.Add";
    public const string NationalityModify = "ProgramAccess.NationalityMaster.Modify";

    public const string OrganizationHierarchyQuery = "ProgramAccess.OrganizationHierarchy.Query";
    public const string OrganizationHierarchyAdd = "ProgramAccess.OrganizationHierarchy.Add";
    public const string OrganizationHierarchyModify = "ProgramAccess.OrganizationHierarchy.Modify";
    public const string OrganizationHierarchyDelete = "ProgramAccess.OrganizationHierarchy.Delete";

    public const string CourtQuery = "ProgramAccess.CourtMaster.Query";
    public const string CourtAdd = "ProgramAccess.CourtMaster.Add";
    public const string CourtModify = "ProgramAccess.CourtMaster.Modify";

    public const string EntityQuery = "ProgramAccess.EntityMaster.Query";
    public const string EntityAdd = "ProgramAccess.EntityMaster.Add";
    public const string EntityModify = "ProgramAccess.EntityMaster.Modify";

    public const string LocationQuery = "ProgramAccess.LocationMaster.Query";
    public const string LocationAdd = "ProgramAccess.LocationMaster.Add";
    public const string LocationDelete = "ProgramAccess.LocationMaster.Delete";

    public const string DocumentNumberControlQuery = "ProgramAccess.DocumentNumberControl.Query";
}
```

### 1.3 CREATE `Finnova.Service/Authorization/ProgramAccessRequirement.cs`

```csharp
using Microsoft.AspNetCore.Authorization;

namespace Finnova.Service.Authorization;

public enum ProgramAccessScopeMode
{
    RequirePermittedBranch = 0
}

public sealed record ProgramAccessRequirement(
    string ProgramName,
    string RequiredRoleCenter,
    ProgramAccessAction Action,
    ProgramAccessScopeMode ScopeMode = ProgramAccessScopeMode.RequirePermittedBranch)
    : IAuthorizationRequirement;
```

### 1.4 CREATE `Finnova.Service/Authorization/ProgramAccessCatalog.cs`

```csharp
using Microsoft.AspNetCore.Authorization;

namespace Finnova.Service.Authorization;

public static class ProgramAccessCatalog
{
    public const string SystemAdminRoleCenter = "System Admin";

    public static readonly ProgramAccessRequirement LookupQuery = Create("LookupMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement LookupAdd = Create("LookupMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement LookupModify = Create("LookupMaster", ProgramAccessAction.Modify);
    public static readonly ProgramAccessRequirement LookupDelete = Create("LookupMaster", ProgramAccessAction.Delete);

    public static readonly ProgramAccessRequirement NationalityQuery = Create("NationalityMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement NationalityAdd = Create("NationalityMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement NationalityModify = Create("NationalityMaster", ProgramAccessAction.Modify);

    public static readonly ProgramAccessRequirement OrganizationHierarchyQuery = Create("OrganizationHierarchy", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement OrganizationHierarchyAdd = Create("OrganizationHierarchy", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement OrganizationHierarchyModify = Create("OrganizationHierarchy", ProgramAccessAction.Modify);
    public static readonly ProgramAccessRequirement OrganizationHierarchyDelete = Create("OrganizationHierarchy", ProgramAccessAction.Delete);

    public static readonly ProgramAccessRequirement CourtQuery = Create("CourtMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement CourtAdd = Create("CourtMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement CourtModify = Create("CourtMaster", ProgramAccessAction.Modify);

    public static readonly ProgramAccessRequirement EntityQuery = Create("EntityMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement EntityAdd = Create("EntityMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement EntityModify = Create("EntityMaster", ProgramAccessAction.Modify);

    public static readonly ProgramAccessRequirement LocationQuery = Create("LocationMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement LocationAdd = Create("LocationMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement LocationDelete = Create("LocationMaster", ProgramAccessAction.Delete);

    public static readonly ProgramAccessRequirement DocumentNumberControlQuery =
        Create("DocumentNumberControl", ProgramAccessAction.Query);

    public static IEnumerable<(string Name, ProgramAccessRequirement Requirement)> Policies()
    {
        yield return (ProgramAccessPolicyNames.LookupQuery, LookupQuery);
        yield return (ProgramAccessPolicyNames.LookupAdd, LookupAdd);
        yield return (ProgramAccessPolicyNames.LookupModify, LookupModify);
        yield return (ProgramAccessPolicyNames.LookupDelete, LookupDelete);
        yield return (ProgramAccessPolicyNames.NationalityQuery, NationalityQuery);
        yield return (ProgramAccessPolicyNames.NationalityAdd, NationalityAdd);
        yield return (ProgramAccessPolicyNames.NationalityModify, NationalityModify);
        yield return (ProgramAccessPolicyNames.OrganizationHierarchyQuery, OrganizationHierarchyQuery);
        yield return (ProgramAccessPolicyNames.OrganizationHierarchyAdd, OrganizationHierarchyAdd);
        yield return (ProgramAccessPolicyNames.OrganizationHierarchyModify, OrganizationHierarchyModify);
        yield return (ProgramAccessPolicyNames.OrganizationHierarchyDelete, OrganizationHierarchyDelete);
        yield return (ProgramAccessPolicyNames.CourtQuery, CourtQuery);
        yield return (ProgramAccessPolicyNames.CourtAdd, CourtAdd);
        yield return (ProgramAccessPolicyNames.CourtModify, CourtModify);
        yield return (ProgramAccessPolicyNames.EntityQuery, EntityQuery);
        yield return (ProgramAccessPolicyNames.EntityAdd, EntityAdd);
        yield return (ProgramAccessPolicyNames.EntityModify, EntityModify);
        yield return (ProgramAccessPolicyNames.LocationQuery, LocationQuery);
        yield return (ProgramAccessPolicyNames.LocationAdd, LocationAdd);
        yield return (ProgramAccessPolicyNames.LocationDelete, LocationDelete);
        yield return (ProgramAccessPolicyNames.DocumentNumberControlQuery, DocumentNumberControlQuery);
    }

    public static void AddPolicies(AuthorizationOptions options)
    {
        foreach (var (name, requirement) in Policies())
        {
            options.AddPolicy(name, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(requirement));
        }
    }

    private static ProgramAccessRequirement Create(string programName, ProgramAccessAction action)
        => new(programName, SystemAdminRoleCenter, action);
}
```

## 2. Effective access repository

### 2.1 MODIFY `Finnova.Repository/Interfaces/IUserManagementRepository.cs`

Insert this method immediately after `GetAccessAssignmentsByUserAsync`:

```csharp
    Task<(List<UserAccessAssignment> Rows, List<UserBranchAssociation> Branches)> GetEffectiveAccessAsync(
        Guid userId, CancellationToken ct = default);
```

### 2.2 MODIFY `Finnova.Repository/Repositories/UserManagementRepository.cs`

Insert this method immediately after `GetAccessAssignmentsByUserAsync`:

```csharp
    public async Task<(List<UserAccessAssignment> Rows, List<UserBranchAssociation> Branches)> GetEffectiveAccessAsync(
        Guid userId, CancellationToken ct = default)
    {
        var isActive = await DbSet.AsNoTracking()
            .AnyAsync(x => x.Id == userId && x.IsActive, ct);
        if (!isActive)
            return (new List<UserAccessAssignment>(), new List<UserBranchAssociation>());

        var activeGroupIds = await Context.UserGroupMembers.AsNoTracking()
            .Join(Context.UserGroups.AsNoTracking().Where(x => x.IsActive),
                member => member.UserGroupId,
                group => group.Id,
                (member, _) => member)
            .Where(x => x.UserAccountId == userId)
            .Select(x => x.UserGroupId)
            .ToListAsync(ct);

        var rows = await Context.UserAccessAssignments.AsNoTracking()
            .Where(x => x.UserAccountId == userId ||
                        (x.UserGroupId.HasValue && activeGroupIds.Contains(x.UserGroupId.Value)))
            .ToListAsync(ct);

        var branches = await Context.UserBranchAssociations.AsNoTracking()
            .Where(x => x.UserAccountId == userId ||
                        (x.UserGroupId.HasValue && activeGroupIds.Contains(x.UserGroupId.Value)))
            .ToListAsync(ct);

        return (rows, branches);
    }
```

## 3. Program access service and handler

### 3.1 CREATE `Finnova.Service/Authorization/ProgramAccessService.cs`

```csharp
using System.Security.Claims;
using Finnova.Models.Domain.Entities;
using Finnova.Repository.Interfaces;

namespace Finnova.Service.Authorization;

public interface IProgramAccessService
{
    Task<bool> HasAccessAsync(
        ClaimsPrincipal principal,
        ProgramAccessRequirement requirement,
        Guid? requestedLobId,
        Guid? requestedLocationId,
        CancellationToken cancellationToken = default);
}

public sealed class ProgramAccessService(IUserManagementRepository userRepository)
    : IProgramAccessService
{
    public async Task<bool> HasAccessAsync(
        ClaimsPrincipal principal,
        ProgramAccessRequirement requirement,
        Guid? requestedLobId,
        Guid? requestedLocationId,
        CancellationToken cancellationToken = default)
    {
        if (principal.Identity?.IsAuthenticated != true)
            return false;

        if (principal.IsInRole("Admin") || principal.IsInRole("SystemAdmin"))
            return true;

        var subject = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");
        if (!Guid.TryParse(subject, out var userId))
            return false;

        var activePrograms = await userRepository.GetActiveProgramsAsync(cancellationToken);
        var program = activePrograms.FirstOrDefault(x =>
            string.Equals(x.ProgramName, requirement.ProgramName, StringComparison.Ordinal));
        if (program is null || !program.IsActive)
            return false;

        var activeLobIds = (await userRepository.GetActiveLinesOfBusinessAsync(cancellationToken))
            .Select(x => x.Id)
            .ToHashSet();
        if (requestedLobId.HasValue && !activeLobIds.Contains(requestedLobId.Value))
            return false;

        var (rows, branches) = await userRepository.GetEffectiveAccessAsync(userId, cancellationToken);
        var candidates = rows.Where(row =>
            row.ProgramId == program.Id &&
            string.Equals(row.RoleCenterName, requirement.RequiredRoleCenter, StringComparison.Ordinal) &&
            IsActionAllowed(row, requirement.Action) &&
            activeLobIds.Contains(row.LineOfBusinessId) &&
            (!requestedLobId.HasValue || row.LineOfBusinessId == requestedLobId.Value));

        foreach (var row in candidates)
        {
            var ownerBranches = branches.Where(branch =>
                branch.LineOfBusinessId == row.LineOfBusinessId &&
                branch.UserAccountId == row.UserAccountId &&
                branch.UserGroupId == row.UserGroupId);

            if (requestedLocationId.HasValue)
            {
                if (ownerBranches.Any(branch =>
                    branch.IsAll || branch.LocationId == requestedLocationId.Value))
                    return true;
            }
            else if (ownerBranches.Any())
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsActionAllowed(UserAccessAssignment row, ProgramAccessAction action)
        => action switch
        {
            ProgramAccessAction.Query => row.CanQuery,
            ProgramAccessAction.Add => row.CanAdd,
            ProgramAccessAction.Modify => row.CanModify,
            ProgramAccessAction.Delete => row.CanDelete,
            _ => false
        };
}
```

### 3.2 CREATE `Finnova.Service/Authorization/ProgramAccessHandler.cs`

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Finnova.Service.Authorization;

public sealed class ProgramAccessHandler(
    IProgramAccessService accessService,
    IHttpContextAccessor httpContextAccessor)
    : AuthorizationHandler<ProgramAccessRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ProgramAccessRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return;

        var httpContext = httpContextAccessor.HttpContext;
        var requestedLobId = ReadGuid(httpContext, "lobId", "lob", "lineOfBusinessId");
        var requestedLocationId = ReadGuid(httpContext, "locationId", "location");

        var allowed = await accessService.HasAccessAsync(
            context.User,
            requirement,
            requestedLobId,
            requestedLocationId,
            httpContext?.RequestAborted ?? CancellationToken.None);

        if (allowed)
            context.Succeed(requirement);
    }

    private static Guid? ReadGuid(HttpContext? httpContext, params string[] names)
    {
        if (httpContext is null)
            return null;

        foreach (var name in names)
        {
            if (httpContext.Request.RouteValues.TryGetValue(name, out var routeValue) &&
                Guid.TryParse(routeValue?.ToString(), out var routeId))
                return routeId;

            if (httpContext.Request.Query.TryGetValue(name, out var queryValue) &&
                Guid.TryParse(queryValue.FirstOrDefault(), out var queryId))
                return queryId;
        }

        return null;
    }
}
```

### 3.3 MODIFY `Finnova.Service/DependencyInjection.cs`

Insert these registrations immediately after `services.AddScoped<ITokenService, TokenService>();`:

```csharp
        services.AddHttpContextAccessor();
        services.AddScoped<IProgramAccessService, ProgramAccessService>();
        services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ProgramAccessHandler>();
```

## 4. Register host policies

### 4.1 MODIFY `Finnova.SystemAdminService/Program.cs`

Add this using with the other Finnova usings:

```csharp
using Finnova.Service.Authorization;
```

Inside the existing `builder.Services.AddAuthorization(options => { ... });` block, insert after the existing `SystemAdmin` policy:

```csharp
    ProgramAccessCatalog.AddPolicies(options);
    options.AddPolicy(ProgramAccessPolicyNames.GlobalAdministrative, policy =>
        policy.RequireAuthenticatedUser().RequireAssertion(context =>
            context.User.IsInRole("Admin") || context.User.IsInRole("SystemAdmin")));
```

Do not remove or alter the existing document, JVE, service, or appropriation policies.

### 4.2 MODIFY `Finnova.UAService/Program.cs`

Add this using:

```csharp
using Finnova.Service.Authorization;
```

Replace the empty authorization registration:

```csharp
builder.Services.AddAuthorization();
```

with:

```csharp
builder.Services.AddAuthorization(options =>
{
    ProgramAccessCatalog.AddPolicies(options);
    options.AddPolicy(ProgramAccessPolicyNames.GlobalAdministrative, policy =>
        policy.RequireAuthenticatedUser().RequireAssertion(context =>
            context.User.IsInRole("Admin") || context.User.IsInRole("SystemAdmin")));
});
```

## 5. Apply endpoint policies

For each file below, add `using Finnova.Service.Authorization;` and replace only the listed existing attribute. Preserve every route and method body.

### 5.1 MODIFY `Finnova.SystemAdminService/Controllers/LookupController.cs`

- `GetPaged`: `[Authorize(Policy = ProgramAccessPolicyNames.LookupQuery)]`
- `Create`: `[Authorize(Policy = ProgramAccessPolicyNames.LookupAdd)]`
- `Update`: `[Authorize(Policy = ProgramAccessPolicyNames.LookupModify)]`
- `Delete`: `[Authorize(Policy = ProgramAccessPolicyNames.LookupDelete)]`
- `GetDropdown`: leave `[Authorize]` unchanged.

### 5.2 MODIFY `Finnova.SystemAdminService/Controllers/NationalityController.cs`

- `GetPaged` and `GetAuditTrail`: `[Authorize(Policy = ProgramAccessPolicyNames.NationalityQuery)]`
- `Create`: `[Authorize(Policy = ProgramAccessPolicyNames.NationalityAdd)]`
- `Update`: `[Authorize(Policy = ProgramAccessPolicyNames.NationalityModify)]`

### 5.3 MODIFY `Finnova.SystemAdminService/Controllers/OrganizationHierarchyController.cs`

- `GetPaged`, `GetOrganizationNodeTree`, `GetOrganizationNodeChildren`, `GetAuditTrail`: `OrganizationHierarchyQuery`
- `Create`: `OrganizationHierarchyAdd`
- `Update`: `OrganizationHierarchyModify`
- `Delete`: `OrganizationHierarchyDelete`

Each replacement is:

```csharp
[Authorize(Policy = ProgramAccessPolicyNames.<constant>)]
```

### 5.4 MODIFY `Finnova.SystemAdminService/Controllers/CourtController.cs`

- `GetPaged`, `GetById`, `GetAuditTrail`: `CourtQuery`
- `Create`: `CourtAdd`
- `Update`, `Activate`, `Deactivate`: `CourtModify`

### 5.5 MODIFY `Finnova.SystemAdminService/Controllers/EntityController.cs`

- `GetPaged`, `GetById`, `GetAuditTrail`: `EntityQuery`
- `Create`: `EntityAdd`
- `Update`, `Activate`, `Deactivate`: `EntityModify`

### 5.6 MODIFY `Finnova.SystemAdminService/Controllers/DocumentNumberControlController.cs`

Add `using Finnova.Service.Authorization;`. Replace only the attributes on `GetPaged` and `GetById` with:

```csharp
[Authorize(Policy = ProgramAccessPolicyNames.DocumentNumberControlQuery)]
```

Leave `Create`, `Update`, `Activate`, `Deactivate`, `Issue`, and `GetAuditTrail` as `[Authorize(Policy = "SystemAdmin")]`. These are intentionally global operations.

### 5.7 MODIFY `Finnova.SystemAdminService/Controllers/UserManagementController.cs`

Do not replace any policy. Add only this XML comment above the controller summary:

```csharp
/// User Management remains globally SystemAdmin-gated because its commands grant, revoke, or
/// alter authorization and must never be unlocked by the UserManagement menu assignment.
```

### 5.8 MODIFY `Finnova.UAService/Controllers/LocationsController.cs`

Add:

```csharp
using Finnova.Service.Authorization;
using Microsoft.AspNetCore.Authorization;
```

Add the following attributes immediately above the existing action methods:

```csharp
[Authorize(Policy = ProgramAccessPolicyNames.LocationQuery)]
```

for `GetTree` and `GetByLevel`; use:

```csharp
[Authorize(Policy = ProgramAccessPolicyNames.LocationAdd)]
```

for `Create`; and:

```csharp
[Authorize(Policy = ProgramAccessPolicyNames.LocationDelete)]
```

for `Delete`.

### 5.9 MODIFY `Finnova.UAService/Controllers/OrganizationsController.cs`

Add:

```csharp
using Finnova.Service.Authorization;
using Microsoft.AspNetCore.Authorization;
```

Add this attribute to `GetCurrent`, `GetById`, `Create`, and `Update`:

```csharp
[Authorize(Policy = ProgramAccessPolicyNames.GlobalAdministrative)]
```

No organization endpoint may remain anonymous.

## 6. Effective permissions reporting

### 6.1 MODIFY `Finnova.Service/Auth/Queries/GetMyPermissions/GetMyPermissionsQueryHandler.cs`

Replace the non-admin assignment read and projection with the following block. Keep the existing Admin branch unchanged:

```csharp
        var effective = await _userRepository.GetEffectiveAccessAsync(
            request.UserId, cancellationToken);

        var activeLobIds = (await _userRepository.GetActiveLinesOfBusinessAsync(cancellationToken))
            .Select(x => x.Id)
            .ToHashSet();

        var rows = effective.Rows
            .Where(row => activeLobIds.Contains(row.LineOfBusinessId))
            .Where(row => effective.Branches.Any(branch =>
                branch.LineOfBusinessId == row.LineOfBusinessId &&
                branch.UserAccountId == row.UserAccountId &&
                branch.UserGroupId == row.UserGroupId));

        var programs = rows
            .Where(r => nameById.ContainsKey(r.ProgramId))
            .GroupBy(r => r.ProgramId)
            .Select(g => new ScreenPermissionResponse(
                nameById[g.Key],
                g.Any(r => r.CanAdd),
                g.Any(r => r.CanModify),
                g.Any(r => r.CanQuery),
                g.Any(r => r.CanDelete)))
            .OrderBy(p => p.ProgramName, StringComparer.Ordinal)
            .ToList();
```

### 6.2 MODIFY `Finnova.Tests/Infrastructure/InMemoryUserManagementRepository.cs`

Insert this method after `GetAccessAssignmentsByUserAsync`:

```csharp
    public Task<(List<UserAccessAssignment> Rows, List<UserBranchAssociation> Branches)> GetEffectiveAccessAsync(
        Guid userId, CancellationToken ct = default)
    {
        var user = Users.FirstOrDefault(x => x.Id == userId && x.IsActive);
        if (user is null)
            return Task.FromResult((new List<UserAccessAssignment>(), new List<UserBranchAssociation>()));

        var activeGroupIds = Members
            .Where(member => member.UserAccountId == userId)
            .Join(Groups.Where(group => group.IsActive),
                member => member.UserGroupId,
                group => group.Id,
                (_, group) => group.Id)
            .ToHashSet();

        var rows = Access.Where(x =>
            x.UserAccountId == userId ||
            (x.UserGroupId.HasValue && activeGroupIds.Contains(x.UserGroupId.Value))).ToList();
        var branches = Branches.Where(x =>
            x.UserAccountId == userId ||
            (x.UserGroupId.HasValue && activeGroupIds.Contains(x.UserGroupId.Value))).ToList();
        return Task.FromResult((rows, branches));
    }
```

Before the method, add this fixture collection beside `Groups`:

```csharp
    public readonly List<UserGroupMember> Members = new();
```

Seed `Members` in the group-inheritance tests. Do not infer group membership from an arbitrary role or label.

### 6.3 MODIFY `Finnova.Tests/Unit/GetMyPermissionsQueryHandlerTests.cs`

Update the mock setup from `GetAccessAssignmentsByUserAsync` to `GetEffectiveAccessAsync`, returning `(rows, branches)`. Add branch rows to every non-admin test that expects a program. Add these focused tests:

```csharp
    [Fact]
    public async Task NonAdmin_InheritedActiveGroupAccess_IsReported()
    {
        var userId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var program = Program("LookupMaster");
        var row = new UserAccessAssignment
        {
            UserGroupId = groupId,
            ProgramId = program.Id,
            LineOfBusinessId = Guid.NewGuid(),
            RoleCenterName = "System Admin",
            CanQuery = true
        };
        var branch = new UserBranchAssociation
        {
            UserGroupId = groupId,
            LineOfBusinessId = row.LineOfBusinessId,
            IsAll = true,
            BranchCode = "ALL"
        };
        var repo = new Mock<IUserManagementRepository>();
        repo.Setup(x => x.GetActiveProgramsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { program }.ToList());
        repo.Setup(x => x.GetActiveLinesOfBusinessAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { new LineOfBusiness { Id = row.LineOfBusinessId, IsActive = true } }.ToList());
        repo.Setup(x => x.GetEffectiveAccessAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<UserAccessAssignment> { row }, new List<UserBranchAssociation> { branch }));

        var result = await new GetMyPermissionsQueryHandler(repo.Object)
            .Handle(new GetMyPermissionsQuery(userId, false), CancellationToken.None);

        var permission = Assert.Single(result.Programs);
        Assert.True(permission.CanQuery);
    }
```

Also retain the existing Admin all-flags test and add assertions that inactive programs and rows without a valid branch are omitted.

## 7. Focused authorization tests

### 7.1 CREATE `Finnova.Tests/Authorization/ProgramAccessAuthorizationTests.cs`

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Finnova.Models.Domain.Entities;
using Finnova.Repository.Interfaces;
using Finnova.Service.Authorization;
using Moq;
using Xunit;

namespace Finnova.Tests.Authorization;

public sealed class ProgramAccessAuthorizationTests
{
    [Fact]
    public async Task AssignedUserWithQueryAndAllBranch_IsAllowed()
    {
        var userId = Guid.NewGuid();
        var lobId = Guid.NewGuid();
        var program = new ScreenProgram { Id = Guid.NewGuid(), ProgramName = "LookupMaster", IsActive = true };
        var row = new UserAccessAssignment
        {
            UserAccountId = userId, LineOfBusinessId = lobId, ProgramId = program.Id,
            RoleCenterName = "System Admin", CanQuery = true
        };
        var branch = new UserBranchAssociation
        {
            UserAccountId = userId, LineOfBusinessId = lobId, IsAll = true, BranchCode = "ALL"
        };
        var repo = Repository(userId, program, row, branch, lobId);
        var principal = Principal(userId, "User");

        var result = await new ProgramAccessService(repo.Object).HasAccessAsync(
            principal, ProgramAccessCatalog.LookupQuery, null, Guid.NewGuid());

        Assert.True(result);
    }

    [Fact]
    public async Task MissingAssignment_IsDenied()
    {
        var userId = Guid.NewGuid();
        var program = new ScreenProgram { Id = Guid.NewGuid(), ProgramName = "LookupMaster", IsActive = true };
        var repo = Repository(userId, program, null, null, Guid.NewGuid());

        var result = await new ProgramAccessService(repo.Object).HasAccessAsync(
            Principal(userId, "User"), ProgramAccessCatalog.LookupQuery, null, null);

        Assert.False(result);
    }

    [Fact]
    public async Task FalseActionFlag_IsDenied()
    {
        var userId = Guid.NewGuid();
        var lobId = Guid.NewGuid();
        var program = new ScreenProgram { Id = Guid.NewGuid(), ProgramName = "LookupMaster", IsActive = true };
        var row = new UserAccessAssignment
        {
            UserAccountId = userId, LineOfBusinessId = lobId, ProgramId = program.Id,
            RoleCenterName = "System Admin", CanQuery = true, CanAdd = false
        };
        var branch = new UserBranchAssociation { UserAccountId = userId, LineOfBusinessId = lobId, IsAll = true };
        var repo = Repository(userId, program, row, branch, lobId);

        var result = await new ProgramAccessService(repo.Object).HasAccessAsync(
            Principal(userId, "User"), ProgramAccessCatalog.LookupAdd, null, null);

        Assert.False(result);
    }

    [Fact]
    public async Task WrongLobOrBranch_IsDenied()
    {
        var userId = Guid.NewGuid();
        var assignedLob = Guid.NewGuid();
        var assignedLocation = Guid.NewGuid();
        var program = new ScreenProgram { Id = Guid.NewGuid(), ProgramName = "LookupMaster", IsActive = true };
        var row = new UserAccessAssignment
        {
            UserAccountId = userId, LineOfBusinessId = assignedLob, ProgramId = program.Id,
            RoleCenterName = "System Admin", CanQuery = true
        };
        var branch = new UserBranchAssociation
        {
            UserAccountId = userId, LineOfBusinessId = assignedLob, LocationId = assignedLocation,
            BranchCode = "BR001", IsAll = false
        };
        var repo = Repository(userId, program, row, branch, assignedLob);
        var service = new ProgramAccessService(repo.Object);

        Assert.False(await service.HasAccessAsync(Principal(userId, "User"), ProgramAccessCatalog.LookupQuery,
            Guid.NewGuid(), assignedLocation));
        Assert.False(await service.HasAccessAsync(Principal(userId, "User"), ProgramAccessCatalog.LookupQuery,
            assignedLob, Guid.NewGuid()));
    }

    [Fact]
    public async Task AdminBypassesScreenAssignment_ButMissingIdentityDoesNot()
    {
        var repo = Repository(Guid.NewGuid(),
            new ScreenProgram { Id = Guid.NewGuid(), ProgramName = "LookupMaster", IsActive = true }, null, null, Guid.NewGuid());
        var service = new ProgramAccessService(repo.Object);

        Assert.True(await service.HasAccessAsync(Principal(Guid.NewGuid(), "Admin"),
            ProgramAccessCatalog.LookupQuery, null, null));
        Assert.False(await service.HasAccessAsync(new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Role, "User") }, "Bearer")),
            ProgramAccessCatalog.LookupQuery, null, null));
    }

    private static Mock<IUserManagementRepository> Repository(
        Guid userId, ScreenProgram program, UserAccessAssignment? row,
        UserBranchAssociation? branch, Guid lobId)
    {
        var repo = new Mock<IUserManagementRepository>();
        repo.Setup(x => x.GetActiveProgramsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScreenProgram> { program });
        repo.Setup(x => x.GetActiveLinesOfBusinessAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LineOfBusiness> { new() { Id = lobId, IsActive = true } });
        repo.Setup(x => x.GetEffectiveAccessAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((row is null ? new List<UserAccessAssignment>() : new List<UserAccessAssignment> { row },
                branch is null ? new List<UserBranchAssociation>() : new List<UserBranchAssociation> { branch }));
        return repo;
    }

    private static ClaimsPrincipal Principal(Guid userId, string role)
        => new(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        }, "Bearer"));
}
```

### 7.2 CREATE `Finnova.Tests/Authorization/ProgramAccessAppFactory.cs`

```csharp
using Finnova.Tests.Integration;

namespace Finnova.Tests.Authorization;

/// <summary>
/// Reuses the existing isolated EF Core InMemory SystemAdmin host. Endpoint tests add only their
/// own active users, LOBs, assignments, memberships, and branches through the factory's scoped
/// DbContext; no production database or SQL migration is used.
/// </summary>
public sealed class ProgramAccessAppFactory : SystemAdminAppFactory
{
}
```

Use this factory only with the test database fixture/seed hook already used by the repository tests. The seed hook must create isolated active users, programs, LOBs, assignments, group memberships, and branch associations in the test database; it must never update production data.

### 7.3 MODIFY `Finnova.Tests/Integration/DevJwt.cs`

Insert this overload before `ForRole`:

```csharp
    public static string ForUser(Guid userId, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(ClaimTypes.NameIdentifier, userId.ToString())
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return Write(claims, DateTime.UtcNow.AddMinutes(30));
    }
```

### 7.4 Add endpoint assertions to `ProgramAccessAuthorizationTests.cs`

Using the factory and deterministic `DevJwt.ForUser`, cover these HTTP outcomes without changing production data:

- assigned User querying a mapped screen: 200;
- User without the assignment: 403;
- unsupported add/modify/delete flag: 403;
- wrong LOB and wrong branch: 403;
- `IsAll` branch association: 200 for the assigned LOB;
- User Management and Organization with a menu-only User: 403;
- Admin/SystemAdmin global access: existing success behavior;
- no bearer, expired, and tampered tokens: 401.

## 8. Gateway verification

### 8.1 INSPECT `Finnova.ApiGateway/appsettings.json`

Confirm without editing that the existing aliases for Lookup, Nationality, Organization Hierarchy, Court, Entity, and User Management target `systemadmin-cluster`, and the UA catch-all targets `ua-cluster`. Do not add an authorization bypass or duplicate policy logic. If a path is uncovered, stop and request product confirmation before changing routing.

## 9. Validation

Run once, in this order, after applying the tasks:

```powershell
dotnet test Finnova.Tests/Finnova.Tests.csproj --filter "FullyQualifiedName~ProgramAccess"
dotnet test Finnova.Tests/Finnova.Tests.csproj --filter "FullyQualifiedName~Authorization"
dotnet test Finnova.Tests/Finnova.Tests.csproj --filter "FullyQualifiedName~GetMyPermissionsQueryHandlerTests"
dotnet build Finnova.Backend.slnx
dotnet test Finnova.Tests/Finnova.Tests.csproj
```

Expected results:

- all focused and broader tests pass;
- missing/invalid authentication returns 401;
- authenticated users without assignments return 403;
- assigned action flags and branch scope are honored;
- Admin/SystemAdmin behavior and global operations remain valid;
- no migration, database, role-assignment, frontend, gateway, or unrelated files are included.
