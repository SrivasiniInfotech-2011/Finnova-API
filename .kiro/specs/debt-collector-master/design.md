# Design Document: Debt Collector Master

## Overview

A flat master of collectors. Each collector links to an Entity Master Debt Collector (the party), may link to a User Management user (when an employee), has a LOB and Branch scope, optional escalation users, and a monthly target and commission grid.

```mermaid
flowchart LR
  EM[Entity Master<br/>type DebtCollector] --> DCM
  UM[User Management<br/>UserAccount] --> DCM[Debt Collector Master<br/>collector = person]
  LOB[LOB / Branch] --> DCM
  DCM --> AR[Allocation Rules<br/>auto-assignment]
  AR --> ASG[Assignments to the collector]
```

## Reused vs New

| Reused | New |
|---|---|
| `EntityMaster` (read only) | Entities `DebtCollectorMaster`, `DebtCollectorTarget`, `DebtCollectorAuditEntry` |
| `UserAccount` (read only) as employee source | `IDebtCollectorMasterRepository` |
| `ILineOfBusinessReferencePort`, `IBranchReferencePort` | Pure `DebtCollectorMasterRules`, `DebtCollectorScope` |
| MediatR + FluentValidation, ProgramAccess, middleware, gateway alias, UI service pattern | Controller `api/debt-collector-master`, UI page |

## Requirements Coverage

| Requirement | Where |
|---|---|
| R1 create | `CreateDebtCollectorCommandHandler`, `DebtCollectorMasterRules` |
| R2 scope | `DebtCollectorMasterRules.ValidateScope`, `DebtCollectorScope.Covers` |
| R3 targets | `DebtCollectorMasterRules.ValidateTargets` |
| R4 modify, activate | `UpdateDebtCollectorCommandHandler`, `SetDebtCollectorActiveCommandHandler` |
| R5 query | queries, references |
| R6 security, errors | policies, middleware `ERR-DCM-*` |
| R7 assignment link | repository `GetActiveCollectorsAsync` (also checks Entity active), assignment guard and run handler |
| R8 UI | `DebtCollectorMaster.tsx` |
| R9 tests | unit and property tests, Vitest |

## Data Model

```
debt_collector_masters
  Id PK, Code nvarchar(10) UNIQUE, EntityId (EntityMaster.Id), CollectorType int,
  UserAccountId null (UNIQUE where not null), Name nvarchar(100), Address nvarchar(200) null,
  LineOfBusinessId null, BranchId null, NextLevelUserId null, SuperLevelUserId null,
  IsActive, CreatedAtUtc, UpdatedAtUtc, CreatedBy, UpdatedBy
  INDEX (EntityId), (LineOfBusinessId, BranchId, IsActive)

debt_collector_targets
  Id PK, CollectorId FK cascade, Period int (YYYYMM), LineOfBusinessId null,
  TargetAmount decimal(19,2), CommissionPercent decimal(5,2), SpecialCommissionPercent decimal(5,2) null
  UNIQUE (CollectorId, LineOfBusinessId, Period)

debt_collector_master_audit
  Id PK, CollectorId, Action int, OldValues nvarchar(2000) null, NewValues nvarchar(2000) null,
  Summary nvarchar(300), ChangedBy nvarchar(100), ChangedAtUtc   INDEX (CollectorId, ChangedAtUtc)
```

## How collectors are picked: branch-wise or general

The FRS lets the company choose. This design supports all four with one rule, and recommends **branch-wise** (`LobBranch`).

1. **Master says who may serve where.** Each collector carries a LOB and Branch (blank = all). The scope mode fixes which of the two must be filled, for every collector.
2. **Allocation rule says which accounts go to whom.** A rule names a collector, a day slab, an optional severity, and an optional LOB and Branch. Blank LOB or Branch on the rule is filled from the collector.
3. **Engine picks.** For each overdue account it keeps rules whose LOB and Branch fit the account, takes the most specific ones (Branch 4, LOB 2, Severity 1), and gives the account to the collector with the fewest active accounts, inside any cap.

| Scope mode | Collector rows | Result |
|---|---|---|
| `LobBranch` (recommended) | LOB and Branch set | Each branch has its own collectors. An account goes to a collector of its own branch and LOB. |
| `Branch` | Branch set | Branch-wise, all LOBs. |
| `Lob` | LOB set | Pool for a whole LOB across branches. |
| `Company` | both blank | One central pool for all accounts. |

A branch with no collector gets `NO_MATCHING_RULE` and shows up in the run exceptions. A fallback to a central pool is a general rule with a lower specificity: because the more specific rule wins, a company-level collector only gets accounts of branches that have no branch-level rule. No extra code is needed.

## Contracts

See `DebtCollectorMasterContracts.cs` in the tasks file. Enums travel as strings.

## Impact on `debt-collector-auto-assignment`

The allocation rule's collector id now points to `debt_collector_masters.Id`. The tasks file here ends with a section that lists the exact edits to apply to that spec.

## Error Handling

| Case | HTTP | Code |
|---|---|---|
| Validation (code, type, scope, escalation, period, rates) | 400 | ERR-DCM-400 |
| Not found | 404 | ERR-DCM-404 |
| Duplicate code or employee already a collector | 409 | ERR-DCM-409 |
| Unexpected | 500 | ERR-DCM-500 |

## Security

JWT required. Program access `DebtCollectorMaster`. Actor from the principal. Employee data used: user id and name only.

## Design Decisions

1. **Collector = person, linked to an Entity Master party.** The user asked for employees tied to an Entity Master Debt Collector. This keeps agency data (licence number, registration) in Entity Master and does not copy it.
2. **Employees come from User Management.** It is the only employee-like master in the platform. Cost: collectors must exist as users first.
3. **Scope mode as a setting.** The FRS wants one logic everywhere. A setting plus validation enforces it without data migration tools.
4. **Monthly period only.** Matches the monthly Demand cycle. It also makes the "consistent period logic" rule trivial.
5. **Whole-grid replace on update.** The grid is small and rules span rows. One transaction keeps it consistent.
6. **Region and Rule Card sequences not included.** No Region master exists. The FRS Rule Card (postal code, product, sales person keys) is a possible later extension of allocation rules.

## Implementation-Ordered Task List

1. Enums and entities
2. Exceptions
3. Contracts
4. EF configuration, DbContext, program seed, migration
5. Repository, DI
6. Pure rules and scope
7. Options and service slice
8. Authorization, controller, middleware, gateway, host config
9. Backend tests
10. Frontend model and services
11. Frontend validation, page, route, nav
12. Frontend tests
13. Edits to the auto-assignment spec
