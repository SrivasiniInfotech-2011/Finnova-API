# Design Document — Assignment-Based Program Authorization

## Overview

The design keeps authentication and authorization separate. JWT validation still establishes identity and scalar/application role claims. Named mapped-screen policies then evaluate database-backed effective access on every request. Global policies continue to evaluate role or service claims for operations that change platform-wide authority or global master data.

The corrective scope addresses the review findings:

- remove Admin/SystemAdmin early-success paths from `ProgramAccessService` and `ProgramAccessHandler`;
- make the permissions endpoint assignment-derived for Admin and non-Admin users alike;
- avoid unsafe Location Master conversion until its target scope and response-filtering contract exists;
- add HTTP boundary tests for 401, 403, assignment, action, LOB/branch, and global-operation behavior.

No migration, seed data, role assignment, token claim, frontend, gateway route, or database row changes are required.

## Approved policy mapping

| Endpoint family | Policy mapping | Scope/action | Boundary |
|---|---|---|---|
| `LookupController` list | `LookupQuery` → `LookupMaster` | `CanQuery` | Assignment-based |
| `LookupController` create/update/delete | `LookupAdd`/`LookupModify`/`LookupDelete` → `LookupMaster` | Corresponding flag | Assignment-based |
| `LookupController` dropdown | `[Authorize]` only | Shared reference lookup | Keep authenticated-only pending UI confirmation |
| `NationalityController` list/audit | `NationalityQuery` → `NationalityMaster` | `CanQuery` | Assignment-based |
| `NationalityController` create/update | `NationalityAdd`/`NationalityModify` | Corresponding flag | Assignment-based |
| `OrganizationHierarchyController` list/tree/children/audit | `OrganizationHierarchyQuery` | `CanQuery` | Assignment-based |
| `OrganizationHierarchyController` create/update/delete | Add/Modify/Delete policies | Corresponding flag | Assignment-based |
| `CourtController` list/detail/audit | `CourtQuery` | `CanQuery` | Assignment-based |
| `CourtController` create/update/activate/deactivate | Add/Modify policies | Corresponding flag | Assignment-based |
| `EntityController` list/detail/audit | `EntityQuery` | `CanQuery` | Assignment-based |
| `EntityController` create/update/activate/deactivate | Add/Modify policies | Corresponding flag | Assignment-based |
| `DocumentNumberControlController` reads | `DocumentNumberControlQuery` | `CanQuery` | Assignment-based only for reads |
| Document-number mutations/audit/issuance | Existing `SystemAdmin` | Global sequence authority | Remains role-gated |
| `UserManagementController` | Existing `SystemAdmin` | Grants/revokes authorization | Remains role-gated |
| `OrganizationsController` | `GlobalAdministrative` | Platform-wide organization | Admin/SystemAdmin only |
| `LocationsController` | `GlobalAdministrative` | Unsafe target/data scope today | Remains global pending confirmation |
| Accounts, JVE, service, appropriation, asset, drawee, challan, document, onboarding, identity verification | Existing policies | Existing operational/global semantics | Unchanged |

The active registry names are the fixed server-side keys `LookupMaster`, `NationalityMaster`, `OrganizationHierarchy`, `DocumentNumberControl`, `CourtMaster`, `EntityMaster`, `LocationMaster`, and `Organization`. Location and Organization are retained in the registry, but Organization is global and Location is not used by a program policy until its scope contract is approved. `UserManagement` is intentionally not a screen-granting policy.

## Reused versus new

### Reused

- `ScreenProgram` and its active registry seed.
- `UserAccessAssignment`, `UserBranchAssociation`, `UserAccount`, `UserGroup`, and `UserGroupMember`.
- `IUserManagementRepository.GetEffectiveAccessAsync`, extended only if needed to preserve active-user and active-group semantics.
- Existing JWT bearer authentication and role claim type.
- Existing `GlobalAdministrative` policy shape.
- Existing YARP routes and aliases.
- Existing xUnit, Moq, `WebApplicationFactory`, and in-memory repository fixture.

### New or changed

- Remove unused `ProgramAccessScopeMode` from the requirement or make scope behavior explicit. This design removes it because the single current mode has no distinct behavior.
- Make the evaluator fail closed for all principals, including Admin/SystemAdmin.
- Add a mapped-program-name set to the catalog for permission reporting.
- Make `/me/permissions` use effective rows and active LOBs for every caller. The `IsAdmin` response flag remains informational only.
- Move Location endpoints to the global policy pending a confirmed scope-aware design.
- Add endpoint-level integration tests and update the old Admin bypass test.

## Components and interfaces

### `ProgramAccessCatalog`

The catalog owns the only accepted program keys and policy-to-action mapping. It creates requirements with the exact `System Admin` role-center value. It exposes `MappedProgramNames` for permission reporting, preventing arbitrary active registry programs from becoming UI authorization entries.

### `ProgramAccessRequirement`

The requirement contains `ProgramName`, `RequiredRoleCenter`, and `ProgramAccessAction`. It remains an `IAuthorizationRequirement`. No caller can override these values through a route, query string, request body, or JWT.

### `IProgramAccessService`

`HasAccessAsync` receives the authenticated principal, fixed requirement, and optional request LOB/location identifiers. It:

1. rejects unauthenticated callers;
2. extracts `NameIdentifier`, then `sub`;
3. rejects invalid or missing identity;
4. resolves the active program by exact name;
5. loads effective rows/branches, with the repository enforcing active-user and active-group membership;
6. matches exact program ID, role center, action flag, active LOB, and optional requested scope;
7. requires at least one branch association when no target branch is supplied;
8. returns false for every missing or invalid condition.

