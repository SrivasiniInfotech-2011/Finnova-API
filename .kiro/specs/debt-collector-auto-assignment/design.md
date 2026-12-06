# Design Document: Debt Collector Auto-Assignment

## Overview

After a monthly Demand run completes, a hosted worker (or a supervisor) starts an **Assignment Run** for one Line of Business. The run reads overdue accounts, classifies each with the current Aging Bucket Snapshot, and a **pure engine** picks a Debt Collector from the Allocation Rules. The service then writes assignments and history in one transaction.

```mermaid
flowchart LR
  D[Demand run completed] --> W[Auto_Assignment_Worker<br/>poll 300 s]
  S[Supervisor<br/>POST /runs] --> H
  W --> H[StartAssignmentRunCommandHandler]
  H --> SRC[IOverdueAccountSource<br/>Demand rows + age]
  H --> AG[AgingBucketSnapshot<br/>FINNOVA-68]
  H --> REPO[IDebtCollectionRepository<br/>rules, collectors, current, load]
  SRC --> ENG
  AG --> ENG
  REPO --> ENG[DebtCollectorAllocationEngine<br/>pure]
  ENG --> APPLY[Apply in 1 transaction<br/>assignments + history + run]
```

The engine has no I/O. Everything it needs is passed in, so it is easy to property-test.

## Reused vs New

| Reused | New |
|---|---|
| `EntityMaster` (type `DebtCollector`) as the collector master | Entities: rule, rule audit, assignment, assignment history, assignment run |
| `DemandRun`, `DemandRunRevision`, `DemandRow` (read only) | `IOverdueAccountSource` + EF implementation |
| `AgingBucketSnapshot` (spec `aging-bucket-parameter-master`) | `DebtCollectorAllocationEngine`, `OverdueAgeCalculator` (pure) |
| `ILineOfBusinessReferencePort`, `IBranchReferencePort` | `IDebtCollectionRepository` + implementation |
| `IClock`, `BackgroundService` pattern from `DemandRunWorker` | Worker `DebtCollectorAutoAssignmentWorker` |
| ProgramAccess policies, middleware, gateway alias, UI service pattern | Controller, handlers, 3 UI screens |

No change to Demand Processing or Entity Master. Collectors come from the Debt Collector Master (spec `debt-collector-master`); its task 13 lists the small edits this spec's code needs.

## Requirements Coverage

| Requirement | Where |
|---|---|
| R1 rules | `Create/Update/SetActive` rule commands, `AllocationRuleGuard`, `GetRules*` queries, rule audit |
| R2 matching | `DebtCollectorAllocationEngine.BuildPool` |
| R3 choose collector | `DebtCollectorAllocationEngine.Decide` |
| R4 lifecycle | engine decisions + `StartAssignmentRunCommandHandler.ApplyAsync`; unique filtered index |
| R5 run | `StartAssignmentRunCommandHandler`, worker, run table with unique key |
| R6 source | `IOverdueAccountSource`, `OverdueAccountSource`, `OverdueAgeCalculator` |
| R7 history, queries | `DebtCollectionQueries`, history table |
| R8 FINNOVA-69 | `Source`, `ManualReassigned`, `Remarks` columns exist |
| R9 security | policies, actor from JWT, no personal data |
| R10 errors | exceptions + middleware branch `ERR-DCA-*` |
| R11 UI | three pages, service layer |
| R12 performance | bulk loads, batch saves of 1,000 |
| R13 tests | engine unit and property tests, handler tests on EF InMemory, Vitest |

## Data Model

```
debt_collector_allocation_rules
  Id PK, Code nvarchar(30) UNIQUE, DebtCollectorId, DaySlabCode nvarchar(20), Severity int null,
  LineOfBusinessId null, BranchId null, Priority int, MaxActiveAccounts int null, IsActive,
  CreatedAtUtc, UpdatedAtUtc, CreatedBy, UpdatedBy
  UNIQUE (DebtCollectorId, DaySlabCode, Severity, LineOfBusinessId, BranchId)   -- SQL Server treats NULLs as equal here
  INDEX (DaySlabCode, IsActive)

debt_collector_rule_audit
  Id PK, RuleId, Action int, OldValues nvarchar(2000) null, NewValues nvarchar(2000) null,
  Summary nvarchar(300), ChangedBy nvarchar(100), ChangedAtUtc   INDEX (RuleId, ChangedAtUtc)

debt_collector_assignments
  Id PK, AccountId, CustomerId, BranchId, LineOfBusinessId, DebtCollectorId, DaySlabCode, Severity int,
  OverdueDays int, OverdueAmount decimal(19,2), DemandPeriodYear, DemandPeriodMonth,
  Status int (0 Active, 1 Superseded, 2 Released), Source int (0 Auto, 1 Manual),
  RuleId null, AssignmentRunId null, BucketConfigVersion int, AssignedAtUtc, ReleasedAtUtc null, AssignedBy
  UNIQUE (AccountId) WHERE Status = 0
  INDEX (DebtCollectorId, Status), (LineOfBusinessId, BranchId, Status)

debt_collector_assignment_history   (append only)
  Id PK, AssignmentId null, AccountId, PreviousDebtCollectorId null, NewDebtCollectorId null,
  Action int, Source int, ReasonCode nvarchar(40), Remarks nvarchar(500) null, RunId null,
  ActorId, OccurredAtUtc, DaySlabCode null, OverdueDays null
  INDEX (AccountId, OccurredAtUtc), (RunId, Action)

debt_collector_assignment_runs
  Id PK, IdempotencyKey nvarchar(200) UNIQUE, Trigger int, Status int, LineOfBusinessId, BranchId null,
  PeriodYear, PeriodMonth, AsOfDate date, DemandSourceKey nvarchar(64), BucketConfigVersion,
  Evaluated, Assigned, Reassigned, Unchanged, Released, Unassigned,
  ActorId, CorrelationId, StartedAtUtc, CompletedAtUtc null, FailureReason nvarchar(300) null
  INDEX (LineOfBusinessId, StartedAtUtc)
```

