# System Admin program access

## Scope

- Target server: `DESKTOP-NA7T2EQ`
- Target database: `Finnova`
- Target account: `admin@finnova.com`
- Target role center: existing `System Admin`
- Executable script: `assign-system-admin-programs.sql`
- Script status: **not executed**
- Database activity for this task: **read-only final verification only**

The script is a pending, idempotent repair for the target user's direct program assignments. It is not a migration and does not create a role center, alter program definitions, assign another user, or remove access.

## Script behavior

The script:

1. Requires SQL Server `DESKTOP-NA7T2EQ` and database `Finnova`.
2. Requires exactly one active `user_accounts` row with the exact email `admin@finnova.com`.
3. Requires the confirmed active-program scope to contain nine rows, but enumerates those rows from `dbo.programs WHERE IsActive = 1`; it does not hard-code program names or IDs.
4. Uses the existing `System Admin` role-center key. Role-center catalog metadata is application-defined, so the script does not create or mutate a role-center table. Existing target assignments are checked to ensure the target already uses only `System Admin`.
5. Resolves the target's existing assignments to exactly one active line of business and refuses to guess a different LOB.
6. Inserts only missing `(user, active LOB, System Admin role center, active program)` assignments. Missing rows receive all four access rights. Existing rows are not updated or deleted.
7. Uses a serializable transaction, locking, duplicate checks, and postflight assertions that every active program has exactly the target access profile.
8. Reports before count, inserted count, after count, and one postflight detail row per active program.

On the verified live state, executing the script would report `AssignmentCountBefore = 9`, `InsertedAssignmentCount = 0`, and `AssignmentCountAfter = 9`. It was intentionally not executed.

## Read-only final verification

The final verification found:

| Check | Result |
|---|---:|
| SQL Server / database | `DESKTOP-NA7T2EQ / Finnova` |
| Exact active accounts matching `admin@finnova.com` | 1 |
| Target account | `00000000-0000-0000-0002-000000000000` (`admin`, `Admin`) |
| Active programs | 9 |
| Target direct assignments for active programs | 9 |
| Active LOBs used by target assignments | 1 (`Retail Lending`) |
| Target role centers | 1 (`System Admin`) |
| Database writes during this task | 0 |

The exact nine active programs and assignments are recorded in `evidence.md`. All nine existing assignments use `System Admin`, the same active LOB, and all four rights are enabled.

## Files and repository boundaries

Only this task directory was created. No application source, frontend files, migrations, specifications, tests, lookup scripts, or live database rows were modified. No files were staged or committed.
