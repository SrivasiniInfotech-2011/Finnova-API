# Final verification evidence

## Execution record

A read-only `sqlcmd` query was run with Windows integrated authentication against:

```text
Server: DESKTOP-NA7T2EQ
Database: Finnova
```

The query used `SELECT` statements only. The idempotent repair script `assign-system-admin-programs.sql` was not executed. Therefore, no database writes occurred and the before/after live state is unchanged.

## Before and after counts

| Measure | Before read-only verification | After read-only verification |
|---|---:|---:|
| Active accounts matching `admin@finnova.com` | 1 | 1 |
| Active programs | 9 | 9 |
| Target assignments for active programs under `System Admin` | 9 | 9 |
| Active LOBs used by those assignments | 1 | 1 |
| Distinct target role centers | 1 | 1 |
| Database writes | 0 | 0 |

The “after” column means the state observed after the verification query, not after executing the repair script. The repair was deliberately not run because all required assignments were already present.

## Exact target verification

| UserAccountId | Email | IsActive | UserName | Application Role | Application role assignment rows |
|---|---|---:|---|---|---:|
| `00000000-0000-0000-0002-000000000000` | `admin@finnova.com` | 1 | `admin` | `Admin` | 1 |

The one active LOB used by all nine assignments is:

| LineOfBusinessId | LOB_Name | IsActive |
|---|---|---:|
| `00000000-0000-0000-0002-000000000001` | `Retail Lending` | 1 |

The existing role-center value on all nine direct assignments is exactly `System Admin`. No `System Administrator` value was used or created.

## Nine active programs and existing direct assignments

| ProgramId | ProgramName | DisplayName | AssignmentId | RoleCenterName | RoleCode | CanAdd | CanModify | CanQuery | CanDelete |
|---|---|---|---|---|---|---:|---:|---:|---:|
| `00000000-0000-0000-0001-000000000005` | `CourtMaster` | Court Master | `00000000-0000-0000-0003-000000000005` | System Admin | SYSTEM ADMINCOURTMASTER | 1 | 1 | 1 | 1 |
| `00000000-0000-0000-0001-000000000004` | `DocumentNumberControl` | Document Number Control | `00000000-0000-0000-0003-000000000004` | System Admin | SYSTEM ADMINDOCUMENTNUMBERCONTROL | 1 | 1 | 1 | 1 |
| `00000000-0000-0000-0001-000000000006` | `EntityMaster` | Entity Master | `00000000-0000-0000-0003-000000000006` | System Admin | SYSTEM ADMINENTITYMASTER | 1 | 1 | 1 | 1 |
| `00000000-0000-0000-0001-000000000008` | `LocationMaster` | Location Master | `00000000-0000-0000-0003-000000000008` | System Admin | SYSTEM ADMINLOCATIONMASTER | 1 | 1 | 1 | 1 |
| `00000000-0000-0000-0001-000000000001` | `LookupMaster` | Lookup Master | `00000000-0000-0000-0003-000000000001` | System Admin | SYSTEM ADMINLOOKUPMASTER | 1 | 1 | 1 | 1 |
| `00000000-0000-0000-0001-000000000002` | `NationalityMaster` | Nationality Master | `00000000-0000-0000-0003-000000000002` | System Admin | SYSTEM ADMINNATIONALITYMASTER | 1 | 1 | 1 | 1 |
| `00000000-0000-0000-0001-000000000009` | `Organization` | Organization | `00000000-0000-0000-0003-000000000009` | System Admin | SYSTEM ADMINORGANIZATION | 1 | 1 | 1 | 1 |
| `00000000-0000-0000-0001-000000000003` | `OrganizationHierarchy` | Organization Hierarchy | `00000000-0000-0000-0003-000000000003` | System Admin | SYSTEM ADMINORGANIZATIONHIERARCHY | 1 | 1 | 1 | 1 |
| `00000000-0000-0000-0001-000000000007` | `UserManagement` | User Management | `00000000-0000-0000-0003-000000000007` | System Admin | SYSTEM ADMINUSERMANAGEMENT | 1 | 1 | 1 | 1 |

## Safety result

- No role center was created.
- No program definition was altered.
- No other user was assigned access.
- No existing assignment was removed or updated.
- No database write statement was executed during final verification.
- No files were staged or committed.