## Engine (pure)

Inputs: overdue accounts, `AgingBucketSnapshot`, active rule views, current assignments by account (view), set of active collector ids, load per collector.

Per account, in order (overdue days desc, account id asc):

1. Classify. No classification gives `Unassigned / NOT_CLASSIFIABLE`.
2. Current is `Manual` and its collector is active: `Unchanged / MANUAL_LOCK`.
3. Build pool: active rules whose collector is active and whose criteria match. Keep top specificity. One rule per collector (lowest Priority, then Code).
4. Pool empty: `Unassigned / NO_MATCHING_RULE`.
5. Current exists, same day slab, collector in pool: `Unchanged / STICKY`.
6. Open collectors = pool entries under their cap. None open: `Unassigned / CAPACITY_EXHAUSTED`.
7. Pick the lowest (Load, Priority, Code). If it equals the current collector, `Unchanged / SAME_COLLECTOR`. Else `Assigned / RULE_MATCH` (no current) or `Reassigned` with reason `BUCKET_CHANGED`, `COLLECTOR_NOT_IN_POOL`, or `COLLECTOR_INACTIVE`. Update Load.

Releases: current assignments in scope whose account is not overdue, from a period at or before the run period, only when the Demand source is fully `Completed`.

Why the output is stable: ordering is total, ties break on ordinal keys, and Unchanged decisions (steps 2, 5, 7) cover every account the engine produced earlier. A second run on the result changes nothing.

## Apply (one transaction)

1. Insert the run row (`Running`) with its unique key. On a unique-key race, return the existing run.
2. Phase 1: close old assignments (`Superseded` for reassigned, `Released` for unassigned and cured), refresh `Unchanged` rows. Save every 1,000 entities.
3. Phase 2: insert new assignments and history rows. Save every 1,000 entities. Phase 1 saves first so the unique filtered index never sees two Active rows for an account.
4. Update the run counts and status. Commit.
5. On error: roll back, clear the change tracker, mark the run `Failed` with a safe text, and rethrow.

A `Failed` run, or a `Running` run older than `StaleRunMinutes`, is retried by the worker on the next poll with the same key.

## Overdue source and age

`IOverdueAccountSource` (in `Finnova.Repository.Interfaces`, implemented over `FinnovaDbContext`):

- `GetLatestCompletedAsync(lob)`, `FindCompletedAsync(lob, y, m)`, `ListLatestCompletedPerLobAsync()`: return `DemandPeriodRef` (LOB, period, whether all runs are `Completed`, current revision ids, **RunDate**). Only `Monthly` runs are read. `RunDate` is the earliest Asia/Kolkata run date of the period. `IdempotencyKey` is `demand:{lob}:{yyyymm}:{hash of revision ids}`, so a new Demand revision gives a new key.
- `ReadAsync(period, branchId, asOf)`: one grouped query for current arrears per account, one query for earlier periods with their run dates, and chunked (2,000 ids) `DISTINCT` lookups for earlier arrears. No per-account queries.

`OverdueAgeCalculator` (pure, in `Finnova.Models`): `asOf - RunDate` of the oldest period in the account's unbroken arrears chain (36 periods at most). The Days Past Due report must call the same function so its buckets match the assignments.

## Schedule and Performance

```
Demand run (day D) -> worker waits -> day D+1, from 01:00 IST: one assignment run per LOB
                                      -> Days Past Due and assignment reports ready by D+1 afternoon
```

