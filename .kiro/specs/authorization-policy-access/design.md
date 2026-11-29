# Design Document — Authorization Policy Access

## Overview

This change introduces a shared ASP.NET Core authorization requirement for approved System Admin screens. The requirement evaluates the authenticated subject against the active `ScreenProgram` registry and effective access rows in the existing user-management tables. It replaces only the scalar `SystemAdmin` annotation on approved screen endpoints. Authentication, the existing global role policies, AccountsService policies, service claims, and authorization-management boundaries remain unchanged.

The design is deliberately fail-closed:

1. JWT Bearer authentication establishes an authenticated principal.
2. `ProgramAccessHandler` extracts the subject from `ClaimTypes.NameIdentifier`, then `sub`.
3. Existing `Admin` or `SystemAdmin` role claims bypass per-screen assignment evaluation.
4. Other users are evaluated by `ProgramAccessService`.
5. The service resolves the active program by a fixed `ProgramName`, then matches exact `ProgramId`, exact role center `System Admin`, action flag, LOB, and branch scope.
6. Missing identity, missing/inactive program, absent assignment, absent scope, or any mismatch returns false.

No menu assignment is copied into a JWT. Changes to assignments therefore take effect on the next request without token reissue.

## Reused versus new

| Concern | Reused | New or changed |
| --- | --- | --- |
| Authentication | Existing JWT Bearer setup and role claim type | None |
| Data | `UserAccessAssignment`, `UserBranchAssociation`, `UserGroup`, `UserGroupMember`, `UserAccount`, `ScreenProgram` | Effective-access repository method |
| Repository | `IUserManagementRepository` and EF context | Direct + active-group query and in-memory equivalent |
| Authorization | ASP.NET Core policies and `[Authorize]` attributes | ProgramAccess requirement, handler, service, catalog, policy constants |
| Global security | `SystemAdmin`, maker/checker, permission-claim policies | Named `GlobalAdministrative` policy for UA organization endpoints |
| Controllers | Existing routes, MediatR calls, validation, response behavior | Action-specific policy annotations on approved screens |
| Permissions endpoint | Existing active-program response and Admin bypass | Effective assignments, scope filtering, group inheritance |
| Persistence schema | Existing tables | No entity, migration, or seed change |
| Gateway | Existing YARP routes and aliases | No expected route change; verify only |

## Requirements coverage map

| Requirement | Design element |
| --- | --- |
| R1 authentication order | Existing JWT middleware order; policy requirements never replace authentication |
| R2 authoritative program | `ProgramAccessCatalog` names plus active `ScreenProgram` lookup |
| R3 action flags | `ProgramAccessAction`, fixed policy constants, service flag selection |
| R4 isolation | Effective assignment/branch query and fail-closed scope evaluation |
| R5 global boundaries | Existing SystemAdmin policy, new Admin/SystemAdmin assertion, unchanged DCN mutation policy |
| R6 endpoint mapping | Catalog table and controller annotations below |
| R7 permissions reporting | Handler consumes effective access and active registry |
| R8 tests | Unit, repository, permission-handler, and host integration suites |

## Authoritative policy catalog

The catalog is the only place where a policy name is associated with a program. Each mapping uses `ProgramName`, not a display label or request value.

| Policy constant | ProgramName | Action | Endpoint use |
| --- | --- | --- | --- |
| `LookupQuery`, `LookupAdd`, `LookupModify`, `LookupDelete` | `LookupMaster` | Query/Add/Modify/Delete | Lookup list, create, update, delete |
| `NationalityQuery`, `NationalityAdd`, `NationalityModify` | `NationalityMaster` | Query/Add/Modify | Nationality list/audit, create, update |
| `OrganizationHierarchyQuery`, `OrganizationHierarchyAdd`, `OrganizationHierarchyModify`, `OrganizationHierarchyDelete` | `OrganizationHierarchy` | Query/Add/Modify/Delete | Hierarchy reads, create, update, delete |
| `CourtQuery`, `CourtAdd`, `CourtModify` | `CourtMaster` | Query/Add/Modify | Court reads/audit, create, update/activate/deactivate |
| `EntityQuery`, `EntityAdd`, `EntityModify` | `EntityMaster` | Query/Add/Modify | Entity reads/audit, create, update/activate/deactivate |
| `LocationQuery`, `LocationAdd`, `LocationDelete` | `LocationMaster` | Query/Add/Delete | Location tree/level, create, delete |
| `DocumentNumberControlQuery` | `DocumentNumberControl` | Query | DCN list/detail only |

