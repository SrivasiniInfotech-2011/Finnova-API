# Admin role assignment

Target database: `DESKTOP-NA7T2EQ / Finnova`

The executable script `assign-admin-role.sql` assigns only the application role `Admin` to the active account whose email is `admin@finnova.com`.

## Verified schema

- User table: `dbo.user_accounts`
  - Match: `Email = N'admin@finnova.com' AND IsActive = 1`
  - Exactly one active account was present.
- Role table: `dbo.app_roles`
  - Role name is unique through `IX_app_roles_Name`.
  - The role is an application role consumed by the application-role repository and role claims flow.
- Join table: `dbo.user_account_roles`
  - Columns: `UserAccountId`, `AppRoleId`
  - Composite primary key: `(UserAccountId, AppRoleId)`
  - Foreign keys reference `dbo.user_accounts(Id)` and `dbo.app_roles(Id)`.
  - No tenant, company, branch, or other scope column is required.

Before execution, the verified account was:

- UserAccountId: `00000000-0000-0000-0002-000000000000`
- Email: `admin@finnova.com`
- IsActive: `1`
- Existing application roles: six unrelated catalog roles
- `Admin` role rows: `0`
- Exact `Admin` assignment rows: `0`

## Script behavior

The script:

1. Requires SQL Server `DESKTOP-NA7T2EQ` and database `Finnova`.
2. Uses `XACT_ABORT ON`, serializable isolation, and an explicit transaction.
3. Refuses to continue unless exactly one active account matches the exact email.
4. Creates the missing `Admin` application role once, using the existing system-role conventions:
   - Id: `00000000-0000-0000-0003-000000000007`
   - Description: `Application administrator.`
   - IsSystem: `1`
   - CreatedAt: `2024-01-01T00:00:00.0000000`
5. Refuses an ambiguous role or a collision on the reserved role identifier.
6. Inserts only the missing `(UserAccountId, AppRoleId)` row and never updates or deletes an existing assignment.
7. Asserts exactly one resulting assignment before committing, then runs an independent postflight query.

The script is safe to rerun. A rerun leaves the existing role and assignment unchanged and reports `AlreadyPresent`.

## Execution evidence

Executed with Windows integrated authentication using `sqlcmd` against `DESKTOP-NA7T2EQ`, database `Finnova`.

Transaction result:

| Check | Result |
|---|---:|
| Active matching accounts | 1 |
| `Admin` role rows before | 0 |
| `Admin` role rows after | 1 |
| Exact assignment rows before | 0 |
| Exact assignment rows after | 1 |
| Assignment action | Inserted |

Idempotency rerun result:

| Check | Result |
|---|---:|
| Assignment rows before rerun | 1 |
| Assignment rows after rerun | 1 |
| Rerun action | AlreadyPresent |

Postflight confirmed:

- UserAccountId: `00000000-0000-0000-0002-000000000000`
- Email: `admin@finnova.com`
- IsActive: `1`
- AppRoleId: `00000000-0000-0000-0003-000000000007`
- RoleName: `Admin`
- IsSystem: `1`
- AssignmentCount: `1`

No application source, frontend, migration, specification, test, or lookup seed files were modified. No process was left running. No files were staged or committed.