- **One central batch.** One run per LOB for all branches. The branch filter exists only for manual runs.
- **Gate.** The worker skips a period until `RunDate < today` and local time is at least `StartAfterLocalTime`. It polls every 300 s; the unique run key makes a repeat poll a no-op.
- **Set-based I/O.** About 6 queries per run, whatever the account count. Writes go in batches of 1,000 inside one transaction.
- **Memory.** 50,000 accounts with rules and current assignments take a few tens of MB.
- **Watch.** `SlowRunWarnMinutes` (default 30) logs a warning when a run is slow.
- **Indexes to check** on Demand tables (owned by Demand Processing, not changed here): `DemandRows (DemandRunRevisionId, Status, Arrears)` and `DemandRuns (LineOfBusinessId, PeriodYear, PeriodMonth)`. If plans scan, add them in a Demand Processing change.

## Contracts

See `DebtCollectionContracts.cs` in the tasks file. Enums travel as strings. Reason codes are strings from `AssignmentReasonCodes`.

## API

Route prefix `api/debt-collector-assignment`, gateway alias `/api/ua/api/debt-collector-assignment/**`.

| Method | Path | Policy |
|---|---|---|
| GET | `/references` | rule Query |
| GET | `/rules`, `/rules/{id}`, `/rules/{id}/audit` | rule Query |
| POST | `/rules` | rule Add |
| PUT | `/rules/{id}`, POST `/rules/{id}/activate`, `/deactivate` | rule Modify |
| POST | `/runs` (header `Idempotency-Key` optional) | assignment Add |
| GET | `/runs`, `/runs/{id}` | assignment Query |
| GET | `/assignments`, `/assignments/history/{accountId}` | assignment Query |

## Error Handling

| Case | HTTP | Code |
|---|---|---|
| Validation (FluentValidation, collector inactive, unknown slab, LOB or Branch missing) | 400 | ERR-DCA-400 |
| Rule, run, or Demand period not found | 404 | ERR-DCA-404 |
| Duplicate code, duplicate rule, aging buckets not configured | 409 | ERR-DCA-409 |
| Unexpected | 500 | ERR-DCA-500 |

## Security

JWT required, ProgramAccess policies, actor from the principal. Responses carry ids and codes only; no customer names or contact data. The worker runs with a fixed system actor and calls the application layer in-process.

## Design Decisions

1. **Pure engine plus bulk load, not per-account queries.** 50,000 accounts per run would otherwise cost 50,000 round trips. Cost: all inputs sit in memory (a few tens of MB).
2. **Sticky assignments.** A monthly re-balance would move accounts between collectors and break follow-ups in the DC Diary (FINNOVA-70). Cost: load can drift. Supervisors correct it by hand (FINNOVA-69) or through rule capacity.
3. **Specificity before load balancing.** A Branch-specific rule must beat a general pool, or branch policy would be ignored.
4. **Poll, not event.** Demand Processing runs in `Finnova.AccountsService`; the worker is in `Finnova.SystemAdminService`. Polling the shared tables avoids a new message contract and leaves Demand Processing untouched. Cost: up to one poll interval of delay.
5. **Idempotency by key, not by "latest run".** The key includes the Demand revision ids, so a corrected Demand revision gets a fresh run.
6. **Release only on a fully completed Demand source.** A `PartiallyFailed` run lacks rows for failed accounts, and releasing on a missing row would drop assignments of accounts that are still overdue.
7. **Overdue days from the Demand Run Date, behind a port.** Confirmed by the product owner (Assumption A2). The port keeps the engine and tests unchanged when the schedule source arrives.

## Region

Region comes from the Location Master tree, not a new master. `ILocationRegionPort` loads the tree once per run and maps each Branch to its Region ancestor at `RegionLevel` (pure function `LocationRegionMap`). The engine only sees `RegionId` on the account and on the rule. See task 14.

## Additional Changes Needed (not in this spec)

- `aging-bucket-parameter-master` (new spec, prerequisite).
- FINNOVA-69 (manual reassignment) now has its own spec, `debt-collector-dues-reassignment`. It writes `Manual` assignments and `ManualReassigned` history through these tables, and adds `CategoryOverride` on assignments and `TransferId`, `EffectiveDate`, `OverdueAmount` on history.
- Role Center mapping for the new programs, if non-admin users need access.
- The authoritative overdue-days source (schedule due dates) once confirmed.

## Implementation-Ordered Task List

1. Enums, reason codes, entities
2. Pure `OverdueAgeCalculator`
3. Exceptions
4. Contracts
5. EF configurations, DbContext sets, program seeds, migration
6. Repository interfaces, implementations, DI
7. Options and engine
8. Service slice: guard, rule commands, queries, run handler, mapper, worker, DI
9. Authorization, controller, middleware, gateway, host wiring
10. Backend tests
11. Frontend model, service interface, real, mock, toggle
12. Frontend pages, routes, nav
13. Frontend tests