The catalog intentionally has no `UserManagement` policy. `UserManagementController` remains `SystemAdmin`-only because its commands grant or revoke authorization. It also has no mutation policy for Document Number Control.

## Data and effective-access contract

The repository adds one read method beside the existing access methods:

```csharp
Task<(List<UserAccessAssignment> Rows, List<UserBranchAssociation> Branches)>
    GetEffectiveAccessAsync(Guid userId, CancellationToken ct = default);
```

The EF implementation:

- returns empty rows and branches unless `user_accounts.IsActive` is true;
- finds group IDs from `user_group_members` for the subject and active `user_groups`;
- reads direct rows where `UserAccountId == userId` or group rows whose `UserGroupId` is in those active groups;
- reads direct and group-owned branch associations using the same owner set;
- uses `AsNoTracking` and never changes data.

The in-memory repository mirrors those rules so unit tests do not accidentally authorize a case that SQL would deny.

## Program access service

`IProgramAccessService` is a service-layer interface implemented by `ProgramAccessService`:

```csharp
Task<bool> HasAccessAsync(
    ClaimsPrincipal principal,
    ProgramAccessRequirement requirement,
    Guid? requestedLobId,
    Guid? requestedLocationId,
    CancellationToken cancellationToken = default);
```

The implementation performs the following checks in order:

1. If the principal is not authenticated, return false.
2. If it has `Admin` or `SystemAdmin`, return true. This is the existing platform-wide bypass, not a menu bypass.
3. Parse the subject GUID from `ClaimTypes.NameIdentifier`, then `sub`; if absent or invalid, return false.
4. Load active programs and find an exact, case-sensitive catalog `ProgramName` match. If absent or inactive, return false.
5. Load effective rows and branches. Select rows where `ProgramId` equals the active program ID, `RoleCenterName` equals exactly `System Admin`, and the requested action flag is true.
6. For each candidate row, find a branch association for the same LOB and same owner lineage. Because the repository returns the effective owner rows, the implementation must preserve owner identity in its internal candidate comparison or query the association set using the row's `UserAccountId`/`UserGroupId`.
7. If a requested LOB exists, require that LOB. If a requested location exists, require `IsAll` or the exact `LocationId`. If neither is supplied, require any branch association in the candidate LOB.
8. Return false for all other cases.

The production handler obtains route/query scope only. It does not read an unbound request body. A command that introduces a body-supplied LOB or branch must invoke the same service after model binding before the MediatR command is sent.

## ASP.NET Core contracts

`ProgramAccessRequirement` is an `IAuthorizationRequirement` containing:

- `ProgramName`;
- exact `RoleCenterName` (`System Admin` in the catalog);
- `ProgramAccessAction Action`;
- `ProgramAccessScopeMode ScopeMode` (`RequirePermittedBranch` for the approved screen policies).

`ProgramAccessHandler : AuthorizationHandler<ProgramAccessRequirement>` receives both `IProgramAccessService` and `IHttpContextAccessor`. It reads the current `HttpContext` from the accessor, extracts `lobId` and `locationId` from route/query values when present, and calls `HasAccessAsync`. It must not rely only on `AuthorizationHandlerContext.Resource`, because MVC authorization can provide a different resource type. It calls `context.Succeed(requirement)` only for true; no fallback handler or blanket authenticated success exists.

The handler is registered as a scoped service and as `IAuthorizationHandler`. `IHttpContextAccessor` is registered once by service DI.

## Host registration

`Finnova.SystemAdminService/Program.cs` retains every existing policy and adds the catalog policies through a small helper:

```csharp
options.AddPolicy(ProgramAccessPolicyNames.LookupQuery,
    p => p.RequireAuthenticatedUser().AddRequirements(ProgramAccessCatalog.LookupQuery));
```

The same fixed catalog policies are registered in `Finnova.UAService/Program.cs` for `LocationMaster` and the shared handler. The helper must not remove or replace `SystemAdmin`, document maker/checker, JVE, service, or appropriation policies.

Both hosts add:

```csharp
options.AddPolicy(ProgramAccessPolicyNames.GlobalAdministrative, p =>
    p.RequireAuthenticatedUser().RequireAssertion(context =>
        context.User.IsInRole("Admin") || context.User.IsInRole("SystemAdmin")));
```

## Controller mapping

