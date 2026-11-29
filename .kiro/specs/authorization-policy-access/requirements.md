# Requirements Document

## Introduction

The Authorization Policy Access feature changes screen authorization from scalar user/application roles to the existing menu/program access assignments. An authenticated Finnova user may open and operate an approved System Admin screen when an active `user_access_assignments` row grants the requested action for the authoritative `ScreenProgram`, the exact `System Admin` role center, and a permitted line-of-business/branch scope. The user's `UserAccount.Role` value is not changed and is not used as the screen grant.

The feature is backend-only because the ticket explicitly limits the implementation to `e:\Finnova\Finnova-API`; no frontend files, database data, role assignments, or migrations are part of this delivery. Existing JWT authentication remains the trust boundary. `Admin` and `SystemAdmin` role claims continue to bypass per-screen assignment checks only where the approved policy allows that administrative bypass. Operations that grant authorization, manage organizations, or mutate global numbering remain role-gated.

This document records the approved mapping from endpoint semantics to the authoritative seeded program registry. It also records decisions that were silent in the ticket as **Assumptions** for confirmation.

## Glossary

- **ScreenProgram**: The active row in `programs` whose stable `ProgramName` identifies a screen. Display labels are never accepted as authorization keys.
- **Program access assignment**: A row in `user_access_assignments` owned directly by a user or inherited through an active user group. It contains `ProgramId`, `RoleCenterName`, `LineOfBusinessId`, and four action flags.
- **Effective assignment**: A direct assignment or an assignment owned by an active group with an active membership for the authenticated active user.
- **Role center**: The exact assignment value `System Admin` for the approved screen mappings. `ALL` is not treated as a wildcard.
- **Action flag**: One of `CanQuery`, `CanAdd`, `CanModify`, or `CanDelete`.
- **LOB**: A line of business. Every effective screen grant must resolve to an assigned LOB.
- **Branch scope**: A `user_branch_associations` row for the same owner and LOB. `IsAll = true` permits every location in that LOB; otherwise `LocationId` must match the requested location.
- **Unscoped screen entry**: An endpoint that has no LOB or branch in its route/query. It is allowed only when the effective assignment has at least one valid branch association in the assigned LOB.
- **Global administrative operation**: An operation whose authority is platform-wide or grants/revokes authority. It remains restricted to the existing `Admin` or `SystemAdmin` role claims.
- **ProgramAccess policy**: A named ASP.NET Core policy containing a fixed `ProgramAccessRequirement`.

## Requirements

### Requirement 1: Authenticate before authorizing

**Ubiquitous:** The API SHALL validate the JWT bearer token before evaluating any screen or global authorization policy.

**Event-driven:** WHEN a request has a missing, malformed, expired, or invalid-signature token, THE host SHALL return HTTP 401 and SHALL not consult menu assignments.

**Event-driven:** WHEN a request has a valid token but the principal lacks the required assignment or global role, THE host SHALL return HTTP 403.

**Assumption:** Existing issuer, audience, lifetime, signing-key validation, `ClaimTypes.Role`, and middleware ordering are correct and SHALL be reused without weakening them.

### Requirement 2: Resolve only authoritative programs

**Ubiquitous:** A screen policy SHALL identify a program by a server-side `ProgramName` constant and SHALL resolve the active `ScreenProgram` row before comparing `ProgramId`.

**Unwanted-event:** The service SHALL deny access when the named program is missing or inactive, when the assignment is missing, or when the assignment `ProgramId` does not equal the resolved active program identifier.

**Unwanted-event:** The service SHALL not accept a request-provided menu label, arbitrary display name, JWT menu claim, or arbitrary program identifier as the authorization key.

**Assumption:** The nine seeded `ProgramName` values in `ScreenProgramConfiguration` are authoritative and stable: `LookupMaster`, `NationalityMaster`, `OrganizationHierarchy`, `DocumentNumberControl`, `CourtMaster`, `EntityMaster`, `UserManagement`, `LocationMaster`, and `Organization`.

### Requirement 3: Evaluate effective assignments and action flags

**Event-driven:** WHEN an authenticated active user invokes a mapped screen endpoint, THE authorization service SHALL consider direct assignments and assignments inherited through active `user_group_members` rows and active `user_groups`.

**State-driven:** WHILE evaluating a mapped policy, THE service SHALL require the exact role center `System Admin`, the resolved `ProgramId`, the matching LOB, and the action flag required by the endpoint.

**State-driven:** GET list, detail, tree, children, and audit operations SHALL require `CanQuery`; POST create operations SHALL require `CanAdd`; PUT and activate/deactivate operations SHALL require `CanModify`; DELETE operations SHALL require `CanDelete`.

**Unwanted-event:** A row with a different role center, different program, inactive program, false action flag, inactive group, inactive user, or absent effective assignment SHALL not authorize the request.

**Assumption:** A role-center wildcard such as `ALL` is not supported for these policies until product approval explicitly defines its semantics.

### Requirement 4: Enforce LOB and branch isolation

**State-driven:** For an endpoint with a supplied LOB and/or location scope, THE service SHALL require an effective assignment in that LOB and a branch association owned by the same effective owner and LOB.

