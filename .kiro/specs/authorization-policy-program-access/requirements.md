# Requirements Document — Assignment-Based Program Authorization

## Introduction

Finnova currently mixes two authorization models. JWT scalar/application roles correctly protect authentication and platform-wide administration, but several screen endpoints also allow access through those roles instead of evaluating the user's `user_access_assignments`, role center, active program, action flag, and LOB/branch scope. This feature makes mapped screen authorization assignment-based without changing user `Role` values, JWT construction, database data, or role assignments.

The backend remains the source of authorization truth. The SystemAdmin and UA hosts register the same named policies, and the gateway continues to forward bearer tokens without duplicating authorization. Screen policy evaluation resolves the active authoritative `ScreenProgram` by its server-side `ProgramName`; a request label, menu label, role code, or JWT value cannot substitute for that registry row.

Finnova is India-only and English-only. This feature adds no bilingual fields, non-English values, RTL behavior, or translation infrastructure.

## Glossary

- **Scalar role**: The `UserAccount.Role`/JWT role claim such as `User` or `Admin`.
- **Application role**: A role name emitted from the application's role assignments, including `SystemAdmin`.
- **Program assignment**: A row in `user_access_assignments` owned directly by a user or inherited through an active user group.
- **Screen program**: An active authoritative `ScreenProgram` registry row identified by `ProgramName` and `ProgramId`.
- **Role center**: The exact access-assignment grouping required by a mapped screen. Current mappings require `System Admin`.
- **Action flag**: One of `CanQuery`, `CanAdd`, `CanModify`, or `CanDelete`.
- **Effective access**: Direct user assignments plus assignments and branch associations inherited through active group membership, only for an active user.
- **LOB**: An active `LineOfBusiness` identified by `LineOfBusinessId`.
- **Branch scope**: A matching `UserBranchAssociation` in the assignment's LOB. `IsAll` permits any branch in that LOB; otherwise the requested location must match `LocationId`.
- **Global operation**: An operation whose authority is platform-wide and must remain protected by `Admin`/`SystemAdmin` or a dedicated service permission, such as organization administration or user authorization management.

## Dependencies and Assumptions

- **Assumption — exact role center:** Mapped System Admin screen assignments require the exact English value `System Admin`. A wildcard such as `ALL` is not equivalent and is not supported.
- **Assumption — active account:** A valid assignment is usable only when the authenticated `UserAccount` exists and is active.
- **Assumption — active references:** The resolved `ScreenProgram` and `LineOfBusiness` must both be active. Missing or inactive references fail closed.
- **Assumption — effective group access:** Direct rows and rows owned by active groups are both effective. Inactive groups and inactive users contribute no access.
- **Assumption — unscoped screen entry:** A mapped endpoint that does not carry a target LOB or branch may be entered only when the effective assignment has at least one branch association in its assigned active LOB. The endpoint's data layer must still avoid returning data outside the user's permitted scope where the underlying data is LOB/branch-sensitive.
- **Assumption — location master boundary:** Location hierarchy responses and mutations currently have no safe target-scope contract. They remain behind `GlobalAdministrative` until product confirms whether Location Master is a platform-wide master or supplies a target-Lob/target-branch contract and filtered data path. This is a deliberate fail-closed choice.
- **Assumption — permissions response:** `/api/auth/me/permissions` reports assignment-derived permissions for the mapped catalog. Its `IsAdmin` indicator may describe the caller's role for UI purposes, but it never grants screen access and does not cause all flags to become true.
- **Dependency — existing schema:** This feature reuses `ScreenProgram`, `UserAccessAssignment`, `UserBranchAssociation`, `LineOfBusiness`, `UserGroup`, and `UserGroupMember`; it creates no migration and changes no database data.
- **Dependency — existing authentication:** JWT validation remains responsible for 401 responses. Authorization policies remain responsible for 403 responses after authentication.

## Requirements

### Requirement 1: Resolve authoritative program access

**Ubiquitous:** The authorization service SHALL resolve the active `ScreenProgram` by the fixed server-side `ProgramName` in the policy catalog and SHALL compare its authoritative `ProgramId` to the effective assignment.

**Unwanted-event:** If the program is missing, inactive, not in the approved catalog, or the assignment program ID differs, the service SHALL deny access.

