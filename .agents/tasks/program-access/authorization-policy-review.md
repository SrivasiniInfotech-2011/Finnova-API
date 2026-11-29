# Authorization Policy Review

## Evidence reviewed

I reviewed the task brief, the approved assignment-based authorization specification and copy-paste tasks under `.kiro/specs/authorization-policy-program-access/`, the implementation report, the current working-tree status, the current authorization source files, claims construction, effective-access repository, mapped and global controllers, gateway routing, and the focused authorization tests.

I did not modify production source files. I did not run build or test suites. The implementation report explicitly says that no build or test command was run and that the prescribed results are pending (`.agents/tasks/program-access/authorization-policy-implementation-report.md:44-58`). The working tree also contains unrelated changes; those were not attributed to this feature where the available evidence identifies them as pre-existing.

## Blocking findings

### AUTH-001: Admin and SystemAdmin role claims still bypass mapped screen authorization

**Severity:** BLOCKER

**Locations:**

- `Finnova.Service/Authorization/ProgramAccessHandler.cs:19-23`
- `Finnova.Service/Authorization/ProgramAccessService.cs:29-31`
- `Finnova.Service/Auth/TokenService.cs:35-48`
- `Finnova.Tests/Unit/ProgramAccessServiceTests.cs:166-175`

**Evidence and consequence:** The authorization handler calls `context.Succeed(requirement)` as soon as the principal has the `Admin` or `SystemAdmin` role. The service repeats the same early return. Those paths run before identity validation, active-user validation, program lookup, action-flag evaluation, active LOB validation, or branch-scope evaluation. `TokenService` also emits the `SystemAdmin` application role for a scalar `Admin` account, so this is reachable for normal signed application tokens, not only a synthetic test principal.

As a result, an authenticated role-bearing principal can call every mapped screen policy and every mapped action without a matching `user_access_assignments` row. It can also bypass `CanAdd`, `CanModify`, and `CanDelete`, active references, and branch scope. The unit test `AdminRole_BypassesScreenAssignment` currently asserts this prohibited behavior.

This directly violates the approved requirement that mapped screens use effective program assignments and that Admin/SystemAdmin callers reach mapped screens only through those assignments. The existing Admin account's assignments are sufficient to preserve its valid behavior without a shortcut.

**Required correction:** Remove both mapped-screen role short-circuits. For every mapped requirement, evaluate the fixed authoritative program name and ID, exact `System Admin` role center, active user, active LOB, action flag, and same-owner direct/group branch scope. Keep `Admin`/`SystemAdmin` role checks only in genuinely global or intentionally unmapped policies such as `GlobalAdministrative`, User Management, and document-number mutations. Replace the bypass test with denial without an assignment and success through an assignment.

### AUTH-002: Permission reporting still grants an Admin blanket and exposes unmapped programs

**Severity:** BLOCKER

**Locations:**

- `Finnova.Service/Auth/Queries/GetMyPermissions/GetMyPermissionsQueryHandler.cs:16-25`
- `Finnova.Service/Auth/Queries/GetMyPermissions/GetMyPermissionsQueryHandler.cs:29-47`
- `Finnova.Service/Auth/Queries/GetMyPermissions/GetMyPermissionsQuery.cs:6-8`
- `Finnova.UAService/Controllers/AuthController.cs:42-46`
- `Finnova.Tests/Unit/GetMyPermissionsQueryHandlerTests.cs:52-78`

**Evidence and consequence:** When `request.IsAdmin` is true, the permissions handler returns every active `ScreenProgram` with all four action flags true and does not read effective assignments. `AuthController` sets that switch directly from the Admin/SystemAdmin role claim. This includes active programs outside the approved mapped catalog, including `UserManagement` in the existing test. A non-admin path also emits every active assigned program because it has no `ProgramAccessCatalog.MappedProgramNames` filter.

The endpoint therefore reports permissions that the backend policy evaluator would not authorize. It can cause the UI to display unauthorized screens/actions and makes an arbitrary active registry row a client-side authorization signal. It also reports all access for an Admin whose account is inactive or has no assignment, contrary to the active-user and assignment rules.

**Required correction:** Make `/api/auth/me/permissions` use effective access for every caller. Resolve only active programs in a fixed catalog, require exact `System Admin`, active LOB, effective same-owner branch scope, and OR each action flag across matching rows. Keep `IsAdmin` only as an informational role indicator. Add the mapped-catalog and Admin-through-assignment tests described in the approved task.

### AUTH-003: Location Master remains assignment-gated without target scope or filtered data

