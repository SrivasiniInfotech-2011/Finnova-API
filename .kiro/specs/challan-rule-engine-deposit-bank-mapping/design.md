# Design Document — FINNOVA-65 Challan Rule Engine and Deposit Bank Mapping

## Overview

The delivered FINNOVA-65 slice is a one-set SystemAdmin master. A `ChallanRuleSet` owns one LOB, one level-five Branch/Location, one Deposit Bank Code, a resolved account snapshot, lifecycle, effective dates, version, and active Drawee Bank rows. Runtime consumers use `IChallanRoutingResolver` rather than querying EF tables directly.

## Reused and new components

### Reused

- Existing LOB, Location, DraweeBank, FaBankAccount, `FinnovaDbContext`, JWT/SystemAdmin policy, EF configuration discovery, ProblemDetails middleware, YARP, shared UI axios, MUI, React hooks, Vitest, and RTL.
- FINNOVA-16 `ChallanRule` remains unchanged.

### New or extended

- `ChallanRuleSet`, `DraweeBankMappingRow`, audit and idempotency records, lifecycle enum, and typed exceptions.
- Typed list/detail/create/update/activation/inactivation/audit/lookup/routing contracts.
- Rule repository, audit/idempotency repositories, reference adapters, mapper, resolver, CQRS handlers, controller, middleware mappings, frontend services, list page, and editor wiring.

## Requirements coverage map

| Requirement | Delivered component |
|---|---|
| One-set form and dependent lookups | `ChallanRuleCreation.tsx`, `ChallanRuleSetLookupService`, feature lookup routes |
| Account No resolution | `DepositBankAccountReferenceAdapter`, read-only UI field |
| Key normalization and fallback | `DraweeBankKeyNormalizer`, `ChallanRuleSetResolver` |
| CRUD/lifecycle/audit | CQRS handlers, typed controller routes, repositories |
| Idempotency/version | request fingerprints, version checks, idempotency repository |
| Security | SystemAdmin policy and middleware exception mapping |
| Runtime boundary | `IChallanRoutingResolver`, `ChallanRoutingResolverService`, snapshot contract |

## API and data contracts

SystemAdmin routes are under `/api/challan-rule-sets` and use typed paged responses. Create and update carry the full row list, lifecycle, effective dates, expected version where applicable, and idempotency key. Activation and inactivation use `SetChallanRuleSetActiveRequest`. Lookup routes are feature-owned under `/lookups/` and return active LOB, level-five Location, and active deposit-account projections.

The resolver accepts `ChallanRoutingResolveRequest` and returns `ChallanRoutingSnapshot` containing rule-set ID/version, matched key or `OTHERS`, account identity and snapshot, effective routing fields, UTC resolution time, and correlation ID.

## Persistence and concurrency

EF configuration maps rule sets, rows, audit, and idempotency records to feature tables, with a filtered active-set uniqueness index and child-row indexes. The current delivered create path uses a serializable EF transaction. Application-level scope-wide conflict checks cover active set, concrete key, and `OTHERS`. The database migration must be reviewed before deployment because it was scaffolded while other uncommitted model changes were present.

## Runtime behavior

The resolver rejects inactive sets, uses effective date boundaries, ignores inactive rows, picks a concrete match before `OTHERS`, and fails closed on no candidate. The route adapter returns the snapshot, which FINNOVA-66 stores in challan membership. FINNOVA-65 creates no canonical journal and has no post-posting resolver call.

## Security and errors

All administrative routes require `SystemAdmin`. Middleware maps validation to 400, not-found to 404, conflict to 409, stale version to 412, configuration to 422, and dependency failures to 503 using stable `ERR-CRS-*` codes. Actor identity comes from claims. Account values are used as snapshots and are not editable from the browser.

## Frontend

`challanRuleSet.model.ts` defines all UI contracts. The real implementation uses `/api/challan-rule-sets/**`; the mock implementation contains only India/English fixtures and checks versions for updates/lifecycle. The list page supports search, pagination, navigation, and audit access. The editor resets dependent state, offers local row Add/Edit/Delete, keeps Account No read-only, and preserves the form after errors.

## Verification

- Backend focused FINNOVA-65/66 tests: 14 passed.
- Frontend full suite: 60 files and 307 tests passed.
- Frontend build and backend solution build: passed.
- Direct host and gateway smoke checks: passed for health and unauthenticated route protection.
- The ten full-backend-suite failures are existing SQL sample tests requiring `FINNOVA_SAMPLE_SQL_CONNECTION`; they do not belong to FINNOVA-65.

## Implementation-ordered task list

1. Add rule-set domain entities, lifecycle enum, exceptions, and contracts.
2. Add EF configuration, DbSets, repositories, audit/idempotency storage, and migration.
3. Add reference adapters, normalizer, mapper, resolver, CQRS handlers, and DI.
4. Add SystemAdmin routes, middleware mapping, and gateway alias.
5. Add frontend models, services, toggle, list/editor pages, routes, navigation, and tests.
6. Run focused/full checks and review generated migration drift before deployment.