**State-driven:** A branch association with `IsAll = true` SHALL authorize any requested location within its assigned LOB; a non-ALL association SHALL authorize only its authoritative `LocationId`.

**State-driven:** For an unscoped screen entry, THE service SHALL require at least one valid branch association in the assignment's LOB and SHALL not guess a default LOB or branch.

**Unwanted-event:** The service SHALL deny access when the LOB is absent, the branch is outside the assigned LOB, the branch association belongs to a different owner, or a non-ALL association does not match the requested location.

**Assumption:** The currently mapped master endpoints do not expose LOB/branch values in their route or query. Their screen-entry check therefore requires a valid branch association in any assigned LOB. Any future request-body scope check must run in the service after model binding because authorization handlers execute before controller body binding.

### Requirement 5: Preserve global administrative boundaries

**State-driven:** `UserManagementController` SHALL remain protected by the existing `SystemAdmin` role policy because it can create, revoke, and alter authorization assignments.

**State-driven:** `OrganizationsController` SHALL require the existing `Admin` or `SystemAdmin` role claims for every operation because organization data is platform-wide.

**State-driven:** Document Number Control reads MAY use `DocumentNumberControl` plus `CanQuery`; scheme creation, update, activation, deactivation, audit, and number issuance SHALL remain `SystemAdmin`-only because numbering state is global.

**Ubiquitous:** Unmapped or specialized System Admin endpoints and all AccountsService operational policies SHALL retain their existing role/claim policies.

**Unwanted-event:** A menu assignment SHALL never grant permission to manage users, grant access, mutate global numbering, or change the platform organization.

### Requirement 6: Apply the approved screen mapping

**Event-driven:** The following endpoint groups SHALL use the named ProgramAccess policy and action flag shown below:

| Endpoint group | ProgramName | Query | Add | Modify | Delete |
| --- | --- | --- | --- | --- | --- |
| Lookup list | `LookupMaster` | GET list | POST | PUT | DELETE |
| Nationality list and audit | `NationalityMaster` | GET list/audit | POST | PUT | — |
| Organization hierarchy list/tree/children/audit | `OrganizationHierarchy` | GET all reads | POST | PUT | DELETE |
| Court list/detail/audit | `CourtMaster` | GET all reads | POST | PUT/activate/deactivate | — |
| Entity list/detail/audit | `EntityMaster` | GET all reads | POST | PUT/activate/deactivate | — |
| Location tree/level | `LocationMaster` | GET | POST | — | DELETE |
| Document Number Control reads | `DocumentNumberControl` | GET list/detail | — | — | — |

**Event-driven:** `LookupController.GetDropdown` SHALL remain authenticated-only until the UI confirms that it is exclusively part of Lookup Master rather than a shared reference endpoint.

### Requirement 7: Report effective permissions safely

**Event-driven:** `/api/auth/me/permissions` SHALL retain the existing all-active-program/all-flags response for `Admin` and `SystemAdmin` role claims.

**Event-driven:** For other active users, the endpoint SHALL read effective direct-plus-group assignments, resolve only active programs, filter by permitted LOB/branch scope, and OR action flags for the same authoritative program.

**Unwanted-event:** The endpoint SHALL omit inactive programs, unsupported program IDs, rows without valid scope, and arbitrary client-provided labels.

### Requirement 8: Test authorization behavior without changing production data

**Complex:** The test suite SHALL cover a Rohan-like active `User` with a matching `System Admin` assignment and branch scope, a user without the assignment, false action flags, wrong LOB, wrong branch, `IsAll`, inherited group access, inactive group access, Admin/SystemAdmin global access, missing/expired/invalid tokens, and preservation of User Management and Organization global boundaries.

**Ubiquitous:** Test fixtures SHALL use isolated in-memory data and deterministic JWT subjects. Tests SHALL not alter production database data, migrations, role assignments, or seed scripts.

## Dependencies and Assumptions

- Existing JWT authentication and `ClaimTypes.NameIdentifier`/`sub` subject claims remain available.
- `IUserManagementRepository` and `UserManagementRepository` remain the source for access assignments, group membership, programs, LOBs, and branch associations.
- `ScreenProgramConfiguration` remains the authoritative registry and is not changed by this feature.
- The approved feature is backend-only; no Finnova-UI changes are required in this ticket.
- No migration is required because all required tables already exist.
**Assumption:** Existing `Admin` and `SystemAdmin` role claims remain the only global bypass inputs. Token claim construction is reused unchanged, including application-role names already emitted by `TokenService`; whether an `Admin` application-role assignment without scalar `UserAccount.Role = Admin` is sufficient for every global operation must be confirmed against the existing production claim contract before implementation. This feature does not change role fields, app-role assignments, or JWT issuance.
- **Confirmation required:** whether any shared lookup dropdown should eventually require `LookupMaster + CanQuery`.
- **Confirmation required:** whether Document Number Control mutations may ever be LOB-scoped. Until confirmed, they remain global `SystemAdmin` operations.
- **Confirmation required:** whether any future endpoint should support a role-center wildcard or body-supplied LOB/branch scope.