There is no role shortcut.

### `ProgramAccessHandler`

The handler remains a thin HTTP adapter. It reads only recognized route/query LOB and location IDs, lets the service evaluate them, and never succeeds a requirement directly from a role claim. JWT authentication continues to produce 401 before this handler runs for invalid or missing tokens.

### Effective access repository

`GetEffectiveAccessAsync` must return no rows for an inactive/missing user. It includes direct rows and rows owned by active groups in which the user has an active membership, and it returns branch associations owned by the same direct user or effective group. Existing User Management save methods remain unchanged.

### Permission reporting

`GetMyPermissionsQueryHandler` uses the same effective reader and active LOB list as screen authorization. It inner-joins row `ProgramId` to active `ScreenProgram` rows, filters to `ProgramAccessCatalog.MappedProgramNames` and exact `System Admin`, requires branch scope, groups by `ProgramId`, and ORs action flags. It returns `IsAdmin` as a role indicator only; it never changes `Programs` or flags.

### Location safety boundary

The current Location API has no LOB in create requests, no target LOB on delete, and reads return an entire hierarchy or level. Applying a menu assignment would therefore allow branch enumeration or arbitrary target mutation. The safe implementation changes its four actions to `GlobalAdministrative` and records the required future contract: target LOB/branch binding, target-location scope resolution, and filtered ancestor-aware tree reads.

## Data model and scope rules

No schema changes are needed. Assignment rows use `LineOfBusinessId`, `ProgramId`, `RoleCenterName`, and action flags. Branch rows use `LineOfBusinessId`, optional `LocationId`, and `IsAll`.

For a candidate assignment:

- the row's program ID must equal the active registry program resolved by policy name;
- the role center must equal `System Admin` using ordinal comparison;
- the requested action flag must be true;
- the row LOB must be active;
- if a requested LOB exists, it must equal the row LOB;
- if a requested location exists, a same-owner branch row must have `IsAll` or that location ID;
- if no requested location exists, a same-owner branch row must exist;
- assignments and branches must be from the same effective owner (direct user or the same group), preventing cross-owner scope combination.

## Error handling and status behavior

Authorization failures return the framework's normal 403 response. Missing, malformed, expired, or invalid-signature bearer tokens remain 401 because authentication precedes authorization. Repository/database failures continue through existing middleware; this feature does not expose authorization internals or convert denials into success responses.

The service fails closed for missing program rows, inactive programs, inactive LOBs, inactive users, inactive groups, invalid identity, absent branch scope, wrong owner, wrong role center, false action flag, and mismatched IDs.

## Security

- No role claim bypass exists for mapped screens.
- No request-provided menu label, role code, or program name is used as the authorization key.
- Admin/SystemAdmin roles remain available only to intentionally global policies and role-gated controllers.
- User Management remains the authority that grants access; a menu assignment cannot grant User Management authority.
- JWT claims and token issuance are unchanged.
- No database data or role assignments are changed.
- The UI continues to call the gateway; backend hosts remain separated.
- Location remains global until its LOB/branch isolation can be proven.

## Design decisions and tradeoffs

1. **Assignment evaluation over role bypass.** This makes Admin behavior depend on the same database assignment truth as User behavior. It may require existing Admin/SystemAdmin accounts to have valid active assignments, which the approved data already provides.
2. **Exact role center.** Exact matching prevents arbitrary role-center names from becoming equivalent. Supporting `ALL` is deferred because it changes authorization semantics.
3. **Global Location fallback.** Global protection is safer than an apparently converted policy that can enumerate or mutate out of scope. The tradeoff is that a non-global assigned user cannot use Location Master until product confirms the scope model.
4. **Catalog filtering for permission reporting.** Returning only mapped programs prevents an unrelated active registry row from becoming a client-side authorization signal.
5. **No schema/migration change.** Existing tables already carry the required IDs and scope flags; the work is service, policy, controller, and test behavior only.

## Requirements coverage map

| Requirement | Design coverage |
|---|---|
| R1 authoritative program | Catalog + active `ScreenProgram` lookup |
| R2 effective assignments | Repository effective reader + service |
| R3 action/LOB/branch | Service candidate and scope evaluation |
| R4 global operations | Existing role/claim policies preserved |
| R5 no blanket bypass | Removed role short-circuit in service/handler/permissions |
| R6 permissions consistency | Catalog-filtered effective-row aggregation |
| R7 401/403 | Existing authentication/authorization middleware order |
| R8 Location safety | GlobalAdministrative until scope contract exists |
| R9 boundaries | No gateway/data/token/frontend changes |
| R10 tests | Focused unit and HTTP integration coverage |

## Implementation-ordered task list

1. Remove the unused scope-mode abstraction and add the approved mapped-program set to the catalog.
2. Remove Admin/SystemAdmin short-circuits from the program-access service and handler; preserve exact assignment and scope checks.
3. Keep effective repository semantics fail-closed for inactive users/groups and update the in-memory test double if the contract changes.
4. Register the fixed catalog policies and global policy in both hosts without changing existing role/claim policies.
5. Keep mapped SystemAdmin CRUD annotations, change stale comments, and move Location actions to `GlobalAdministrative` pending confirmation.
6. Make `/me/permissions` assignment-derived for Admin/SystemAdmin and ordinary users; preserve only its informational role indicator.
7. Add/adjust unit tests for assignment, action, role center, LOB, branch, group, inactive, missing identity, and Admin-through-assignment behavior.
8. Add WebApplicationFactory coverage for assigned/denied/401/global-operation cases and a seeded Admin with assignments.
9. Inspect gateway aliases and run focused authorization, build, and broader test validation outside this document-only delivery step.