### Requirement 2: Evaluate effective assignments

**Ubiquitous:** For every mapped screen policy, the service SHALL identify the authenticated subject from `ClaimTypes.NameIdentifier`, then `sub`, and SHALL evaluate only an active user account.

**Event-driven:** When a request is authorized, the service SHALL load direct assignments and assignments inherited through active `user_group_members` and active `user_groups`, together with direct and group-owned branch associations.

**Unwanted-event:** The service SHALL deny access when the identity is absent or invalid, the user is inactive or missing, the group is inactive, or no effective assignment exists.

### Requirement 3: Enforce role center, LOB, branch, and action

**Ubiquitous:** A mapped policy SHALL require the exact catalog role center, the policy action flag, an active matching LOB, and a permitted branch association.

**Event-driven:** For Query, Add, Modify, and Delete policies, the evaluator SHALL use `CanQuery`, `CanAdd`, `CanModify`, and `CanDelete`, respectively.

**Event-driven:** When a request supplies a LOB, the evaluator SHALL require that LOB to match the assignment. When it supplies a branch, the evaluator SHALL require `IsAll` or the exact requested `LocationId` in that LOB.

**Unwanted-event:** Missing scope, wrong LOB, wrong branch, inactive LOB, wrong role center, and false action flags SHALL result in denial rather than a fallback to any other assignment.

### Requirement 4: Preserve role-gated global operations

**Ubiquitous:** GlobalAdministrative SHALL accept only the existing `Admin` or `SystemAdmin` role claims.

**Ubiquitous:** User Management, organization administration, document-number mutations and issuance, service-only permissions, JVE operations, appropriation operations, and unmapped modules SHALL retain their existing dedicated role/claim policies.

**Unwanted-event:** A screen assignment SHALL NOT grant authority to create or revoke authorization, administer the organization globally, mutate global numbering, or invoke an unmapped operation.

### Requirement 5: Remove blanket screen bypasses

**Unwanted-event:** A principal with `Admin` or `SystemAdmin` SHALL NOT automatically satisfy a mapped screen policy, action flag, active-user check, program check, LOB check, or branch check.

**Event-driven:** An Admin or SystemAdmin caller SHALL access a mapped screen only through its effective assignment, while its role claims SHALL continue to authorize genuinely global policies.

### Requirement 6: Report effective permissions consistently

**Event-driven:** When `/api/auth/me/permissions` is called by an authenticated user, the handler SHALL return only active authoritative programs in the approved catalog for which effective rows have the exact role center, active LOB, permitted branch scope, and at least one granted action flag.

**Event-driven:** When multiple effective rows resolve to the same program, the handler SHALL OR each action flag independently.

**Unwanted-event:** The handler SHALL NOT return every active program with all flags true for Admin/SystemAdmin, SHALL NOT trust a client-supplied program label, and SHALL omit inactive or unassigned programs.

### Requirement 7: Preserve authentication status behavior

**Ubiquitous:** Missing, invalid, or expired bearer tokens SHALL remain 401 responses.

**Ubiquitous:** An authenticated principal without a matching effective assignment SHALL receive 403 for a mapped screen policy.

### Requirement 8: Protect Location Master conservatively

**State-driven:** Until product confirms a scope contract and filtered read/write behavior, Location Master tree, level, create, and delete endpoints SHALL use `GlobalAdministrative` rather than assignment-based Location policies.

**Unwanted-event:** A location assignment SHALL NOT be treated as permission to enumerate a full hierarchy or mutate an arbitrary route ID without target LOB/branch validation.

### Requirement 9: Preserve gateway and data boundaries

**Ubiquitous:** The gateway SHALL continue forwarding the bearer token to the existing SystemAdmin and UA clusters and SHALL not add an authorization bypass or duplicate authorization logic.

**Ubiquitous:** The change SHALL not modify migrations, database rows, role assignments, token claim construction, frontend files, lookup scripts, or unrelated authorization policies.

### Requirement 10: Verify endpoint boundaries

**Complex:** The focused test suite SHALL cover assigned-user query success, unassigned-user 403, unsupported action flags, wrong LOB, wrong branch, active-group inheritance, inactive-user/group denial, unauthenticated 401, global-operation 403 for a non-global user, Admin/SystemAdmin global success, and mapped-screen Admin behavior through assignments.
