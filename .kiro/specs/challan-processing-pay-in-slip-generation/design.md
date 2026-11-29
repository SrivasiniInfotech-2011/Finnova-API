# Design Document — FINNOVA-66 Challan Processing and Pay-In-Slip Generation

## Overview

The delivered implementation adds a server-authoritative challan slice across `Finnova.Models`, `Finnova.Repository`, `Finnova.Service`, `Finnova.AccountsService`, the gateway, and the React UI. The backend owns challan records, membership snapshots, idempotency, audit, receipt locking, number allocation, and the JVE request adapter. JVE remains the canonical journal owner.

## Reused and new components

### Reused

- `Receipt`, receipt child records, `FinnovaDbContext`, SQL Server EF conventions, `JvPostingSubmissionService`, JWT authentication, YARP, shared UI axios, React hooks, MUI, Vitest, and RTL.
- Existing LOB, Location, Drawee Bank, F&A bank account, and receipt master tables.

### New or extended

- `Challan`, `ChallanReceipt`, `RoutingSnapshot`, `ChallanAuditEntry`, and `ChallanGenerationIdempotency`.
- `ChallanStatus` and `ChallanPostingStatus` enums and typed FINNOVA-66 exceptions.
- Receipt eligibility, receipt lock, lookup, number, company, JVE status, HTML renderer, and serializable generation unit-of-work adapters.
- AccountsService controller and CashierChallan policy.
- React model, service interface, mock/real/toggle modules, generation screen, routes, navigation entry, and rule-set administration screen.

## Requirements coverage map

| Area | Delivered design |
|---|---|
| Listing | `ReceiptEligibilityReader`, `ChallanRules`, `POST /api/challan-processing/list` |
| Selection | UI selection map keyed by server ReceiptId, exclusion state, server-side generation validation |
| Atomic generation | `ChallanGenerationUnitOfWork`, repository persistence, receipt lock adapter, deterministic idempotency fingerprint |
| Routing | `IChallanRoutingResolver`, FINNOVA-65 rule repository, immutable `RoutingSnapshot` |
| JVE | `JveChallanSubmissionAdapter` maps the existing JVE inbox contract and never writes journal tables |
| Print | `PayInSlipRenderer` emits escaped HTML and the controller returns a file response |
| Rule administration | CQRS handlers, typed list/detail/audit/lifecycle contracts, SystemAdmin routes, feature lookup paths |
| UI | `ChallanGeneration`, `ChallanRuleCreation`, `ChallanRuleSetList`, shared axios services, mock toggle, protected routes |

## Data models

`Challan` stores server number, LOB, Branch, Deposit Bank, date, total, status, posting status, JVE identity, actor, timestamps, and row version. `ChallanReceipt` stores the server amount, instrument and customer display snapshots, and one `RoutingSnapshot`. `ChallanGenerationIdempotency` stores operation, key, fingerprint, and challan identity. Audit rows contain safe identifiers and correlation metadata.

`ChallanRuleSet` stores one LOB, one level-five Branch/Location, one Deposit Bank Code, resolved F&A account snapshot, lifecycle, effective dates, version, and active `DraweeBankMappingRow` children. Rule-set audit and idempotency records are persisted separately.

## Contracts and routes

### AccountsService

- `GET /api/challan-processing/lookups/lines-of-business`
- `GET /api/challan-processing/lookups/branches?lineOfBusinessId={id}`
- `GET /api/challan-processing/lookups/deposit-banks?lineOfBusinessId={id}&branchId={id}`
- `POST /api/challan-processing/list`
- `POST /api/challan-processing/generate`
- `GET /api/challan-processing/{challanId}`
- `GET /api/challan-processing/{challanId}/print`

All routes use `CashierChallan`. Gateway aliases under `/api/ua/api/challan-processing/**` rewrite to AccountsService.

### SystemAdminService

- `GET /api/challan-rule-sets`
- `GET /api/challan-rule-sets/{id}`
- `POST /api/challan-rule-sets`
- `PUT /api/challan-rule-sets/{id}`
- `POST /api/challan-rule-sets/{id}/activate`
- `POST /api/challan-rule-sets/{id}/inactivate`
- `GET /api/challan-rule-sets/{id}/audit`
- Feature-owned lookup routes under `/api/challan-rule-sets/lookups/**`

All routes use `SystemAdmin`. Gateway aliases under `/api/ua/api/challan-rule-sets/**` rewrite to SystemAdminService.

## Transaction and error handling

Generation runs the selection recheck, routing resolution, number allocation, receipt lock, challan insert, membership insert, snapshot insert, idempotency insert, and audit insert in one EF transaction. The current adapter uses serializable isolation and the scoped DbContext. JVE submission occurs after commit. JVE failure changes only the persisted challan posting projection and never unlocks receipts.

Rule-set mutations validate all rows before persistence, use a serializable transaction for create, and increment the version on update/lifecycle changes. The repository exposes typed conflict, not-found, validation, configuration, concurrency, and dependency errors. Both host middlewares map those exceptions to ProblemDetails-style responses.

## Security

JWT authentication and host policies protect the API. The browser cannot assign challan numbers, receipt status, totals, actor identity, or routing snapshots. Print output is generated from persisted snapshots and HTML-encoded. Audit details omit bearer tokens and credentials. No canonical journal tables are referenced by the challan feature.

## Frontend design

The UI uses React hooks and MUI only. `challanProcessing.service.ts` and `challanRuleSet.service.ts` select mock or real implementations. The real services use the shared axios instance and feature-owned paths. The generation page keeps selected ReceiptIds outside the current page, calculates a display total from server rows, and calls print by challan ID. The rule-set editor resets dependent fields and keeps Account No read-only. `App.tsx` contains the protected routes and `Layout.tsx` contains the navigation entries.

## Migrations

Two EF migrations were scaffolded:

- `20261126144343_AddChallanRuleSetDepositBankMapping`
- `20261126144421_AddChallanProcessingPayInSlip`

Because the checkout contained other uncommitted Receipt and authorization model changes, the generated migrations and model snapshot include those pending model deltas in addition to challan tables. Review them against the deployment database before applying. This is a concrete migration-review limitation, not a reason to add a parallel database.

## Verification status

- Backend solution build: passed.
- Focused FINNOVA-65/66 tests: 14 passed.
- Frontend build: passed.
- Frontend full suite: 60 files, 307 tests passed.
- Host smoke checks: AccountsService and SystemAdminService `/health` returned 200; unauthenticated direct challan/rule-set calls returned 405/401 as applicable; gateway aliases returned 401 with services on their configured ports; processes were stopped.
- Full backend suite: 768 passed, 10 failed because the environment does not provide the required `FINNOVA_SAMPLE_SQL_CONNECTION` SQL Server instance. The failures are in existing DemandProcessing sample SQL tests, not FINNOVA-65/66 tests.

## Implementation-ordered task list

1. Add typed FINNOVA-65 and FINNOVA-66 domain entities, enums, contracts, and exceptions.
2. Add EF DbSets/configuration and scaffold the two migrations.
3. Add rule-set repositories, CQRS handlers, resolver, reference adapters, and service registration.
4. Add challan repository, serializable unit of work, receipt adapters, renderer, JVE adapter, and service registration.
5. Add host controllers, policies, middleware mappings, and gateway aliases.
6. Add frontend models, services, mock fixtures, pages, routes, and navigation.
7. Run focused/full verification and controlled host/gateway smoke checks.
8. Review migration drift and provide the SQL Server connection required for the ten unrelated full-suite failures before release.