**Severity:** BLOCKER

**Locations:**

- `Finnova.Service/Authorization/ProgramAccessCatalog.cs:30-34,57-59`
- `Finnova.Service/Authorization/ProgramAccessPolicyNames.cs:29-32`
- `Finnova.Service/Authorization/ProgramAccessHandler.cs:25-38`
- `Finnova.UAService/Controllers/LocationsController.cs:28-60`
- `Finnova.Service/Locations/Queries/GetLocationTree/GetLocationTreeQueryHandler.cs:17-21`
- `Finnova.Service/Locations/Queries/GetLocationsByLevel/GetLocationsByLevelQueryHandler.cs:17-21`

**Evidence and consequence:** The current catalog exposes `LocationQuery`, `LocationAdd`, and `LocationDelete` as assignment-based policies, and all four Location actions use them. The tree and level actions do not carry a target LOB or branch and return broad hierarchy data. Create has no target LOB/branch in its request. Delete uses route `{id}`, but the generic handler only recognizes `locationId` or `branchId`, so the target location ID is not evaluated as requested scope.

For an unscoped request, `ProgramAccessService` accepts any candidate with any owner branch association (`ProgramAccessService.cs:61-75`). A user assigned to one branch can therefore enumerate the full tree, create without a target scope, or pass authorization for deletion of an arbitrary route ID. This is a reachable LOB/branch isolation and mutation failure. The role shortcut in AUTH-001 makes the same endpoints available to role-bearing users without assignments as well.

**Required correction:** Apply `ProgramAccessPolicyNames.GlobalAdministrative` to Location tree, level, create, and delete until product approves a target-scope contract and filtered data path. Alternatively, implement and test a complete scope-aware design that binds the target LOB/location, resolves authoritative target scope, enforces the action flag and direct/group branch assignment, and filters returned trees to permitted branches and required ancestors. Do not infer authorization from an arbitrary route ID or from the existence of an unrelated branch association.

### AUTH-004: Required endpoint-boundary tests are absent and one test codifies the bypass

**Severity:** BLOCKER

**Locations:**

- `Finnova.Tests/Integration/ProgramAccessAuthorizationTests.cs:14-36`
- `Finnova.Tests/Integration/SystemAdminAppFactory.cs:69-166`
- `Finnova.Tests/Integration/DevJwt.cs:26-77`
- `Finnova.Tests/Unit/ProgramAccessServiceTests.cs:77-184`
- `Finnova.Tests/Unit/GetMyPermissionsQueryHandlerTests.cs:52-78`

**Evidence and consequence:** The integration class covers only assigned Lookup query success and a denied Lookup add. The fixture seeds only one program-access user, one Lookup assignment, one LOB, and an all-branch association. There are no HTTP tests for an unassigned User receiving 403, an unauthenticated request receiving 401, wrong LOB, wrong branch, inactive user/group, a global operation remaining protected, Admin global success, or Admin mapped-screen success through assignments. Unit coverage exercises the evaluator but does not substitute for endpoint-boundary behavior, and the Admin permissions test explicitly expects the blanket response.

The task explicitly requires focused tests for assignment success, missing assignment, action flags, LOB/branch scope, global role protection, 401/403 behavior, and existing Admin behavior. The current test set cannot establish those guarantees.

**Required correction:** Extend the isolated factory and deterministic JWT helper with assigned/unassigned/inactive/group users, scoped branches, an assigned Admin, and a global Admin. Add WebApplicationFactory tests for mapped success, 403 denial, unsupported writes, LOB/branch mismatch, 401 without a token, and global-operation denial/success. Replace the bypass expectations with assignment-based Admin tests. Keep unit tests for exact role center, inactive references, active groups, owner matching, and action flags.

### AUTH-005: Required build and test verification is missing

**Severity:** BLOCKER

**Location:** `.agents/tasks/program-access/authorization-policy-implementation-report.md:44-58`

**Evidence and consequence:** The recorded implementation evidence says no build or test command was run, gives only `git status --short` as executed validation, and says the prescribed focused tests and build are pending. The task requires relevant focused tests followed by broader checks where practical. Without recorded results, there is no evidence that the current authorization source, host wiring, tests, and gateway-bound request paths compile and behave as reviewed.

**Required correction:** Apply the approved source tasks, run and record the focused authorization tests, the permissions-handler tests, a backend build, and the broader test suite where practical. Do not report pending commands as completed validation. This review does not rerun those suites.

## Behavioral assessment

