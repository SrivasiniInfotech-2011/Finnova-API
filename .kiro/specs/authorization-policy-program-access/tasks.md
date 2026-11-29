# Copy-Paste Implementation Tasks — Assignment-Based Program Authorization

This task file contains the corrective implementation identified by the authorization review. Apply tasks in order. It is intentionally limited to backend authorization, scope-safe policy boundaries, permission reporting, and focused tests. Do not change database data, migrations, role assignments, JWT claim construction, frontend files, lookup scripts, or gateway routes.

## 1. MODIFY `Finnova.Service/Authorization/ProgramAccessRequirement.cs`

Replace the entire file. The unused scope-mode enum is removed so the requirement cannot imply a scope behavior that the handler does not enforce.

```csharp
using Microsoft.AspNetCore.Authorization;

namespace Finnova.Service.Authorization;

public sealed record ProgramAccessRequirement(
    string ProgramName,
    string RequiredRoleCenter,
    ProgramAccessAction Action) : IAuthorizationRequirement;
```

## 2. MODIFY `Finnova.Service/Authorization/ProgramAccessCatalog.cs`

Replace the entire file. Location policies are removed from the assignment-based catalog until product confirms a scope-aware Location contract. The mapped set is used by the permissions endpoint and must not include `UserManagement`.

```csharp
using Microsoft.AspNetCore.Authorization;

namespace Finnova.Service.Authorization;

public static class ProgramAccessCatalog
{
    public const string SystemAdminRoleCenter = "System Admin";

    public static readonly IReadOnlySet<string> MappedProgramNames =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "LookupMaster",
            "NationalityMaster",
            "OrganizationHierarchy",
            "DocumentNumberControl",
            "CourtMaster",
            "EntityMaster"
        };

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

Also remove the now-unused `LocationQuery`, `LocationAdd`, and `LocationDelete` constants from `Finnova.Service/Authorization/ProgramAccessPolicyNames.cs`. Keep `GlobalAdministrative` and all other policy constants unchanged.

## 3. MODIFY `Finnova.Service/Authorization/ProgramAccessService.cs`

Replace the entire file. The role claims must not short-circuit this service.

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

public sealed class ProgramAccessService(IUserManagementRepository userRepository) : IProgramAccessService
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

        var subject = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");
        if (!Guid.TryParse(subject, out var userId))
            return false;

        var program = (await userRepository.GetActiveProgramsAsync(cancellationToken))
            .SingleOrDefault(x => string.Equals(
                x.ProgramName, requirement.ProgramName, StringComparison.Ordinal));
        if (program is null)
            return false;

        var (rows, branches) = await userRepository.GetEffectiveAccessAsync(userId, cancellationToken);
        foreach (var row in rows)
        {
            if (row.ProgramId != program.Id ||
                !string.Equals(row.RoleCenterName, requirement.RequiredRoleCenter, StringComparison.Ordinal) ||
                !Allows(row, requirement.Action))
                continue;

            if (requestedLobId.HasValue && row.LineOfBusinessId != requestedLobId.Value)
                continue;

            var lob = await userRepository.GetLineOfBusinessByIdAsync(
                row.LineOfBusinessId, cancellationToken);
            if (lob is null || !lob.IsActive)
                continue;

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

    private static bool Allows(UserAccessAssignment row, ProgramAccessAction action) => action switch
    {
        ProgramAccessAction.Query => row.CanQuery,
        ProgramAccessAction.Add => row.CanAdd,
        ProgramAccessAction.Modify => row.CanModify,
        ProgramAccessAction.Delete => row.CanDelete,
        _ => false
    };
}
```

## 4. MODIFY `Finnova.Service/Authorization/ProgramAccessHandler.cs`

