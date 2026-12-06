# Design Document: Debt Collector Dues Reassignment (FINNOVA-69)

## Overview

A supervisor picks a LOB, optional Branch and a source collector. The service lists the collector's Active assignments from the latest monthly Demand period. The supervisor chooses accounts and a target (a collector, or a Category). A pure planner decides the new collector for each account. The service then closes the old assignments, creates new `Manual` ones, and writes history and one transfer header in one transaction.

```mermaid
flowchart LR
  UI[Transfer screen] --> C[Candidates query<br/>latest Demand period]
  UI --> M[MoveDuesCommand]
  M --> P[ManualTransferPlanner<br/>pure]
  P --> A[Apply in 1 transaction<br/>assignments + history + header]
  A --> L[(Assignments / History<br/>shared with auto-assignment)]
  AUTO[Auto assignment run] -. respects MANUAL_LOCK .-> L
```

## Reused vs New

| Reused | New |
|---|---|
| `DebtCollectorAssignment`, `DebtCollectorAssignmentHistory` (auto-assignment) with `Manual` source, `ManualReassigned` action | Entity `DebtCollectorDueTransfer` (header) |
| `IDebtCollectionRepository` (collectors, load, rules, add assignment and history, transaction) | `IDebtCollectorTransferRepository` |
| `IOverdueAccountSource.GetLatestCompletedAsync` (latest Demand period) | Pure `ManualTransferPlanner` |
| `DebtCollectorScope.Covers` (master), `AgingBucketSnapshot` config (slab to Category) | Handlers, controller, UI |
| ProgramAccess, middleware, gateway alias, UI service pattern | Columns: `CategoryOverride` on assignments; `TransferId`, `EffectiveDate`, `OverdueAmount` on history |

The namespace is `Finnova.Service.DueTransfer` and the entity is `DebtCollectorDueTransfer`, to avoid a clash between a namespace and a type name.

## Requirements Coverage

| Requirement | Where |
|---|---|
| R1 list | `GetTransferCandidatesQuery`, `GetEligibleTargetsQuery` |
| R2 collector move | `ManualTransferPlanner.PlanToCollector`, `MoveDuesCommandHandler` |
| R3 category move | `ManualTransferPlanner.PlanToCategory` |
| R4 safety | validator, handler (stale check, transaction, idempotency) |
| R5 history | history rows, header, `GetTransfers*` queries |
| R6 interplay | engine `MANUAL_LOCK` (existing), `CategoryOverride` column |
| R7 security | policies, middleware `ERR-DCT-*` |
| R8 UI | `DebtCollectorTransfer.tsx` |
| R9 tests | planner unit and property tests, handler tests, Vitest |

## Data Model

```
debt_collector_due_transfers   (header, append only)
  Id PK, IdempotencyKey nvarchar(200) UNIQUE, LineOfBusinessId, BranchId null,
  FromDebtCollectorId, ToDebtCollectorId null, ToCategory int null,
  DemandPeriodYear, DemandPeriodMonth, EffectiveDate date, Remarks nvarchar(500),
  AccountCount int, TotalAmount decimal(19,2), ActorId nvarchar(100), CorrelationId nvarchar(100), CreatedAtUtc
  INDEX (LineOfBusinessId, CreatedAtUtc), (FromDebtCollectorId), (ToDebtCollectorId)

debt_collector_assignments      + CategoryOverride int null
debt_collector_assignment_history + TransferId uniqueidentifier null, EffectiveDate date null, OverdueAmount decimal(19,2) null
                                    INDEX (TransferId)
```

## Planner (pure)

Inputs: the selected accounts (assignment id, account id, LOB, Branch, Region, source collector, day slab, amount), the target, collectors in scope, active rules, slab-to-Category map, current load.

- **To collector:** target must differ from the source and cover every account (`Covers`). Errors list up to 10 accounts.
- **To Category:** for each account in account-id order, candidates are active rules whose slab maps to the Category, whose collector is active and covers the account, and whose own LOB, Branch and Region criteria fit the account. The collector with the lowest load wins; ties go to lower Priority, then rule Code. Load is updated after each pick. An account with no candidate makes the plan fail with the "not possible" message.

Capacity caps are ignored (A5).

## Apply (one transaction)

1. Begin transaction. Load the source collector's Active assignments for the latest period (tracked). Selected ids must all be present, else 409.
2. Plan. On errors, roll back and throw.
3. Insert the transfer header (unique key). A unique-key clash means a concurrent identical request: roll back and return the stored one.
4. Phase 1: mark old assignments `Superseded`. Save every 1,000 changes.
5. Phase 2: insert new `Manual` assignments (copy classification fields) and history rows. Save every 1,000 changes.
6. Commit.

A race with a running automatic assignment is closed by re-reading inside the transaction and by the unique filtered index (one Active row per account). A lost race ends as a 409 and the supervisor retries.

## API

Route prefix `api/debt-collector-transfer`, gateway alias `/api/ua/api/debt-collector-transfer/**`.

| Method | Path | Policy |
|---|---|---|
| GET | `/candidates` | Query |
| GET | `/targets` (eligible collectors for LOB and Branch) | Query |
| POST | `/transfers` (header `Idempotency-Key` optional) | Add |
| GET | `/transfers`, `/transfers/{id}` | Query |

## Error Handling

| Case | HTTP | Code |
|---|---|---|
| Validation (target rule, remarks, coverage, same collector) | 400 | ERR-DCT-400 |
| No Demand run, transfer not found | 404 | ERR-DCT-404 |
| Category not possible, stale selection | 409 | ERR-DCT-409 |
| Unexpected | 500 | ERR-DCT-500 |

## Security

JWT required. ProgramAccess `DebtCollectorTransfer`. Actor from the principal. Responses carry ids, codes and account display text.

## Design Decisions

1. **Reuse assignment and history tables.** FRS 6.4.20 says all collector details live in one table. One table also keeps `MANUAL_LOCK` and reports consistent.
2. **Contract grain, due-serial deferred.** The Demand data holds no due serial numbers. Building a due-level table now would invent data. The port to add later is the source of due serials.
3. **Header plus history rows.** The header answers "what did the supervisor do"; history rows answer "what happened to this account". Both are append only.
4. **Category move via rules.** The FRS routes a Category move to "the collector mapped to the Category". Our mapping is the allocation rules, so the planner reuses them, and no new Category-to-collector table exists.
5. **All or nothing.** A partial move would leave a supervisor guessing which accounts moved.
6. **Totals computed.** A stored header "Amount" can drift when an automatic run releases accounts.

## Implementation-Ordered Task List

1. Enum values, reason codes, entities, column additions
2. Exceptions
3. Contracts
4. EF configuration, DbContext, program seed, migration
5. Repository, DI
6. Pure planner
7. Service slice
8. Authorization, controller, middleware, gateway
9. Backend tests
10. Frontend model and services
11. Frontend validation, page, route, nav
12. Frontend tests
