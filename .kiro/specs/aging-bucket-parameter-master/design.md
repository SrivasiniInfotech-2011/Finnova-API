# Design Document: Aging Bucket Parameter Master (FINNOVA-68)

## Overview

A versioned, global configuration of **day slabs** and **value slabs**. A publish writes a whole new immutable version and flips the Current flag. A pure `AgingBucketSnapshot` classifies `(days, amount)` for consumers such as the Debt Collector auto-assignment engine.

Hosted in `Finnova.SystemAdminService` (route `api/aging-bucket`), reached via the gateway alias `/api/ua/api/aging-bucket/**`.

## Repair (FRS scope)

The FRS (section 5.4.1) defines buckets per Company, LOB, Branch, or LOB and Branch, with one logic for all records. The configuration therefore carries `LineOfBusinessId` and `BranchId` (null = all), versions and the Current flag are per scope, and `AgingBucketResolver` picks the most specific Current scope for an account. Each day slab now has a Description (FRS 5.5). The scope mode is the `AgingBucket:ScopeMode` setting (default `Company`).

Indexes: `(LineOfBusinessId, BranchId, VersionNumber)` unique with no NULL filter (SQL Server treats NULLs as equal, so company-level rows are protected too), and `(LineOfBusinessId, BranchId)` unique where `IsCurrent = 1`.

Endpoints add `GET /api/aging-bucket/current` (every scope) and `GET /api/aging-bucket/settings` (scope mode); the other endpoints take optional `lineOfBusinessId` and `branchId` query parameters, and `PUT` takes them in the body.

## Reused vs New

| Reused | New |
|---|---|
| `FinnovaDbContext`, `ApplyConfigurationsFromAssembly` | Entities `AgingBucketConfig`, `AgingDaySlab`, `AgingValueSlab` |
| MediatR + FluentValidation `ValidationBehavior` | Enums `BucketCategory`, `ValueSeverity` |
| `ProgramAccessCatalog` / `ProgramAccessPolicyNames` | Pure `AgingBucketRules`, `AgingBucketSnapshot` |
| `ExceptionHandlingMiddleware` (typed branch + path code) | `IAgingBucketRepository` |
| Gateway alias pattern (lookup, dcn) | Controller, contracts, mapper |
| UI service pattern (interface, mock, real, toggle) | `AgingBucketMaster` page |

## Requirements Coverage

| Requirement | Where |
|---|---|
| R1 publish, version, concurrency | `PublishAgingBucketCommandHandler`, `AgingBucketRepository.PublishAsync` |
| R2 day slabs | `AgingBucketRules.Validate`, validator |
| R3 value slabs | `AgingBucketRules.Validate` |
| R4 query | `GetCurrent/ListVersions/GetVersion` queries |
| R5 immutability | repository only demotes `IsCurrent`; unique filtered index |
| R6 classification | `AgingBucketSnapshot` |
| R7 authorization | `ProgramAccessCatalog` + controller attributes |
| R8 errors | middleware branch `ERR-AGB-*` |
| R9 UI | `AgingBucketMaster.tsx`, `agingBucketValidation.ts` |
| R10 tests | backend unit/property + Vitest |

## Data Model

```
aging_bucket_configs (Id PK, VersionNumber UNIQUE, IsCurrent [unique filtered where =1],
                      Remarks nvarchar(500) null, CreatedBy nvarchar(100), CreatedAtUtc)
aging_day_slabs      (Id PK, ConfigId FK cascade, Code nvarchar(20), FromDay int, ToDay int,
                      Category int, SortOrder int, UNIQUE(ConfigId, Code))
aging_value_slabs    (Id PK, ConfigId FK cascade, Severity int, FromValue bigint, ToValue bigint null,
                      SortOrder int, UNIQUE(ConfigId, Severity))
```

## Contracts

- `PublishAgingBucketRequest(DaySlabs, ValueSlabs, ExpectedVersion, Remarks)`
- `AgingBucketConfigResponse` with `AgingDaySlabResponse` (adds `Label` like `0-30`, `CategoryDescription`) and `AgingValueSlabResponse`
- `AgingBucketVersionSummary`

Enums travel as strings (`JsonStringEnumConverter` is already on in the host).

## Components

- **AgingBucketRules** (pure, static): returns a list of messages. Used by the FluentValidation validator and by tests.
- **AgingBucketSnapshot** (pure): `From(AgingBucketConfig)`, `Classify(days, amount)`, `DaySlabCodes`. Consumers get it from `IAgingBucketRepository.GetCurrentAsync` and `AgingBucketSnapshot.From`.
- **IAgingBucketRepository**: `GetCurrentAsync`, `GetByVersionAsync`, `ListVersionsAsync`, `PublishAsync(next, expectedCurrentVersion)`.
- **Publish handler**: builds the entity from the validated command and calls `PublishAsync`.

## Error Handling

| Case | HTTP | Code |
|---|---|---|
| Validation failure | 400 | ERR-AGB-400 |
| No configuration / version missing | 404 | ERR-AGB-404 |
| `ExpectedVersion` mismatch or unique index race | 409 | ERR-AGB-409 |
| Unexpected | 500 | ERR-AGB-500 |

## Security

JWT required. `AgingBucketMaster` Query for reads, Modify for publish. Actor id from the principal. No secrets or PII involved.

## Design Decisions

1. **Versioned whole-set publish instead of row CRUD.** Contiguity rules span rows, so row edits would pass through invalid states. A whole set is validated once and history comes for free. Cost: a few more rows stored per save.
2. **Stable `Code` on day slabs.** Allocation rules point at codes, so a new version that keeps a code keeps its rules.
3. **Pure snapshot.** Consumers never touch EF entities, and the classification is easy to property-test.
4. **Category on the day slab.** The ticket groups Category with Days and Value; day slabs are the rows where a category makes sense (delinquent, legal, repossession, written off).

## Implementation-Ordered Task List

1. Enums and entities
2. Exceptions
3. Contracts
4. EF configuration, DbContext sets, migration
5. Repository interface, implementation, DI
6. Pure rules and snapshot
7. Service slice (command, validator, handler, queries, mapper)
8. Authorization catalog, program seeds, controller, middleware, gateway alias
9. Backend tests
10. Frontend model, service interface, real, mock, toggle
11. Frontend validation helper, page, route, nav
12. Frontend tests