Apply only the following annotation changes, preserving routes, MediatR calls, validation, audit actor extraction, and response types:

- `LookupController`: list `LookupQuery`, create `LookupAdd`, update `LookupModify`, delete `LookupDelete`; leave `GetDropdown` as `[Authorize]`.
- `NationalityController`: list and audit `NationalityQuery`, create `NationalityAdd`, update `NationalityModify`.
- `OrganizationHierarchyController`: every read/audit `OrganizationHierarchyQuery`, create `OrganizationHierarchyAdd`, update `OrganizationHierarchyModify`, delete `OrganizationHierarchyDelete`.
- `CourtController`: list/detail/audit `CourtQuery`, create `CourtAdd`, update/activate/deactivate `CourtModify`.
- `EntityController`: list/detail/audit `EntityQuery`, create `EntityAdd`, update/activate/deactivate `EntityModify`.
- `LocationsController`: add `[Authorize(Policy = LocationQuery)]` to tree and level, `LocationAdd` to create, `LocationDelete` to delete.
- `OrganizationsController`: add `[Authorize(Policy = GlobalAdministrative)]` to current, detail, create, and update.
- `DocumentNumberControlController`: list/detail `DocumentNumberControlQuery`; leave create, update, activate, deactivate, issue, and audit on `SystemAdmin`.
- `UserManagementController`: leave every action on `SystemAdmin`.

## Permissions reporting

`GetMyPermissionsQueryHandler` continues to return all active programs with all flags for `IsAdmin`. For non-admin users it calls `GetEffectiveAccessAsync`, joins rows to active programs by `ProgramId`, retains only rows with valid branch scope, and ORs the four flags per program. It never emits a program not in the active registry. The query record remains unchanged unless a testable scope input is needed; the existing endpoint has no branch selector, so it uses the same unscoped valid-branch rule.

## Error handling

Authorization failures are handled by the framework. Missing or invalid credentials remain 401; a valid but denied principal remains 403. No exception middleware branch should convert an authorization failure to 400, 404, or 500. Existing domain exception mappings remain unchanged.

## Security

- No production data, migration, seed, role assignment, or JWT claim construction changes.
- The subject comes from the validated token, never from a request body or route user ID.
- Exact program and role-center comparisons prevent arbitrary menu escalation.
- Active-user and active-group checks prevent stale access inheritance.
- Branch associations are matched to the assignment LOB and owner.
- Global operations remain role-gated.
- Authorization is fail-closed for missing program, identity, assignment, action, or scope.
- Gateway routing remains a transport boundary. It forwards bearer headers and does not duplicate or bypass authorization.

## Design decisions and tradeoffs

1. **Fixed catalog over dynamic labels.** A fixed server catalog prevents a client from turning any display label into authority. Adding a new screen requires an explicit code change and tests.
2. **Exact `System Admin` role center.** Supporting `ALL` would be convenient but would broaden authority without an approved meaning. It remains denied until confirmed.
3. **Repository-level effective access.** Group inheritance and active-state rules are centralized in one read method rather than reimplemented in each controller.
4. **No menu claims in JWTs.** Database-backed evaluation reflects assignment changes immediately, at the cost of one authorization read per request.
5. **Global operations stay role-based.** Menu access is suitable for screen CRUD but not for granting authorization, changing organization identity, or advancing a global number sequence.
6. **Unscoped entry needs a branch row.** The service does not infer a default LOB or branch. This is stricter than a simple menu check and preserves isolation.
7. **No migration.** All required tables and seeded programs already exist; schema changes would exceed the approved scope.

## Implementation-ordered task list

1. Add the action enum, scope enum, policy constants, requirement, and fixed catalog.
2. Extend `IUserManagementRepository`, `UserManagementRepository`, and the in-memory test repository with effective direct-plus-active-group access and branch scope.
3. Add `IProgramAccessService`, `ProgramAccessService`, and `ProgramAccessHandler`; register them in shared DI.
4. Register fixed ProgramAccess policies and the global administrative policy in SystemAdmin and UA hosts while preserving existing policies.
5. Apply action-specific annotations to approved SystemAdmin and UA controllers; preserve User Management and global Document Number Control mutations.
6. Update effective permission reporting and its unit tests.
7. Add focused handler/repository/host tests for assignment, action, LOB, branch, group, global, 401, and 403 behavior.
8. Inspect gateway routing and run the focused and broader validation commands listed in the tasks document. Do not modify gateway configuration unless an existing UI path is actually uncovered.