- **Policy-to-program mapping:** The fixed `ProgramAccessRequirement` values use exact server-side names such as `LookupMaster`, `NationalityMaster`, `OrganizationHierarchy`, `CourtMaster`, `EntityMaster`, `LocationMaster`, and `DocumentNumberControl`, and the service compares the authoritative active `ScreenProgram.Id`. This is the correct anti-label shape, but AUTH-001 bypasses it for role-bearing callers and the catalog still incorrectly treats Location as assignment-convertible.
- **Action flags:** Non-role callers are mapped to `CanQuery`, `CanAdd`, `CanModify`, and `CanDelete` by `ProgramAccessService.Allows` (`ProgramAccessService.cs:78-84`). The controller annotations use the corresponding action policies. The Admin/SystemAdmin shortcut ignores all flags, so unsupported writes remain reachable for those principals.
- **LOB and branch scope:** Direct and active-group rows are returned by `GetEffectiveAccessAsync`, and the evaluator matches same-owner branch rows, active LOBs, requested LOBs, requested locations, and `IsAll`. The missing-scope fallback is unsafe for Location because those endpoints have broad reads and unbound writes, as described in AUTH-003. The required HTTP scope cases are not tested.
- **Authentication and 401 versus 403:** Both hosts configure JWT bearer validation, require authentication on catalog policies, and call `UseAuthentication()` before `UseAuthorization()` (`Finnova.SystemAdminService/Program.cs:25-49,120-125`; `Finnova.UAService/Program.cs:25-47,73-78`). Missing or invalid tokens should therefore remain 401, while an authenticated nonmatching principal should be 403. The current focused tests do not verify either converted-endpoint status boundary, and the role shortcut only affects authenticated principals.
- **Global operations:** `GlobalAdministrative` remains Admin/SystemAdmin-only in both hosts (`Finnova.SystemAdminService/Program.cs:48-53`; `Finnova.UAService/Program.cs:43-47`). Organizations use that policy (`Finnova.UAService/Controllers/OrganizationsController.cs:29-65`), User Management remains `SystemAdmin`-gated (`Finnova.SystemAdminService/Controllers/UserManagementController.cs:37-196`), and document-number mutations, audit, and issuance remain `SystemAdmin`-gated (`Finnova.SystemAdminService/Controllers/DocumentNumberControlController.cs:45-101`). These boundaries are correctly retained, but they are not enough to compensate for the mapped-screen shortcut or the untested endpoint boundaries.
- **Claims and authentication preservation:** JWT claim construction remains in `TokenService` and no assignment data is placed in tokens. That preserves the intended authentication model, but the emitted Admin/SystemAdmin role claims make AUTH-001 reachable.
- **Gateway and file boundaries:** Existing YARP aliases route Lookup, Nationality, Organization Hierarchy, Court, Entity, and Document Number Control to `systemadmin-cluster`, while the UA catch-all handles Location and Organizations. No gateway bypass was observed and no database migration or frontend change was attributed to this feature. The working tree contains substantial unrelated files and workflow/spec artifacts; they should remain outside the implementation diff, but this review does not alter them.

## Non-blocking findings and remaining decisions

- XML comments in `LookupController`, `NationalityController`, `OrganizationHierarchyController`, `CourtController`, and `EntityController` still say “SystemAdmin only” even though their annotations are program-access policies. The Document Number Control class comment also describes every action as SystemAdmin-only although reads use a program policy. Update these comments with the source correction so API documentation matches runtime behavior.
- `ProgramAccessRequirement.ScopeMode` has one enum value and is not consulted by the handler or service (`Finnova.Service/Authorization/ProgramAccessRequirement.cs:5-14`). Remove it as the approved task specifies, or make its semantics explicit. This is not the source of the current Location isolation failure because the endpoint contract itself is the problem.
- The implementation report's claim that no backend source files were edited conflicts with the current working tree, which contains the untracked `Finnova.Service/Authorization` implementation and authorization test files plus mapped-controller edits. Treat the current source as the review target and keep the report's validation status as unverified rather than inferring success.
- Product confirmation remains required before converting Location Master to assignment-based access. Lookup dropdown is intentionally `[Authorize]` only pending confirmation that it is exclusive to Lookup Master; that is consistent with the approved mapping and should not be changed by this review.

## Verdict

CHANGES_REQUESTED. The current source does not yet satisfy assignment-only mapped-screen authorization, safe Location scope, required endpoint tests, or the required recorded verification. Global role-gated operations and authentication middleware order are preserved, but the blockers above must be corrected before approval.