Replace the entire file. The handler must never call `Succeed` from a role claim and must allow requests without scope only to reach the service's explicit branch-association rule.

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
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null)
            return;

        if (!TryReadGuid(httpContext, "lobId", "lineOfBusinessId", out var requestedLobId) ||
            !TryReadGuid(httpContext, "locationId", "branchId", out var requestedLocationId))
            return;

        if (await accessService.HasAccessAsync(
                context.User,
                requirement,
                requestedLobId,
                requestedLocationId,
                httpContext.RequestAborted))
        {
            context.Succeed(requirement);
        }
    }

    private static bool TryReadGuid(
        HttpContext context,
        string firstKey,
        string secondKey,
        out Guid? value)
    {
        var raw = context.Request.RouteValues[firstKey]?.ToString()
            ?? context.Request.Query[firstKey].FirstOrDefault()
            ?? context.Request.RouteValues[secondKey]?.ToString()
            ?? context.Request.Query[secondKey].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(raw))
        {
            value = null;
            return true;
        }

        if (Guid.TryParse(raw, out var parsed))
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }
}
```

## 5. MODIFY host policy registration

Keep the existing `ProgramAccessCatalog.AddPolicies(options)` call in both `Finnova.SystemAdminService/Program.cs` and `Finnova.UAService/Program.cs`. Keep `GlobalAdministrative` exactly role-gated by `Admin` or `SystemAdmin`. Do not replace or broaden the existing SystemAdmin, document, service, JVE, KYC, or appropriation policies.

If `Finnova.Service/DependencyInjection.cs` does not already contain the handler registrations, add these registrations immediately after the core service registrations:

```csharp
services.AddHttpContextAccessor();
services.AddScoped<IProgramAccessService, ProgramAccessService>();
services.AddSingleton<IAuthorizationHandler, ProgramAccessHandler>();
```

Do not add a role handler or a role bypass.

## 6. MODIFY mapped controller comments and preserve policy annotations

In these files, keep the existing `ProgramAccessPolicyNames` annotations and update stale XML comments that say `SystemAdmin only` to say `program access assignment required`:

- `Finnova.SystemAdminService/Controllers/LookupController.cs`
- `Finnova.SystemAdminService/Controllers/NationalityController.cs`
- `Finnova.SystemAdminService/Controllers/OrganizationHierarchyController.cs`
- `Finnova.SystemAdminService/Controllers/CourtController.cs`
- `Finnova.SystemAdminService/Controllers/EntityController.cs`

Do not alter routes, MediatR commands, validation, audit actor extraction, or response shapes.

## 7. MODIFY `Finnova.UAService/Controllers/LocationsController.cs`

Replace the four assignment policy annotations with the global policy. This is the safe correction for the current API, whose tree/level reads return broad data and whose create/delete requests do not carry a validated target LOB/branch scope.

```csharp
[Authorize(Policy = ProgramAccessPolicyNames.GlobalAdministrative)]
```

Apply this exact annotation to `GetTree`, `GetByLevel`, `Create`, and `Delete`. Leave `using Finnova.Service.Authorization;` in place. Do not add a route/query fallback or infer a branch from an arbitrary location ID.

## 8. MODIFY `Finnova.Service/Auth/Queries/GetMyPermissions/GetMyPermissionsQueryHandler.cs`

Replace the handler with assignment-derived aggregation. The `request.IsAdmin` value remains only an informational response field and must not short-circuit repository access.

```csharp
using MediatR;
using Finnova.Models.Contracts.Auth;
using Finnova.Repository.Interfaces;
using Finnova.Service.Authorization;

namespace Finnova.Service.Auth.Queries.GetMyPermissions;

