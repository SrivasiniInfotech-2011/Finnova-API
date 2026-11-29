# Authorization Policy Implementation Report

## Delivery status

The authorization review verdict was read from `authorization-policy-verdict.json`, followed by the review document at its `reviewDoc` path. The verdict contained three blockers: role-claim bypass, unsafe Location scope, and incomplete endpoint-boundary tests.

This delivery is a document-only implementation specification. Backend source files were not modified, and no database data, migrations, role assignments, JWT claims, frontend files, gateway routes, or unrelated files were changed.

## Files changed

Created:

- `.kiro/specs/authorization-policy-program-access/.config.kiro`
- `.kiro/specs/authorization-policy-program-access/requirements.md`
- `.kiro/specs/authorization-policy-program-access/design.md`
- `.kiro/specs/authorization-policy-program-access/tasks.md`
- `.agents/tasks/program-access/authorization-policy-implementation-report.md`

No files under `Finnova.Service`, `Finnova.Repository`, `Finnova.SystemAdminService`, `Finnova.UAService`, `Finnova.Tests`, or `Finnova.ApiGateway` were edited in this delivery.

## Policy mapping in the implementation specification

Assignment-based policies use the authoritative active `ScreenProgram.ProgramName` and `ProgramId`, exact role center `System Admin`, the relevant action flag, active LOB, and effective direct/group branch scope:

- Lookup: Query/Add/Modify/Delete → `LookupMaster` and `CanQuery`/`CanAdd`/`CanModify`/`CanDelete`.
- Nationality: Query/Add/Modify → `NationalityMaster` and matching flags.
- Organization Hierarchy: Query/Add/Modify/Delete → `OrganizationHierarchy` and matching flags.
- Court: Query/Add/Modify → `CourtMaster` and matching flags.
- Entity: Query/Add/Modify → `EntityMaster` and matching flags.
- Document Number Control reads: Query → `DocumentNumberControl` and `CanQuery`.

The specification removes Admin/SystemAdmin blanket success from mapped screen policies. Admin and SystemAdmin callers must have effective assignments for mapped screens.

Role/global boundaries remain unchanged:

- Organization administration uses `GlobalAdministrative` and remains Admin/SystemAdmin-only.
- User Management remains `SystemAdmin`-only because it grants/revokes authorization.
- Document Number Control mutations, audit, and issuance remain `SystemAdmin`-only because numbering is global.
- Accounts, JVE, service, appropriation, asset, drawee, challan, document, onboarding, identity-verification, and other unmapped operations retain their existing policies.
- Lookup dropdown remains authenticated-only pending confirmation that it is exclusive to Lookup Master.
- Location tree, level, create, and delete remain `GlobalAdministrative` pending a safe target LOB/branch contract and filtered read path.

## Commands and results

No build or test command was run. The workspace delivery convention for this task is specification-only, so source implementation and validation commands are supplied in `tasks.md` for the user to apply and execute.

The prescribed validation sequence is:

```powershell
dotnet test Finnova.Tests/Finnova.Tests.csproj --filter FullyQualifiedName~ProgramAccess
dotnet test Finnova.Tests/Finnova.Tests.csproj --filter FullyQualifiedName~Authorization
dotnet test Finnova.Tests/Finnova.Tests.csproj --filter FullyQualifiedName~GetMyPermissionsQueryHandlerTests
dotnet build Finnova.Backend.slnx
dotnet test Finnova.Tests/Finnova.Tests.csproj
```

Results for those commands are pending application of the copy-paste tasks.

The validation command that was run was:

```powershell
git status --short
```

It completed successfully and showed the new authorization source/test files and other unrelated working-tree changes already present. No files were staged or committed, and no unrelated changes were altered.

## Remaining ambiguity

- Product must confirm whether Location Master is platform-wide or must be LOB/branch-assignment based. The current API does not bind target LOB on create/delete and returns broad tree/level data, so assignment conversion is unsafe.
- Product must confirm whether Lookup dropdown is shared reference access or exclusive Lookup Master access.
- Product must confirm whether a future role-center wildcard such as `ALL` is allowed. The specification currently requires exact `System Admin`.
- Product must confirm whether any currently unmapped operational module should receive a new authoritative `ScreenProgram` row and action mapping. Arbitrary display labels must not be used.

## Endpoints that cannot safely be converted without confirmation

- `LocationsController` tree, level, create, and delete endpoints. They require a target-scope contract and scope-filtered result/mutation path before menu assignments can safely authorize them.
- `LookupController` dropdown, because it is currently a shared authenticated reference endpoint and its screen ownership is unclear.
- Document Number Control mutations, audit, and issuance, because they mutate or expose global numbering sequences.
- User Management operations, because they grant and revoke authorization.
- Organization administration, because it is platform-wide.
- Unmapped Asset, Drawee Bank, Challan Rule Set, Document, Customer Onboarding, Identity Verification, JVE, and Accounts operations until authoritative program/action mappings are approved.