public class GetMyPermissionsQueryHandler
    : IRequestHandler<GetMyPermissionsQuery, MyPermissionsResponse>
{
    private readonly IUserManagementRepository _userRepository;

    public GetMyPermissionsQueryHandler(IUserManagementRepository userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<MyPermissionsResponse> Handle(
        GetMyPermissionsQuery request,
        CancellationToken cancellationToken)
    {
        var activePrograms = await _userRepository.GetActiveProgramsAsync(cancellationToken);
        var activeLobIds = (await _userRepository.GetActiveLinesOfBusinessAsync(cancellationToken))
            .Where(lob => lob.IsActive)
            .Select(lob => lob.Id)
            .ToHashSet();
        var nameById = activePrograms
            .Where(program => ProgramAccessCatalog.MappedProgramNames.Contains(program.ProgramName))
            .ToDictionary(program => program.Id, program => program.ProgramName);

        var (rows, branches) = await _userRepository.GetEffectiveAccessAsync(
            request.UserId, cancellationToken);
        var programs = rows
            .Where(row => nameById.ContainsKey(row.ProgramId))
            .Where(row => string.Equals(
                row.RoleCenterName,
                ProgramAccessCatalog.SystemAdminRoleCenter,
                StringComparison.Ordinal))
            .Where(row => activeLobIds.Contains(row.LineOfBusinessId))
            .Where(row => branches.Any(branch =>
                branch.LineOfBusinessId == row.LineOfBusinessId &&
                branch.UserAccountId == row.UserAccountId &&
                branch.UserGroupId == row.UserGroupId))
            .GroupBy(row => row.ProgramId)
            .Select(group => new ScreenPermissionResponse(
                nameById[group.Key],
                group.Any(row => row.CanAdd),
                group.Any(row => row.CanModify),
                group.Any(row => row.CanQuery),
                group.Any(row => row.CanDelete)))
            .Where(permission => permission.CanAdd || permission.CanModify ||
                                 permission.CanQuery || permission.CanDelete)
            .OrderBy(permission => permission.ProgramName, StringComparer.Ordinal)
            .ToList();

        return new MyPermissionsResponse(request.IsAdmin, programs);
    }
}
```

## 9. MODIFY `Finnova.Service/Auth/Queries/GetMyPermissions/GetMyPermissionsQuery.cs`

Replace the XML summary so it documents that `IsAdmin` is informational and does not grant screen access. Keep the record shape to avoid an unnecessary frontend contract change.

```csharp
using MediatR;
using Finnova.Models.Contracts.Auth;

namespace Finnova.Service.Auth.Queries.GetMyPermissions;

/// <summary>
/// Resolves assignment-derived permissions. IsAdmin is an informational role indicator only;
/// it never short-circuits the effective program and branch evaluation.
/// </summary>
public record GetMyPermissionsQuery(Guid UserId, bool IsAdmin)
    : IRequest<MyPermissionsResponse>;
```

## 10. MODIFY `Finnova.UAService/Controllers/AuthController.cs`

Keep the existing role calculation only for the informational `IsAdmin` response field. Update the comment so it cannot be mistaken for an authorization bypass. The request construction remains:

```csharp
// Role claims identify global administrative capability for the response indicator only.
// GetMyPermissionsQueryHandler always evaluates effective program assignments.
var isAdmin = User.IsInRole(UserRole.Admin.ToString()) || User.IsInRole("SystemAdmin");

var result = await _mediator.Send(new GetMyPermissionsQuery(userId, isAdmin));
```

Do not remove `[Authorize]`, change login/logout behavior, or put menu assignments into JWTs.

## 11. MODIFY `Finnova.Tests/Unit/ProgramAccessServiceTests.cs`

Replace the bypass test. It must prove an Admin role without an assignment is denied, and add an Admin with an assignment test using the existing `Seed` helper:

```csharp
[Fact]
public async Task AdminRole_WithoutAssignment_IsDenied()
{
    var repository = new InMemoryUserManagementRepository();
    var service = new ProgramAccessService(repository);

    var result = await service.HasAccessAsync(
        User(Guid.NewGuid(), "Admin"),
        Requirement(ProgramAccessAction.Delete),
        null,
        null);

    Assert.False(result);
}

[Fact]
public async Task AdminRole_WithAssignment_UsesActionAndScope()
{
    var (repository, userId, _) = Seed(canQuery: true);
    var service = new ProgramAccessService(repository);

    Assert.True(await service.HasAccessAsync(
        User(userId, "Admin"), Requirement(ProgramAccessAction.Query), LobId, LocationId));
    Assert.False(await service.HasAccessAsync(
        User(userId, "Admin"), Requirement(ProgramAccessAction.Delete), LobId, LocationId));
}
```

Retain the existing direct-user, unsupported-action, wrong-branch, `IsAll`, active-group, and missing-identity tests. Add exact-role-center and inactive-user/group cases if they are not already present.

## 12. MODIFY `Finnova.Tests/Unit/GetMyPermissionsQueryHandlerTests.cs`

Replace `Admin_ReturnsEveryActiveProgram_AllFlagsTrue` with an assignment-based Admin test. It must configure the mock with an active Admin user ID, an active Lookup row, a matching branch, and no UserManagement row. Assert that the result includes only the assigned mapped program and preserves the informational `IsAdmin` flag:

```csharp
[Fact]
public async Task Admin_ReturnsOnlyAssignedMappedPrograms()
{
    var userId = Guid.NewGuid();
    var lookup = Program("LookupMaster");
    var userManagement = Program("UserManagement");
    var rows = new[] { Row(userId, lookup.Id, query: true) };
    var repo = Repo(new[] { lookup, userManagement }, rows);
    var handler = new GetMyPermissionsQueryHandler(repo.Object);

    var result = await handler.Handle(
        new GetMyPermissionsQuery(userId, IsAdmin: true), CancellationToken.None);

    Assert.True(result.IsAdmin);
    var entry = Assert.Single(result.Programs);
    Assert.Equal("LookupMaster", entry.ProgramName);
    Assert.True(entry.CanQuery);
    Assert.False(entry.CanAdd);
    Assert.False(entry.CanModify);
    Assert.False(entry.CanDelete);
    repo.Verify(r => r.GetEffectiveAccessAsync(userId, It.IsAny<CancellationToken>()), Times.Once);
}
```

Add tests proving inactive programs, wrong LOB, wrong branch owner, unsupported action flags, and group-owned rows with matching group branch associations are omitted.

## 13. MODIFY `Finnova.Tests/Integration/SystemAdminAppFactory.cs`

Extend isolated test seeding only. Do not connect to production data or alter migrations. Seed these deterministic rows in the in-memory database:

- active `ProgramAccessUserId` with a Lookup `CanQuery` row, matching active LOB, matching branch, and a nonmatching branch;
- an active Admin test user with an equivalent Lookup assignment but no elevated shortcut;
- an active user without assignment;
- an active user/group assignment with `CanQuery` and matching group branch;
- an inactive user and inactive group for denial tests;
- an organization record for global-operation tests.

Use the existing `DevJwt` deterministic subject helper. Keep all seed IDs test-only and do not modify production seed configuration.

## 14. MODIFY `Finnova.Tests/Integration/ProgramAccessAuthorizationTests.cs`

Replace the two-case class with endpoint-boundary coverage. Keep the existing assigned Lookup query and denied Lookup add cases, then add these complete test shapes using the existing factory and JWT helper:

```csharp
[Fact]
public async Task UnassignedUser_ReceivesForbidden()
{
    using var client = _factory.CreateClient();
    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", DevJwt.ForUser(DevJwt.UnassignedUserId));

    var response = await client.GetAsync("/api/Lookup?page=1&pageSize=1");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
}

[Fact]
public async Task MissingToken_ReceivesUnauthorized()
{
    using var client = _factory.CreateClient();

    var response = await client.GetAsync("/api/Lookup?page=1&pageSize=1");

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
}

[Fact]
public async Task AdminMappedScreen_StillUsesAssignment()
{
    using var client = _factory.CreateClient();
    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", DevJwt.ForUser(DevJwt.AssignedAdminId));

    var response = await client.GetAsync("/api/Lookup?page=1&pageSize=1");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
}

[Fact]
public async Task NonGlobalUser_CannotAccessOrganizationAdministration()
{
    using var client = _factory.CreateClient();
    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", DevJwt.ForUser(DevJwt.ProgramAccessUserId));

    var response = await client.GetAsync("/api/Organizations/current");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
}

[Fact]
public async Task Admin_CanAccessGlobalOrganizationAdministration()
{
    using var client = _factory.CreateClient();
    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", DevJwt.ForUser(DevJwt.GlobalAdminId));

    var response = await client.GetAsync("/api/Organizations/current");

    Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
}
```

Add HTTP cases for query denied by wrong LOB, wrong branch, and each unsupported write flag. Use request URLs/route values that the specific controller binds; do not make the test pass by omitting scope.

## 15. MODIFY `Finnova.Tests/Integration/DevJwt.cs`

Add deterministic constants and subject creation for the seeded users. Preserve issuer, audience, signing key, expiry validation, and production claim behavior. The helper must emit `ClaimTypes.NameIdentifier` for the requested test user and must not add program assignments to claims.

Example additions:

```csharp
public static readonly Guid UnassignedUserId =
    Guid.Parse("00000000-0000-0000-0000-000000000311");
public static readonly Guid AssignedAdminId =
    Guid.Parse("00000000-0000-0000-0000-000000000312");
public static readonly Guid GlobalAdminId =
    Guid.Parse("00000000-0000-0000-0000-000000000313");
```

Use the existing `ForUser(Guid id, params string[] roles)` method if available; otherwise add only the minimal overload that creates the subject claim and requested role claims.

## 16. VERIFY gateway boundary without editing routes

Inspect `Finnova.ApiGateway/appsettings.json` and `Finnova.ApiGateway/Program.cs`. Confirm that existing aliases for Lookup, Nationality, Organization Hierarchy, Court, Entity, and User Management still route to `systemadmin-cluster`, and that the UA catch-all routes Location and Organization requests to `ua-cluster`. Do not add a bypass or duplicate policy in YARP.

## 17. Validation commands

Run in this order after applying the copy-paste tasks:

```powershell
dotnet test Finnova.Tests/Finnova.Tests.csproj --filter FullyQualifiedName~ProgramAccess
dotnet test Finnova.Tests/Finnova.Tests.csproj --filter FullyQualifiedName~Authorization
dotnet test Finnova.Tests/Finnova.Tests.csproj --filter FullyQualifiedName~GetMyPermissionsQueryHandlerTests
dotnet build Finnova.Backend.slnx
dotnet test Finnova.Tests/Finnova.Tests.csproj
```

Expected outcomes:

- mapped assigned users succeed only for granted actions and scope;
- Admin/SystemAdmin mapped-screen access succeeds only through assignments;
- users without assignments receive 403;
- missing/invalid/expired tokens receive 401;
- global operations remain role-gated;
- Location endpoints remain global until product confirms a safe assignment contract;
- no migration, database, role assignment, frontend, gateway, or unrelated feature changes are included.
