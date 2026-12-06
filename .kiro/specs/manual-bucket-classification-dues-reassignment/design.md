# Design Document: Manual Bucket Classification & Dues Reassignment

**Jira:** FINNOVA-69  
**Feature slug:** `manual-bucket-classification-dues-reassignment`  
**Backend repository:** `e:\Finnova\Finnova-API`  
**Frontend repository:** `E:\Finnova\Finnova-UI\Finnova-UI`  
**Backend host:** `Finnova.AccountsService`  
**UI:** React 18, TypeScript, Vite, Material UI

## Overview

FINNOVA-69 adds an authorized Collections Supervisor workflow for manually changing the effective Debt Collector or delinquency category for selected dues from the latest eligible monthly Demand Processing output. The screen follows the supplied screenshot and is titled **`MANUAL BUCKET CLASSIFICATION - VIEW`**.

The feature is an operational overlay over Demand Processing output. It does not update a published Demand Snapshot, Demand Row, Account, Customer, Line of Business, Location/Branch, Debt Collector master, category master, or Delinquent Provision master. Demand Processing remains the owner of the latest monthly Demand Run, Demand Snapshot, Demand Row identity, Demand Month, and Due Amount. FINNOVA-69 owns only the manual operation, immutable selected-row overlay history, and immutable transfer audit records.

The feature has two mutually exclusive modes:

- **Debt Collector Reassigned:** changes the effective Debt Collector for each selected due and preserves the effective category.
- **Category Reassigned:** changes the effective category for each selected due and preserves the effective Debt Collector.

A supervisor can select all eligible dues belonging to a contract or select individual canonical `Due Sl No` rows. The API always re-queries and validates the selection against the latest eligible monthly Demand Run, the requested LOB/Location/source collector scope, the caller's authorization scope, current effective overlay state, source concurrency token, and row locks. UI rows are hints for selection only and are never authoritative for Save.

### Design goals

- Keep Demand Processing and existing master data authoritative.
- Apply one Save atomically to all selected dues, with no partial overlays or audit rows.
- Make retries safe through a required idempotency key and normalized request fingerprint.
- Reject stale screens, locked rows, already changed rows, invalid references, invalid scope, and mixed-validity selections deterministically.
- Preserve original Demand values separately from effective manual values.
- Match the screenshot with MUI controls, established DataGrid patterns, and English left-to-right presentation.
- Reuse the existing AccountsService, MediatR, FluentValidation, EF Core SQL Server, JWT policies, ProblemDetails middleware, YARP gateway, shared axios instance, and interface/real/mock/toggle service pattern.

### Non-goals

- Recalculating or rewriting demand, due amounts, arrears, or accounting values.
- Creating a Debt Collector master, category master, contract master, or duplicate due table.
- Changing Delinquent Provision configuration or bucket ownership.
- Modifying the Demand Processing run lifecycle or existing Demand Processing endpoints outside the new effective overlay read contract.
- Adding a reversal or undo workflow. A later approved ticket may add a compensating operation.
- Introducing Redux, Redux Toolkit, RxJS, a second HTTP client, a new backend host, bilingual fields, translation scaffolding, Arabic/non-English data, or RTL support.

## Research findings and compatibility gates

The design is based on repository inspection plus the FINNOVA-69 requirements and supplied screenshot.

### Confirmed platform conventions

- `Finnova.AccountsService` already exposes Demand Processing through `DemandProcessingController` at `api/demand-processing` and registers JWT authentication, MediatR, FluentValidation, `FinnovaDbContext`, SQL Server, demand services, and the Demand Processing worker.
- Demand entities are currently grouped in `Finnova.Models/Domain/Entities/DemandEntities.cs`. `DemandRun`, `DemandSnapshot`, `DemandRow`, and `DemandBatch` are already registered on `FinnovaDbContext`.
- Demand EF configurations are grouped in `Finnova.Repository/Configuration/DemandConfigurations.cs`; decimal financial values use precision `19,2`, and demand lifecycle records use SQL Server rowversion fields.
- `Finnova.Repository.Repositories.DemandRepository` and `IDemandRepository` are the existing demand persistence boundary. The new feature extends this boundary with separate manual-bucket repositories; it does not put overlay writes into Demand Processing calculation code.
- `Finnova.Service.DependencyInjection.AddFinnovaServices` registers MediatR handlers, `ValidationBehavior<,>`, demand adapters, authorization scope resolution, and the demand repository. The new service registrations follow the same composition root.
- `Finnova.AccountsService/Program.cs` configures JWT Bearer authentication and policies such as `DemandOutputRead`, `DemandRun`, `DemandSpool`, and `SystemAdmin`. The feature adds one configured manual-bucket policy rather than creating a new authentication scheme.
- `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs` already maps typed exceptions to RFC 7807-style `ProblemDetails` with `code`, `message`, and `correlationId` extensions. FINNOVA-69 adds typed manual-bucket mappings to this existing middleware.
- `Finnova.ApiGateway/appsettings.json` already contains an Accounts route and a UI-composed alias for Demand Processing: `/api/ua/api/demand-processing/**` is rewritten to the Accounts host. FINNOVA-69 uses the same alias style and preserves the Authorization header.
- The UI shared client is `src/services/api.ts`; it injects `localStorage('finnova_token')`, has a 30-second timeout, and centrally handles 401, 403, 409, timeout, and ProblemDetails notifications.
- The UI Demand Processing feature demonstrates the established interface, real implementation, mock implementation, toggle module, barrel export, model, routed page, React hooks, and MUI rendering conventions.
- The test project already references xUnit, FsCheck.Xunit, Moq, `WebApplicationFactory`, EF Core InMemory, and JWT token tooling.

### Compatibility gates before implementation

1. **Due-level source contract:** the current inspected `DemandRow` model is account-level and does not expose `Prime Account Number`, `Sub Account Number`, `Demand Month`, or `Due Sl No`. Before implementation, identify the existing authoritative Demand due-level projection or extend the Demand-owned read contract without creating a FINNOVA-69 duplicate source table. The manual-bucket adapter must fail closed if the authoritative source cannot provide these values and a source concurrency token.
2. **Debt Collector reference:** identify the authoritative active Debt Collector source and its scope/permission contract. If no Debt Collector master exists, use active `LookupValue` records through the existing lookup reference adapter with a configured module/type pair. The configured fallback is a compatibility gate, not permission to add a Debt Collector table or persist labels.
3. **Category reference:** identify the authoritative Delinquent Provision category resolver. If it does not expose the required active categories, use active `LookupValue` records with a configured module/type pair. The fallback must be confirmed before implementation and must not mutate Lookup Master or Delinquent Provision data.
4. **LOB and Location identity:** confirm that the selected Location maps to the Demand `BranchId`/Location identity and use the existing LOB and Location reference adapters. No parallel branch/location table is introduced.
5. **Due lock state:** confirm how Demand Processing or downstream collection processes expose a row/due lock. The adapter must map that state to `Eligible`, `Locked`, or `AlreadyProcessed` without inferring lock state from UI behavior.
6. **Supervisor policy:** confirm the configured Collections Supervisor role or permission claim and administrator override. The proposed policy name is `ManualBucketReassignment`; the exact role/claim values remain configuration gates. Existing `SystemAdmin` is the administrator override unless the deployment policy explicitly names another configured admin role.
7. **Gateway/UI base path:** the canonical Accounts route is `/api/accounts/manual-bucket-classification/**`; the UI-composed alias is proposed as `/api/ua/api/manual-bucket-classification/**`, rewritten to `/api/manual-bucket-classification/**` on the Accounts host. Confirm the deployed UI base URL before implementation.
8. **Remarks maximum:** requirements propose 1,000 trimmed characters. Keep the limit in feature options so the deployed value can be confirmed without changing the contract shape.

## Architecture

### Reused versus new components

| Concern | Reused platform asset | FINNOVA-69 design use |
| --- | --- | --- |
| Host | `Finnova.AccountsService` | Controller, policies, middleware, MediatR handlers, and manual-bucket writes because the data is Demand-owned operational data. |
| Source Demand | `DemandRun`, `DemandSnapshot`, `DemandRow`, Demand repository and authoritative Demand Processing read contract | Read-only latest-run and due projection adapter. Published Demand data remains immutable. |
| Source masters | Existing LOB, Location/Branch, Account/contract, Customer, Lookup and approved category/collector reference adapters | Canonical validation and display labels. No duplicate master entities. |
| Persistence | `FinnovaDbContext`, `ApplyConfigurationsFromAssembly`, EF Core SQL Server, repository interfaces and scoped DI | New manual operation, overlay, selection, idempotency, and audit tables only. |
| CQRS | MediatR handlers and existing `ValidationBehavior<,>` | Population/references/audit queries and Save command. Controllers do not query EF directly. |
| Validation | FluentValidation assembly scanning and pipeline behavior | Request shape, mode/target, date, remarks, selection and idempotency validation. |
| Authentication | Existing JWT Bearer setup | All endpoints require JWT. Actor identity comes from claims, never from request JSON. |
| Authorization | Existing policy and `IAuthorizationScopeResolver` patterns | New configured manual-bucket policy plus LOB/Location/Debt Collector scope enforcement in handlers. |
| Errors | AccountsService `ExceptionHandlingMiddleware` and `ProblemDetails` response shape | Stable `FINNOVA-69` error codes and status mapping. |
| Gateway | Existing YARP Accounts route and Demand UI alias convention | Canonical Accounts route plus UI alias to the same host. |
| Frontend HTTP | `src/services/api.ts` | Interface/real/mock/toggle feature service using the shared axios instance. |
| Frontend state | React hooks, `AuthContext`, `PermissionsContext`, `ProtectedRoute`, and `useScreenPermissions` where applicable | Form, loading, selection, mode, save, error, and last-good-data state. |
| Frontend controls | MUI form controls, `@mui/x-data-grid`, cards, alerts, dialogs and buttons | Screenshot-aligned page and grid. |
| Tests | xUnit, FsCheck.Xunit, Moq, WebApplicationFactory, Vitest and RTL | Pure rule properties, handler examples, API/security integration, service tests, and page interaction tests. |

### New vertical slice

The slice is organized by existing project boundaries:

```mermaid
flowchart LR
    UI["ManualBucketClassificationPage\nReact hooks + MUI + DataGrid"] --> AXIOS["shared src/services/api.ts\nJWT + centralized errors"]
    AXIOS --> ALIAS["YARP UI alias\n/api/ua/api/manual-bucket-classification"]
    ALIAS --> ACCOUNTS["accounts-cluster\nFinnova.AccountsService"]
    ACCOUNTS --> AUTH["JWT + ManualBucketReassignment policy\nLOB/Location/collector scope"]
    AUTH --> CTRL["ManualBucketClassificationController"]
    CTRL --> MED["MediatR + ValidationBehavior"]
    MED --> HANDLERS["References / Population / Save / Audit handlers"]
    HANDLERS --> SOURCE["IManualBucketDemandSource\nlatest published monthly Demand"]
    HANDLERS --> MASTERS["Canonical LOB, Location, account, collector, category ports"]
    HANDLERS --> REPO["ManualBucket repositories"]
    REPO --> DB[("SQL Server\nmanual operation tables + immutable overlays/audit")]
    SOURCE --> DEMAND[("Demand Processing\nDemandRun/Snapshot/Row source")]
```

### Read flow

1. The UI loads canonical references through the feature service.
2. The supervisor selects LOB, Location, and source Debt Collector.
3. The UI calls the population endpoint with canonical IDs and pagination.
4. The handler resolves the caller's authorized LOB/Location/collector scope before querying rows.
5. The `IManualBucketDemandSource` selects the latest published successful **Monthly** Demand Snapshot for the requested source scope. It orders by business period descending, then deterministic revision/run identifiers.
6. The adapter returns source fields plus the latest valid overlay-derived effective collector/category. Invalid source rows are returned as non-selectable diagnostics or excluded according to the source contract; they are never silently made selectable.
7. The UI displays the population and source metadata. It retains the source row version for each selectable row.

### Save flow

1. The UI sends a required `Idempotency-Key`, optional `X-Correlation-Id`, canonical scope IDs, the resolved snapshot identity/version, one operation mode, one due granularity, selection, one target ID, business date, remarks, and per-row source concurrency/effective-state tokens.
2. The controller extracts the trusted JWT actor and correlation ID and sends a MediatR command.
3. FluentValidation validates request shape before the handler reads or writes the database.
4. The handler resolves the caller scope and canonical references. It re-queries the latest eligible Demand Snapshot and expands or validates the selection from authoritative source rows, not from client-submitted display values.
5. The handler checks each due for source identity, scope, required fields, current effective values, lock state, already-processed state, and concurrency token. Any failure rejects the complete operation.
6. The handler computes a normalized fingerprint. An existing matching idempotency key returns the stored successful response; a conflicting reuse returns `IDEMPOTENCY_KEY_CONFLICT`.
7. The handler creates one `ManualBucketOperation`, one `ManualBucketOverlay` per selected due, one selection record per due, one immutable audit entry per due, and one idempotency record in a single SQL Server transaction.
8. The handler commits and returns effective values, operation metadata, and audit-safe fields. The UI shows the result and refreshes the population.

### Source ownership boundary

`IManualBucketDemandSource` is a read-only port. It may query existing Demand tables directly through a repository projection or call an existing in-process Demand adapter, depending on the confirmed due-level source contract. It must not calculate demand, update Demand rows, or create a parallel due table.

The manual overlay is applied only when FINNOVA-69 or an approved downstream effective-value adapter reads a due. A source response contains both:

- immutable source values: Demand Snapshot/Row identity, Demand Month, Due Amount, source collector/category, contract IDs/numbers, and source version; and
- effective values: the latest collector/category after applying valid committed overlays.

The initial release exposes effective values through FINNOVA-69 population, Save, and audit contracts. Updating unrelated Demand Processing response contracts is a separate approved integration change.

## Requirements coverage map

| Requirement | Design coverage |
| --- | --- |
| R1 Resolve eligible monthly Demand population | Latest-run query, source adapter, canonical reference validation, scope filters, overlay projection, and no-run error in Read flow and Components. |
| R2 Screenshot-aligned screen | Frontend page/component design, exact labels, MUI grid, actions, disabled states, and route/navigation task list. |
| R3 Operation mode and due granularity | Mode/target contracts, `DueSelectionRequest`, contract expansion, Due Sl No validation, and UI selection model. |
| R4 Debt Collector reassignment | Collector-mode invariants, overlay fields, target validation, no-effect handling, and audit mapping. |
| R5 Category reassignment | Category-mode invariants, category resolver/fallback, no-effect handling, and master ownership boundary. |
| R6 Eligibility and scope | Server-side re-query, authorization scope, lock/processed state, source data quality, atomic mixed-selection rejection, and UI row state. |
| R7 Date, remarks, amount, and identifier validation | FluentValidation, `Asia/Kolkata` business date, UTC technical timestamps, authoritative source mapping, and ProblemDetails. |
| R8 Atomicity and idempotency | Single transaction, idempotency record/fingerprint, unique indexes, replay/conflict rules, and rollback behavior. |
| R9 Optimistic concurrency | Source row version/effective-state comparison, EF concurrency tokens on feature records, HTTP 409 contracts, and UI reload behavior. |
| R10 Immutable audit | One audit row per affected due, trusted actor/correlation fields, append-only repository/API, and deterministic history ordering. |
| R11 Backend API contracts | References, population, Save, and audit routes plus request/response records in the Contracts section. |
| R12 Authentication, authorization, scope, gateway | AccountsService policy, claim-derived actor, scope resolver, YARP Accounts route and UI alias, shared axios behavior. |
| R13 Stable errors | Typed exception taxonomy, middleware mappings, field validation details, and centralized UI error behavior. |
| R14 Frontend state/service/interaction | Models, services, page/components, hooks, loading/error/empty states, and route/navigation changes. |
| R15 Source ownership/effective reads | Immutable Demand boundary, overlay precedence, effective/source separation, and no duplicate master model. |
| R16 Complete test coverage | FsCheck properties, xUnit examples, WebApplicationFactory integration, Vitest/RTL interactions, migration/schema checks, and localization checks. |

## Data models

### Enums and value types

The enum names are serialized as strings through the existing ASP.NET Core JSON enum converter.

```text
ManualBucketOperationMode
  DebtCollectorReassigned
  CategoryReassigned

ManualBucketDueGranularity
  AllContractDues
  SelectedDueSlNo

ManualBucketRowState
  Eligible
  Locked
  AlreadyProcessed
  DataQuality

ManualBucketOperationStatus
  Committed

ManualBucketAuditAction
  Committed

ManualBucketTargetKind
  DebtCollector
  Category
```

`IndiaBusinessDate` is represented at the API boundary as an ISO `yyyy-MM-dd` string and internally as `DateOnly`. It is interpreted in `Asia/Kolkata`; it is not converted to a UTC midnight timestamp. Technical `CreatedAtUtc`, `CommittedAtUtc`, `AuditTimestampUtc`, and correlation timestamps are UTC `DateTime` values.

### Source due projection

This is a read model owned by the source adapter, not a new persisted master.

| Field | Rule |
| --- | --- |
| `DemandSnapshotId` | Published Demand Snapshot identity from Demand Processing. |
| `DemandSnapshotVersion` | Published snapshot version. |
| `DemandRowId` | Authoritative Demand Row identity where one row maps to a due, or the source row identity plus a due discriminator where the existing contract has multiple dues. |
| `DueSlNo` | Canonical source due identity. The adapter must use the authoritative field and never generate a replacement. |
| `LineOfBusinessId` | Canonical LOB ID. |
| `LocationId` / `BranchId` | Canonical Location identity used by Demand Processing. |
| `SourceDebtCollectorId` | Collector at the Demand source scope. |
| `EffectiveDebtCollectorId` | Source collector after latest valid collector overlays. |
| `SourceCategoryId` | Category at the immutable source row. |
| `EffectiveCategoryId` | Source category after latest valid category overlays. |
| `PrimeAccountNumber`, `SubAccountNumber` | Canonical contract display identifiers from the account/contract source. They are display and selection values, not replacement master records. |
| `ContractId` | Canonical contract/account identity when available. |
| `DemandYear`, `DemandMonth` | Copied from the authoritative Demand source. |
| `DueAmount` | Copied from the authoritative Demand source with INR `decimal(19,2)` precision. No recalculation or client override. |
| `SourceRowVersion` | Opaque token required by Save. |
| `LockState` | Source-provided lock/eligibility state. |
| `LatestTransferDate` | Effective date of the latest overlay affecting the row, if any. |
| Display labels | Resolved from canonical source adapters and English-only. |

If the current account-level `DemandRow` cannot supply due-level identity, the adapter must bind to the confirmed Demand Processing due-level read contract before implementation. It must not infer Due Sl No from `OrderingKey`, Account ID, array position, or display text.

### `ManualBucketOperation`

One committed Save request. It is the aggregate root for the selected operation.

| Field | Type/rule |
| --- | --- |
| `Id` | Generated `Guid`. |
| `Status` | `Committed`; rejected requests do not create an operation aggregate. |
| `OperationMode` | Exactly one of the two modes. |
| `DueGranularity` | `AllContractDues` or `SelectedDueSlNo`. |
| `LineOfBusinessId`, `LocationId`, `SourceDebtCollectorId` | Canonical scope IDs validated server-side. |
| `DemandSnapshotId`, `DemandSnapshotVersion` | Published source identity selected by the operation. |
| `EffectiveTransferDate` | Required `DateOnly` in India business-date semantics. |
| `SupervisorRemarks` | Trimmed English operational text; max configured length, proposed 1,000. |
| `IdempotencyKey` | Required opaque caller key; stored with a unique feature index. |
| `RequestFingerprint` | Hash of normalized scope, snapshot, mode, granularity, selection, target, date, and remarks. |
| `ActorId` | Trusted JWT subject/name identifier, never request-body data. |
| `CorrelationId` | Request or generated trace identifier. |
| `CreatedAtUtc`, `CommittedAtUtc` | Technical timestamps in UTC. |
| `AffectedRowCount` | Server-computed count. |
| `CommitSequence` | Deterministic sequence used as a tie-breaker in overlay precedence. |
| `Version` | SQL Server rowversion for aggregate concurrency. |

The operation has one-to-many relationships to `ManualBucketOperationSelection`, `ManualBucketOverlay`, and `ManualBucketTransferAuditEntry`. Child records are append-only and are not cascade-deleted.

### `ManualBucketOperationSelection`

A durable copy of the server-validated selection identity and source state used for the operation. It is not a second Demand row.

| Field | Rule |
| --- | --- |
| `Id` | Generated `Guid`. |
| `OperationId` | Required parent. |
| `DemandSnapshotId`, `DemandRowId`, `DueSlNo` | Canonical source identity. |
| `ContractId`, `PrimeAccountNumber`, `SubAccountNumber` | Canonical contract identity/display values captured for audit-safe traceability. |
| `SourceRowVersion` | Exact token validated at Save. |
| `PreviousEffectiveDebtCollectorId` | Current effective value immediately before commit. |
| `PreviousEffectiveCategoryId` | Current effective value immediately before commit. |
| `SelectedBy` | `AllContractDues` or `SelectedDueSlNo`; server-derived. |
| `CreatedAtUtc` | UTC. |

A unique index on `(OperationId, DemandRowId, DueSlNo)` prevents duplicate selections in one operation.

### `ManualBucketOverlay`

An immutable effective-value overlay for one source due. It contains both previous and new values so the read model and audit do not need to reconstruct historical state from mutable masters.

| Field | Rule |
| --- | --- |
| `Id` | Generated `Guid`. |
| `OperationId` | Required parent. |
| `DemandSnapshotId`, `DemandRowId`, `DueSlNo` | Required source identity. No duplicate Demand table or foreign-key copy is created. |
| `OperationMode` | Collector or category mode. |
| `TargetKind` | Matches mode. |
| `PreviousDebtCollectorId` / `NewDebtCollectorId` | Collector mode changes only the collector pair; category mode stores equal previous/new effective collector IDs. |
| `PreviousCategoryId` / `NewCategoryId` | Category mode changes only the category pair; collector mode stores equal previous/new effective category IDs. |
| `EffectiveTransferDate` | India business date. |
| `DemandMonth`, `DueAmount` | Copied from the authoritative row at commit for audit/output; never recalculated. |
| `CommitSequence` | Operation sequence used after effective date in deterministic precedence. |
| `CommittedAtUtc` | UTC. |
| `SourceRowVersion` | Token validated at commit. |

The latest valid effective state is selected by `EffectiveTransferDate DESC`, then `CommitSequence DESC`, then `Id DESC`. Historical overlays remain immutable.

### `ManualBucketIdempotencyRecord`

| Field | Rule |
| --- | --- |
| `Id` | Generated `Guid`. |
| `FeatureName` | Stable value `ManualBucketClassification`. |
| `IdempotencyKey` | Required key. Unique with feature name. |
| `RequestFingerprint` | Normalized request hash. |
| `OperationId` | Committed operation result. |
| `ResponseJson` | Canonical response snapshot used for exact replay. Must not contain bearer tokens or secrets. |
| `CreatedAtUtc` | UTC. |
| `ExpiresAtUtc` | Optional configured retention; expiry must not permit conflicting reuse while the operation remains in retained history. |

Same key plus same fingerprint returns the original response. Same key plus a different fingerprint returns HTTP 409 and writes nothing.

### `ManualBucketTransferAuditEntry`

One immutable audit row per affected due.

| Field | Rule |
| --- | --- |
| `Id` | Generated `Guid`; immutable ordering tie-breaker. |
| `OperationId` | Parent operation. |
| `DemandSnapshotId`, `DemandSnapshotVersion`, `DemandRowId`, `DueSlNo` | Source identity. |
| `ContractId`, `PrimeAccountNumber`, `SubAccountNumber` | Canonical contract identity/display values. |
| `OperationMode` | Collector or category. |
| `PreviousDebtCollectorId`, `NewDebtCollectorId` | Both values, equal for category mode. |
| `PreviousCategoryId`, `NewCategoryId` | Both values, equal for collector mode. |
| `DemandMonth`, `DueAmount` | Authoritative source values. INR precision `19,2`. |
| `EffectiveTransferDate` | India business date. |
| `SupervisorRemarks` | Trimmed English text. |
| `ActorId` | Trusted JWT actor identifier. |
| `CorrelationId` | Request correlation. |
| `IdempotencyKey` | Operation key. |
| `AuditTimestampUtc` | UTC commit timestamp. |
| `CommitSequence` | Deterministic operation ordering. |

No update/delete repository method, HTTP mutation route, cascade delete, or UI edit control is exposed for audit entries.

### Relationships and database constraints

- `ManualBucketOperation` has many selections, overlays, and audit entries.
- Overlay and audit records reference source IDs as immutable external identities. They do not own or duplicate Demand rows, Accounts, Customers, LOBs, Locations, collectors, or categories.
- Unique `(OperationId, DemandRowId, DueSlNo)` on selections and overlays.
- Unique `(FeatureName, IdempotencyKey)` on idempotency records.
- Index `(DemandSnapshotId, DemandRowId, DueSlNo, EffectiveTransferDate, CommitSequence)` for effective-state reads.
- Index `(OperationId, AuditTimestampUtc DESC, Id DESC)` for audit history.
- Indexes on LOB, Location, source collector, contract identifiers, Demand Month, and operation status for population/audit filters.
- SQL Server `rowversion` on operation and any mutable source projection record that is updated during Save. Source Demand rowversion is read and compared but not modified by this feature.
- Foreign-key delete behavior is `Restrict` for feature children and source references. Retention is policy-driven; no feature purge endpoint is created.
- All INR values use `decimal(19,2)`.

## Operation semantics

### Mode and target invariants

The client sends one target field according to the mode:

| Mode | Required target | Forbidden target | Preserved value |
| --- | --- | --- | --- |
| `DebtCollectorReassigned` | `targetDebtCollectorId` | `targetCategoryId` | Each selected row's effective category. |
| `CategoryReassigned` | `targetCategoryId` | `targetDebtCollectorId` | Each selected row's effective Debt Collector. |

The server rejects both targets with `OPERATION_TARGET_MISMATCH` and neither target with `OPERATION_TARGET_REQUIRED`. A target must resolve to one active canonical reference allowed by the caller's scope. Display labels are never accepted as identifiers.

### Selection semantics

- `AllContractDues` contains one or more canonical contract keys. The server resolves every eligible due belonging to the requested contract within the resolved published Demand Snapshot and selected LOB/Location/source collector scope.
- `SelectedDueSlNo` contains canonical `(DemandRowId, DueSlNo)` identities and the source token/effective state read by the UI. The server re-queries those identities and rejects any due absent from the selected snapshot, selected contract, or caller scope.
- A contract-level operation does not select rows outside the contract even if the same account or due number appears elsewhere.
- A selection that contains any locked, already processed, malformed, out-of-scope, stale, missing, or changed row rejects the complete operation. Valid rows are not partially committed.
- The affected-row count is computed after server expansion and is returned before Save only as a UI preview; the committed count comes from the transaction.

### Effective values and grid fields

Population rows carry immutable source values, current effective values, canonical labels, and status. The UI grid maps them as follows:

- **Prime Account Number:** canonical contract primary identifier.
- **Sub Account Number:** canonical contract/sub-account identifier.
- **Demand Month:** authoritative source Demand Month.
- **Due Amount:** authoritative source amount in INR; UI does not recalculate it.
- **From Category:** current effective category before a new operation is committed.
- **To Category:** selected target category in `CategoryReassigned`; a neutral `—`/empty display in `DebtCollectorReassigned` because that mode does not change category.
- **Current Category:** currently committed effective category. It does not preview unsaved client values; after Save, refresh shows the new effective category.
- **Transfer Date:** latest committed overlay's effective date, or empty when no overlay exists.

The row also carries effective/source collector IDs and labels for the target collector workflow, even though the required screenshot column list does not include a collector column. The target collector selector is displayed above the grid when collector mode is selected.

### No-effect and already-processed behavior

- If every selected row already has the requested target as its effective value for the selected dimension, the handler returns `NO_EFFECTIVE_CHANGE` and writes no operation, overlay, selection, idempotency, or audit record.
- If an individual row already has the same committed manual decision but the request is not an identical idempotent replay, the handler returns `ROW_ALREADY_PROCESSED`. The default policy is atomic rejection for the complete selection.
- A prior overlay with a different target is historical and remains immutable. A new target can be applied only if the current effective state and source version match the Save request and the downstream lock policy permits a new decision.

## API contracts

All routes are authenticated and authorized. The controller is proposed as:

```text
[ApiController]
[Route("api/manual-bucket-classification")]
ManualBucketClassificationController
```

### `GET /api/manual-bucket-classification/references`

Returns active canonical values filtered to the caller's scope.

Query parameters:

```text
lineOfBusinessId?: Guid
locationId?: Guid
```

Response:

```text
ManualBucketReferencesResponse
  lineOfBusinesses: CanonicalOption[]
  locations: CanonicalOption[]
  debtCollectors: CanonicalOption[]
  categories: CanonicalOption[]
  correlationId: string

CanonicalOption
  id: Guid
  code: string
  label: string
  isActive: bool
```

The endpoint uses the authoritative collector/category adapters. If the compatibility gate selects Lookup Value fallback, the response still returns canonical Lookup Value IDs and English `Value` labels; it does not expose Lookup implementation details to the UI.

### `GET /api/manual-bucket-classification/population`

Query parameters:

```text
lineOfBusinessId: Guid
locationId: Guid
sourceDebtCollectorId: Guid
page: int = 1
pageSize: int = 20
```

Response:

```text
ManualBucketPopulationResponse
  source: ManualBucketSourceMetadata
  rows: PaginatedResponse<ManualBucketPopulationRowResponse>
  correlationId: string

ManualBucketSourceMetadata
  demandRunId: Guid
  demandRunRevision: int
  demandSnapshotId: Guid
  demandSnapshotVersion: string
  demandMonth: string       // yyyy-MM
  lineOfBusiness: CanonicalOption
  location: CanonicalOption
  sourceDebtCollector: CanonicalOption

ManualBucketPopulationRowResponse
  demandRowId: Guid
  dueSlNo: string
  contractId: Guid?
  primeAccountNumber: string
  subAccountNumber: string
  lineOfBusinessId: Guid
  locationId: Guid
  sourceDebtCollectorId: Guid
  sourceDebtCollector: CanonicalOption
  effectiveDebtCollectorId: Guid
  effectiveDebtCollector: CanonicalOption
  sourceCategoryId: Guid
  sourceCategory: CanonicalOption
  effectiveCategoryId: Guid
  effectiveCategory: CanonicalOption
  demandMonth: string       // yyyy-MM
  dueAmount: decimal
  transferDate: string?      // yyyy-MM-dd
  rowState: Eligible | Locked | AlreadyProcessed | DataQuality
  rowStateCode: string?
  sourceRowVersion: string?
  isSelectable: bool
```

The query resolves the latest eligible published **Monthly** Demand run for the requested scope. It does not accept a client-supplied snapshot ID as a substitute for latest-run resolution. The selected snapshot ID returned by this query is required in Save and is checked again against current eligibility.

If no eligible run exists, the endpoint returns `404` or the platform's configured business-empty status with `NO_ELIGIBLE_DEMAND_RUN`; the implementation must use one stable status consistently across UI and tests. The requirements prefer a stable business code without server-failure semantics.

### `POST /api/manual-bucket-classification/operations`

Required header:

```text
Idempotency-Key: <opaque key>
```

Optional header:

```text
X-Correlation-Id: <caller correlation ID>
```

Request record:

```text
ApplyManualBucketOperationRequest
  lineOfBusinessId: Guid
  locationId: Guid
  sourceDebtCollectorId: Guid
  demandSnapshotId: Guid
  demandSnapshotVersion: string
  operationMode: DebtCollectorReassigned | CategoryReassigned
  dueGranularity: AllContractDues | SelectedDueSlNo
  contracts: IReadOnlyList<ManualBucketContractSelection>
  selectedDues: IReadOnlyList<ManualBucketDueSelection>
  targetDebtCollectorId: Guid?
  targetCategoryId: Guid?
  effectiveTransferDate: string       // yyyy-MM-dd
  supervisorRemarks: string

ManualBucketContractSelection
  contractId: Guid?
  primeAccountNumber: string
  subAccountNumber: string

ManualBucketDueSelection
  demandRowId: Guid
  dueSlNo: string
  sourceRowVersion: string
  currentEffectiveDebtCollectorId: Guid
  currentEffectiveCategoryId: Guid
```

Rules:

- `contracts` is required and non-empty for `AllContractDues`; `selectedDues` must be empty.
- `selectedDues` is required and non-empty for `SelectedDueSlNo`; `contracts` must be empty unless the source contract requires contract context for validation.
- Exactly one target is allowed according to mode.
- Actor, current Demand values, snapshot selection, Due Amount, Demand Month, source category/collector, and audit timestamp are server-derived or compared values. They are not trusted from the body.
- The request body contains no actor ID, bearer token, target display label, due amount, or authoritative demand total.

Response `201 Created` or `200 OK` for an idempotent replay:

```text
ManualBucketOperationResponse
  operationId: Guid
  operationMode: string
  dueGranularity: string
  demandRunId: Guid
  demandRunRevision: int
  demandSnapshotId: Guid
  demandSnapshotVersion: string
  affectedRowCount: int
  effectiveTransferDate: string
  effectiveRows: IReadOnlyList<ManualBucketEffectiveRowResponse>
  committedAtUtc: DateTime
  correlationId: string

ManualBucketEffectiveRowResponse
  demandRowId: Guid
  dueSlNo: string
  primeAccountNumber: string
  subAccountNumber: string
  demandMonth: string
  dueAmount: decimal
  effectiveDebtCollectorId: Guid
  effectiveDebtCollector: CanonicalOption
  effectiveCategoryId: Guid
  effectiveCategory: CanonicalOption
  transferDate: string
```

The response does not include credentials, tokens, unnecessary customer personal data, or source values not needed to show the result.

### `GET /api/manual-bucket-classification/operations/{operationId}/audit`

Returns immutable entries ordered by `AuditTimestampUtc DESC`, then `Id DESC`, with page/pageSize bounds.

### `GET /api/manual-bucket-classification/audit`

Optional filters:

```text
operationId?: Guid
 demandRowId?: Guid
 dueSlNo?: string
 page: int = 1
 pageSize: int = 20
```

The query requires the caller's feature policy and scope. It must not disclose whether an inaccessible row or operation exists.

## Components and interfaces

### Backend project files and responsibilities

The implementation follows the current project layout. Exact namespaces may follow the repository's namespace conventions, but the later task phase must create or modify the explicit files listed at the end of this document.

#### Models

- `Finnova.Models/Domain/Entities/ManualBucketEntities.cs`: operation, selection, overlay, idempotency, and immutable audit entities.
- `Finnova.Models/Domain/Enums/ManualBucketEnums.cs`: mode, granularity, row state, operation state, audit action, and target-kind enums.
- `Finnova.Models/Domain/Exceptions/ManualBucketExceptions.cs`: typed exceptions with stable error codes and safe English messages.
- `Finnova.Models/Contracts/ManualBucket/ManualBucketContracts.cs`: request/response records, canonical option records, population records, audit records, and source projection contracts.

#### Repository

- `Finnova.Repository/Configuration/ManualBucketConfiguration.cs`: SQL Server table names, string enum conversions, decimal precision, rowversion, indexes, restricted delete behavior, and append-only audit constraints.
- `Finnova.Repository/Interfaces/IManualBucketRepository.cs`: read/write operation, overlay, idempotency, selection, and audit methods. It must not expose audit update/delete methods.
- `Finnova.Repository/Repositories/ManualBucketRepository.cs`: EF queries, effective overlay projection helpers, transaction access, idempotency lookup, and deterministic audit ordering.
- `Finnova.Repository/Interfaces/IManualBucketDemandSource.cs` or the service-layer port equivalent: read-only latest Demand/due source contract. Keep the port in the layer that owns existing Demand adapters; do not duplicate source entities.
- `Finnova.Repository/Repositories/ManualBucketDemandSource.cs` or an AccountsService adapter: bind the port to the confirmed Demand Processing due-level projection and existing `IDemandRepository`/DbContext query path.
- `Finnova.Repository/Context/FinnovaDbContext.cs`: add only new feature-owned `DbSet`s.
- `Finnova.Repository/DependencyInjection.cs`: register feature repositories and the confirmed source/reference adapters.

#### Service

- `Finnova.Service/ManualBucket/Commands/ApplyManualBucketOperationCommand.cs`: Save command and handler; owns re-query, validation orchestration, transaction, idempotency, overlay creation, and result mapping.
- `Finnova.Service/ManualBucket/Queries/ManualBucketQueries.cs`: references, population, and audit queries/handlers.
- `Finnova.Service/ManualBucket/Validators/ManualBucketValidators.cs`: request shape, mode/target, date, remarks, pagination, selection, and idempotency header validation.
- `Finnova.Service/ManualBucket/Mappers/ManualBucketMappers.cs`: source-to-response and operation-to-response mapping. It must keep source and effective values separate.
- `Finnova.Service/ManualBucket/Ports/ManualBucketPorts.cs`: source due, collector, category, canonical reference, scope, and clock interfaces where an existing port cannot be reused.
- `Finnova.Service/ManualBucket/Rules/ManualBucketRules.cs`: pure mode/target validation, contract expansion, selected-due uniqueness, overlay precedence, request normalization/fingerprint, business-date parsing, remarks normalization, and source/effective projection.
- `Finnova.Service/ManualBucket/Configuration/ManualBucketOptions.cs`: policy name, admin roles, collector/category Lookup fallback module/type, maximum remarks, maximum page size, and `Asia/Kolkata` business timezone.
- `Finnova.Service/DependencyInjection.cs`: register the new handlers, repositories, options, adapters, and pure-rule dependencies without adding a new service host.

#### Host and gateway

- `Finnova.AccountsService/Controllers/ManualBucketClassificationController.cs`: authenticated endpoints; extracts actor/correlation and dispatches MediatR only.
- `Finnova.AccountsService/Program.cs`: register `ManualBucketReassignment` policy, service module registrations, options, and any source adapter required by the compatibility gate.
- `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs`: add typed manual-bucket exception mappings and preserve the existing safe fallback.
- `Finnova.ApiGateway/appsettings.json`: add canonical Accounts route only if the existing `accounts-route` catch-all does not already forward it, plus UI alias root/catch-all routes for `/api/ua/api/manual-bucket-classification`.
- `Finnova.ApiGateway/appsettings.Development.json`: mirror route/cluster configuration if development overrides routes or destination settings.

### Backend interfaces

```text
IManualBucketDemandSource
  GetLatestEligiblePopulationAsync(scope, principal, page, pageSize, ct)
  ResolveContractsAsync(snapshot, scope, contracts, ct)
  ResolveSelectedDuesAsync(snapshot, scope, selectedDues, ct)
  GetCurrentEffectiveStateAsync(dueKeys, ct)

IManualBucketReferenceSource
  GetLineOfBusinessesAsync(principal, ct)
  GetLocationsAsync(lineOfBusinessId, principal, ct)
  GetDebtCollectorsAsync(scope, principal, ct)
  GetCategoriesAsync(scope, principal, ct)
  ResolveDebtCollectorAsync(id, scope, ct)
  ResolveCategoryAsync(id, scope, ct)

IManualBucketRepository
  FindIdempotencyAsync(feature, key, ct)
  GetLatestOverlaysAsync(dueKeys, ct)
  GetOperationAsync(id, scope, ct)
  SearchAuditAsync(filter, scope, page, pageSize, ct)
  AddOperationAsync(operation, ct)
  AddSelectionsAsync(selections, ct)
  AddOverlaysAsync(overlays, ct)
  AddAuditEntriesAsync(entries, ct)
  AddIdempotencyAsync(record, ct)
  SaveAsync(ct)
  BeginTransactionAsync(ct)
```

The source port may have different method names after the due-level compatibility gate, but it must expose the same server-side behavior and never accept UI labels as keys.

## Error Handling

This section defines validation, error handling, and ProblemDetails behavior.

### Stable error codes

| Code | HTTP status | Meaning |
| --- | ---: | --- |
| `NO_ELIGIBLE_DEMAND_RUN` | 404 or configured business-empty status | No published successful monthly Demand Snapshot exists for the normalized scope. |
| `CANONICAL_REFERENCE_INVALID` | 400 | LOB, Location, source collector, row, contract, or identifier cannot be resolved canonically. |
| `OPERATION_TARGET_REQUIRED` | 400 | Required target for the selected mode is missing. |
| `OPERATION_TARGET_MISMATCH` | 400 | Both target dimensions were supplied or the target does not match the mode. |
| `TARGET_DEBT_COLLECTOR_INVALID` | 400 | Target collector is unknown, inactive, or outside permitted scope. |
| `TARGET_CATEGORY_INVALID` | 400 | Target category is unknown, inactive, or not allowed by the category source. |
| `DUE_NOT_IN_SCOPE` | 400 or 404 | Due is not in the resolved snapshot, contract, selected scope, or caller scope. |
| `ROW_LOCKED` | 409 | Source/downstream process currently locks the due. |
| `ROW_ALREADY_PROCESSED` | 409 | A different request already committed the same effective decision for the due. |
| `NO_EFFECTIVE_CHANGE` | 409 | Every selected due already has the requested target effective. No write occurs. |
| `EFFECTIVE_DATE_INVALID` | 400 | Date is missing, malformed, or not a valid India business date. |
| `SUPERVISOR_REMARKS_REQUIRED` | 400 | Remarks are empty after trimming. |
| `SUPERVISOR_REMARKS_TOO_LONG` | 400 | Trimmed remarks exceed configured maximum. |
| `SOURCE_ROW_MISMATCH` | 409 | Client source identity, Demand Month, Due Amount, or effective source state differs from the authoritative row. |
| `IDEMPOTENCY_KEY_REQUIRED` | 400 | Save did not include `Idempotency-Key`. |
| `IDEMPOTENCY_KEY_CONFLICT` | 409 | Same idempotency key was reused for a different normalized request. |
| `CONCURRENCY_CONFLICT` | 409 | Source rowversion or feature concurrency value is stale. |
| `SOURCE_STATE_CHANGED` | 409 | Current effective collector/category changed after the population query. |
| `AUDIT_PERSISTENCE_FAILED` | 500 or configured safe persistence status | Audit write failed and the entire transaction was rolled back. |
| `MANUAL_BUCKET_SCOPE_DENIED` | 403 | Caller lacks the requested LOB/Location/collector scope. |
| `MANUAL_BUCKET_NOT_FOUND` | 404 | Accessible operation/audit resource was not found. |
| `MANUAL_BUCKET_DEPENDENCY_UNAVAILABLE` | 503 | Authoritative source or canonical reference dependency is unavailable. |

### Exception mapping

Add typed manual-bucket exception cases to the existing AccountsService middleware. The mapping must use exception types/codes, not message matching. Validation exceptions remain HTTP 400 with field-level errors where the middleware contract supports them. Unknown exceptions return a safe generic ProblemDetails response and never include stack traces, SQL, bearer tokens, secrets, or raw request bodies.

Every ProblemDetails response includes:

```json
{
  "type": "about:blank",
  "title": "STABLE_CODE",
  "status": 409,
  "detail": "English safe detail",
  "code": "STABLE_CODE",
  "message": "English safe detail",
  "correlationId": "trace-or-request-correlation"
}
```

Field validation may additionally include a `errors` extension with field names such as `operationMode`, `targetCategoryId`, `effectiveTransferDate`, and `supervisorRemarks`. Do not return source-row data when the caller lacks scope.

## Security and authorization

### Authentication and policy

- All references, population, Save, and audit routes require JWT Bearer authentication.
- The controller uses `[Authorize(Policy = "ManualBucketReassignment")]` or the confirmed configured equivalent.
- The policy permits the configured Collections Supervisor role/permission and the configured administrator override. The proposed initial assertion is a configured Collections Supervisor permission/role or existing `SystemAdmin`; the exact values are a compatibility gate.
- Missing, malformed, expired, or invalid JWT returns 401 through the existing authentication pipeline.
- Authenticated callers without the feature policy return 403.
- The trusted actor is extracted from `ClaimTypes.NameIdentifier`, `sub`, or the established authenticated-user fallback. Request JSON cannot supply or override actor identity.

### Scope enforcement

`IAuthorizationScopeResolver` remains the base branch/LOB scope mechanism. FINNOVA-69 adds collector scope validation through the confirmed source/reference adapter:

1. Resolve allowed LOB and Location/Branch IDs from claims and configured administrator override.
2. Resolve allowed source Debt Collector IDs from claims, assignment data, or the confirmed scope adapter.
3. Validate requested LOB, Location, source collector, target collector/category, Demand Snapshot, contract, and due identities against that scope.
4. Apply scope predicates in the database query before projecting rows.
5. Return 403 or the configured non-disclosing scope error rather than revealing whether an inaccessible row exists.

Administrator override bypasses scope restriction only where the configured policy permits it; it does not bypass canonical-reference, lock, concurrency, no-effect, target, audit, or source-ownership rules.

### Data protection

- Never persist bearer tokens, passwords, connection strings, raw JWTs, or unnecessary customer personal data.
- Use canonical IDs for joins and selection. Display labels are presentation only.
- Store only safe contract display identifiers required by the screenshot and audit requirements.
- Use parameterized EF queries through repositories.
- Restrict audit and operation reads by caller scope.
- Keep all user-facing labels, errors, categories, mock data, and tests English-only. No bilingual fields, Arabic/non-English values, `dir="rtl"`, or RTL handling are introduced.

## Observability and audit

Every request carries or receives a correlation ID. The controller passes it into the command/query; the middleware returns it in ProblemDetails. Structured logs should include:

- operation ID when available;
- Demand Run/Snapshot ID and version;
- LOB/Location/source collector IDs;
- operation mode and due granularity;
- selected/expanded row count;
- stable outcome/error code;
- trusted actor ID or a safe actor reference;
- correlation ID;
- elapsed duration.

Logs must not include tokens, raw request bodies, full remarks when operational policy treats them as sensitive, or unnecessary personal data. Audit entries, not logs, are the source of truth for transfer history.

A committed Save writes one audit entry per selected due inside the same transaction. Rejected, unauthorized, stale, no-effect, duplicate-conflict, and failed-validation requests write no transfer audit entries. A failed audit write rolls back operation, selections, overlays, and idempotency record.

## Concurrency and idempotency

### Optimistic concurrency

The population response returns an opaque source row token for each selectable due. Save compares:

- source Demand Snapshot ID/version;
- source Demand Row ID and Due Sl No;
- source row token;
- current effective collector/category;
- current source scope and lock state.

Any mismatch returns HTTP 409 with `CONCURRENCY_CONFLICT` or `SOURCE_STATE_CHANGED` and no writes. The UI retains remarks and target choice and shows a reload action rather than silently retrying.

Database uniqueness and rowversion constraints protect the final commit against two concurrent Save requests. A transaction-scoped lock or serializable isolation is used only around the selected due identity/effective-state check; the implementation must avoid locking the entire Demand table.

### Idempotency

The normalized fingerprint contains:

```text
feature name
scope IDs
Demand Snapshot ID/version
operation mode
Due granularity
sorted canonical contract keys or sorted (DemandRowId, DueSlNo, source token) keys
target canonical ID
normalized yyyy-MM-dd effective date
trimmed supervisor remarks
```

Sort selection keys before hashing. Do not include display labels, actor ID, correlation ID, timestamps, or UI row order. Same key plus same fingerprint replays the stored `ManualBucketOperationResponse`. Same key plus different fingerprint returns `IDEMPOTENCY_KEY_CONFLICT`. A unique database index is the final guard.

### Atomicity

One Save transaction includes:

1. idempotency lookup/claim;
2. latest eligible Demand source re-query;
3. contract expansion or selected due resolution;
4. target/reference and source-state validation;
5. operation insert;
6. selection insert;
7. overlay insert;
8. one audit insert per selected due;
9. idempotency response record;
10. commit.

Any failure rolls the transaction back. No partial valid rows are committed from a mixed-validity selection.

## Migration and deployment design

The migration adds only FINNOVA-69-owned tables and indexes. It must not alter Demand source table ownership or create duplicate LOB, Location, Account, Customer, collector, category, or due master tables.

Expected migration command, to be run later by the implementing user and not during this design task:

```powershell
dotnet ef migrations add AddManualBucketClassification --project Finnova.Repository --startup-project Finnova.AccountsService --context FinnovaDbContext
```

The implementation phase must inspect the generated migration for:

- SQL Server rowversion and `decimal(19,2)` mappings;
- unique idempotency and per-operation/per-due indexes;
- restricted delete behavior;
- no unintended changes to Demand Processing tables;
- no seed data containing screenshot examples or non-English values.

Database update is deliberately not part of this design task and must be executed only through the deployment process after review.

## Frontend design

### Route and navigation

- Add `ManualBucketClassification` page import and route in `E:\Finnova\Finnova-UI\Finnova-UI\src\App.tsx`.
- Proposed route: `/collections/manual-bucket-classification`.
- Add an Operations or Collections navigation item in `src/components/Layout.tsx`, using an existing MUI icon and the established `MenuItem`/`MenuGroup` structure.
- Keep the page behind the existing `ProtectedRoute`. Feature authorization remains server-side; the UI may hide or disable navigation using the existing permission context but must not treat that as security.

### Page structure

`ManualBucketClassification.tsx` uses React hooks and MUI:

1. Page heading exactly `MANUAL BUCKET CLASSIFICATION - VIEW`.
2. Card/section titled `Debt Collector Information` with required selectors:
   - `Line of Business`;
   - `Location`;
   - `Debt Collector`.
3. Card/section titled `Transfer Dues Informations` with radio values:
   - `Debt Collector Reassigned`;
   - `Category Reassigned`.
4. Mode-specific target selector:
   - active target Debt Collector when collector mode is selected;
   - active target category when category mode is selected.
5. Due granularity controls for all contract dues versus selected `Due Sl No` rows. The labels are English and match the API enum semantics.
6. Contract/row selection summary with resolved affected row count.
7. Remarks field and `Effective Transfer Date` date input.
8. MUI DataGrid grid with the exact required headers:
   - `Prime Account Number`;
   - `Sub Account Number`;
   - `Demand Month`;
   - `Due Amount`;
   - `From Category`;
   - `To Category`;
   - `Current Category`;
   - `Transfer Date`.
9. Actions: `Save`, `Clear`, and `Cancel`.

### UI state rules

- Initial state has no selected scope, no population, and Save disabled.
- Changing LOB, Location, or source collector clears row selection, target, date, and remarks before loading a new population.
- Population loading disables conflicting scope/selection controls and shows a MUI loading state. The last good population may remain visible with an error alert when a refresh fails, following existing page patterns.
- Empty population with a resolved snapshot shows the Demand Month/source metadata and an English empty-state message; Save remains disabled.
- `Eligible` rows may be selected. `Locked`, `AlreadyProcessed`, and `DataQuality` rows are visible with a status indicator but not selectable.
- Collector mode exposes only the target collector. Category mode exposes only the target category. Switching mode clears the previous target and recalculates preview fields without changing persisted data.
- Save disables the form and grid while in flight. It sends canonical IDs, selected due identities, source versions/effective state, target ID, mode, granularity, date, remarks, and a generated idempotency key through the feature service.
- On success, show operation ID/affected count/effective target/transfer date, then refresh the population so Current Category/effective collector are authoritative.
- On 400, retain form values and show field-level errors. On 401, use the shared axios redirect/notification. On 403, show the centralized permission message and retain unsaved state. On 409, retain remarks/target, show conflict details, and offer Reload. On timeout/503/network failure, show the shared English service-unavailable/timeout behavior and retain form state.
- Clear resets unsaved scope, mode, granularity, selection, target, date, remarks, population, and local errors without calling Save.
- Cancel discards unsaved state and navigates to the configured collection destination without an API mutation.
- All layout remains left-to-right. No RTL attribute, direction switch, translation key, or secondary-language field is added.

### Frontend models and services

Proposed files:

- `src/models/manualBucketClassification.model.ts`: canonical options, mode/granularity unions, source metadata, population rows, request/response, audit records, and paginated types.
- `src/services/interfaces/manualBucketClassification.interface.ts`: service methods `getReferences`, `getPopulation`, `applyOperation`, and `getAudit`.
- `src/services/real/manualBucketClassification.real.ts`: real implementation using only the shared `api` import from `src/services/api.ts`. The base path is `/manual-bucket-classification` because the configured UI base URL already includes `/api/ua/api`.
- `src/services/mock/manualBucketClassification.mock.ts`: in-memory canonical-shaped English fixtures and the same validation/loading/error/result semantics. Fixtures are test data only and are not backend seed data.
- `src/services/manualBucketClassification.service.ts`: `VITE_USE_MOCK_API` toggle.
- `src/services/index.ts`: barrel export.

The real service must not create an axios client or bypass centralized error handling. The mock service must preserve the same interface and return canonical IDs, source versions, row states, and operation results.

### Frontend components and tests

Proposed components:

- `src/components/manualBucket/ManualBucketPopulationGrid.tsx`: MUI DataGrid columns, row selection, disabled row state, loading overlay, and exact labels.
- `src/components/manualBucket/ManualBucketSelectionSummary.tsx`: contract/due selection and affected row count.
- `src/components/manualBucket/ManualBucketTargetSelector.tsx`: mode-specific target control.
- `src/components/manualBucket/ManualBucketConflictAlert.tsx`: conflict/reload presentation if a dedicated component is useful; otherwise keep it in the page.
- `src/pages/ManualBucketClassification.tsx`: screen orchestration and hooks.
- `src/pages/ManualBucketClassification.test.tsx`: RTL page behavior.
- `src/services/manualBucketClassification.service.test.ts`: service toggle/request/error behavior if the repository's service test convention uses a separate file.

Use existing MUI table/grid patterns and avoid Redux or RxJS state. Keep components small enough that the page remains responsible for the Save transaction and the service remains responsible for HTTP/mock behavior.

## Correctness Properties

A property is a behavior that must hold for all valid generated inputs. The prework classified simple CRUD, EF wiring, authentication, gateway routing, and UI rendering as example, integration, edge-case, or smoke tests. The reflection step consolidated overlapping mode, overlay, selection, mapping, and precedence criteria so each property below provides distinct validation value.

Each property is implemented later as one FsCheck.Xunit property test with at least 100 iterations and a comment in the required format:

```text
Feature: manual-bucket-classification-dues-reassignment, Property N: <property text>
```

### Property 1: Mode target exclusivity and preservation

For all generated selected due sets with arbitrary effective collectors and categories, a normalized `DebtCollectorReassigned` operation with one valid target creates a collector change while preserving each due's effective category, and a normalized `CategoryReassigned` operation with one valid target creates a category change while preserving each due's effective collector; any request with both targets or neither target is invalid.

**Validates: Requirements 3.1, 3.2, 3.5, 3.6, 4.2, 4.7, 5.2, 5.6**

### Property 2: Contract expansion selects exactly eligible dues

For all generated Demand snapshots containing eligible and ineligible due rows across multiple contracts, `AllContractDues` expansion selects every eligible due for the requested contract within the requested snapshot/scope, selects no due from another contract, and produces no duplicate `(DemandRowId, DueSlNo)` identity.

**Validates: Requirements 3.3, 3.4, 3.7, 4.4, 6.1, 6.2**

### Property 3: Selected Due Sl No selection is bounded by canonical identity

For all generated source due sets and submitted canonical `(DemandRowId, DueSlNo)` selections, the normalized selection contains only submitted identities that exist in the authoritative source scope, preserves source tokens, and rejects missing, duplicate, or cross-contract identities.

**Validates: Requirements 3.4, 3.7, 6.5, 6.6, 8.7, 16.8**

### Property 4: Overlay projection preserves source values

For all generated source due values and valid collector/category overlays, effective projection returns the original Demand Snapshot identity, Demand Month, Due Amount, contract identity, and source collector/category separately from the effective collector/category; collector mode changes only collector, and category mode changes only category.

**Validates: Requirements 4.1, 4.2, 4.3, 5.1, 5.2, 5.3, 7.7, 11.8, 15.1, 15.2, 15.3**

### Property 5: Overlay precedence is deterministic

For all generated valid overlay histories for one due, the effective state is the overlay with the greatest Effective Transfer Date, then greatest Commit Sequence, then greatest overlay ID; source state remains unchanged, and changing input/history order does not change the selected effective state.

**Validates: Requirements 1.5, 14.4, 15.4**

### Property 6: Normalized idempotency fingerprints are stable

For all valid operation requests, reordering contract keys or selected due identities, changing display-label formatting, or using equivalent casing/whitespace before normalization produces the same fingerprint, while changing scope, snapshot, mode, target, date, remarks, or canonical selection produces a different fingerprint.

**Validates: Requirements 7.8, 8.4, 8.5, 8.6**

### Property 7: Business-date and remarks normalization are safe

For all valid ISO business dates and arbitrary remarks, date normalization preserves the intended `Asia/Kolkata` calendar date without a time-zone shift, trims accepted remarks before persistence, rejects empty/whitespace-only remarks, and rejects values beyond the configured maximum.

**Validates: Requirements 7.2, 7.3, 7.4, 7.5, 7.8, 16.7**

### Property 8: Source-to-audit mapping copies authoritative financial values

For all generated valid source dues, an operation/audit mapping copies the authoritative Demand Month and INR Due Amount exactly, preserves the required previous/new dimension values, and never uses a client-supplied replacement amount or date for source calculations.

**Validates: Requirements 7.6, 7.7, 10.2, 10.3**

### Property 9: Effective-date and source-state comparison rejects stale input

For all generated source row tokens and current effective states, Save validation succeeds only when the submitted token and submitted current effective collector/category equal the authoritative values; any stale token or changed effective dimension returns the corresponding conflict outcome and produces no overlay.

**Validates: Requirements 9.1, 9.2, 9.3, 9.4, 9.6**

## Testing strategy

Testing combines pure property tests, focused unit examples, API/infrastructure integration, and frontend interaction tests. PBT is appropriate only for pure normalization, selection, transformation, precedence, and comparison helpers. It is not used to test SQL Server, YARP, JWT middleware, MUI layout, or external canonical sources.

### Backend property tests

Use `FsCheck.Xunit` in `Finnova.Tests` with a minimum of 100 iterations per property. Each test implements one design property and includes the required feature/property comment. The pure test target should be in a testable rules class with no EF, HTTP, logger, current time, or database dependency.

Required property coverage:

- mode/target exclusivity and preservation;
- contract-to-due expansion;
- selected Due Sl No identity/uniqueness;
- overlay transformation and source preservation;
- overlay precedence;
- normalized fingerprint/idempotency;
- India business-date and remarks normalization;
- authoritative amount/month mapping;
- concurrency token/effective-state comparison.

### Backend xUnit examples and edge cases

Use xUnit facts/theories and mocked or in-memory repositories for:

- latest eligible monthly run selection across periods, revisions, completed/unpublished states, and no-run outcome;
- valid canonical LOB, Location, source collector, target collector, and category resolution;
- Lookup Value fallback when the configured collector/category source is unavailable;
- both-target, no-target, missing date, invalid date, empty remarks, and overlong remarks;
- no-effect operation with zero writes;
- inactive/out-of-scope target;
- locked row, already processed row, malformed source row, missing token, source mismatch, and mixed-validity atomic rejection;
- exact operation/audit fields and one audit row per selected due;
- deterministic audit ordering;
- audit append-only surface;
- immutable source Demand values after Save;
- English-only labels, INR precision, UTC technical timestamps, and `Asia/Kolkata` business dates.

The requirements' October 2026 example is a fixture-only example using canonical test IDs and English display values. It must not seed production or test databases automatically.

### Backend integration tests

Use `WebApplicationFactory<Program>` against `Finnova.AccountsService` or the established host factory. Override persistence with the test provider/fixture as appropriate and mint test JWTs with the existing JWT tooling.

Cover:

- 401 for missing/invalid/expired tokens;
- 403 for missing feature role/permission and out-of-scope LOB/Location/collector;
- configured administrator override still enforcing domain rules;
- references, population, Save, and audit route contracts;
- YARP-compatible route shape and Authorization forwarding;
- latest-run source wiring and due adapter;
- one-transaction commit of operation, selections, overlays, audit, and idempotency record;
- rollback on validation, reference, audit, uniqueness, and concurrency failures;
- same-key same-fingerprint replay and same-key different-fingerprint conflict;
- concurrent Save conflict with at most one conflicting commit;
- no update/delete audit route;
- no changes to Demand Snapshot/Row or source masters;
- ProblemDetails code/status/correlation extensions with no internal details.

### Frontend Vitest and React Testing Library

Use the repository's Vitest/jsdom setup and test the page and services with the existing providers or minimal test wrappers.

Cover:

- exact title, section labels, radio labels, grid columns, and Save/Clear/Cancel buttons;
- canonical reference loading and dependent Location/collector/category options;
- latest monthly population loading, metadata, empty state, and row pagination;
- disabled locked/already processed/data-quality rows;
- contract/all-dues and individual Due Sl No selection, affected count, and scope-reset behavior;
- mode switch target selector and request mapping;
- Save request includes canonical IDs, snapshot identity/version, source tokens, mode, granularity, target, date, remarks, and idempotency key;
- successful Save result and refresh;
- Clear resets without Save; Cancel navigates without mutation;
- 400 field validation, 401 redirect/notification, 403 permission message, 409 conflict/reload, timeout, network, and 503 behavior;
- real/mock toggle uses the same interface and preserves loading/error/success semantics;
- no Redux, RxJS, ad-hoc axios, non-English fixture data, or RTL behavior.

### Migration/schema checks

The implementation phase must inspect the generated SQL Server migration and run targeted schema/integration checks. This design task does not run the migration, build, or tests.

## Implementation-ordered task list

This is the dependency-ordered file plan for the later copy-paste tasks. It is intentionally a file inventory and design sequence, not the implementation itself. The later `tasks.md` must provide complete CREATE/MODIFY snippets for these paths. No task in this design changes source files now.

### 1. Backend domain enums and entities

1. **CREATE** `Finnova.Models/Domain/Enums/ManualBucketEnums.cs` — operation mode, due granularity, row state, operation status, target kind, and audit action enums.
2. **CREATE** `Finnova.Models/Domain/Entities/ManualBucketEntities.cs` — operation aggregate, selection, overlay, idempotency record, and immutable audit entry.
3. **CREATE** `Finnova.Models/Contracts/ManualBucket/ManualBucketContracts.cs` — source projection, canonical options, request/response, population, effective-row, and audit records.
4. **CREATE** `Finnova.Models/Domain/Exceptions/ManualBucketExceptions.cs` — typed exceptions and stable error codes.

### 2. Backend pure rules and configuration

5. **CREATE** `Finnova.Service/ManualBucket/Configuration/ManualBucketOptions.cs` — policy, timezone, remarks, page-size, and Lookup fallback settings.
6. **CREATE** `Finnova.Service/ManualBucket/Rules/ManualBucketRules.cs` — mode/target rules, selection expansion, normalization, fingerprint, overlay precedence, source mapping, and concurrency comparison.
7. **CREATE** `Finnova.Service/ManualBucket/Ports/ManualBucketPorts.cs` — demand source, canonical reference, collector/category, and clock contracts not already provided by the platform.

### 3. Backend persistence and source adapters

8. **CREATE** `Finnova.Repository/Configuration/ManualBucketConfiguration.cs` — SQL Server table mappings, precision, rowversion, indexes, and restricted deletes.
9. **CREATE** `Finnova.Repository/Interfaces/IManualBucketRepository.cs` — feature repository contract with no audit update/delete methods.
10. **CREATE** `Finnova.Repository/Repositories/ManualBucketRepository.cs` — EF implementation and transaction-aware queries.
11. **CREATE** or **MODIFY** the confirmed source adapter file — bind `IManualBucketDemandSource` to the authoritative Demand due-level contract. The exact path is a compatibility gate; no duplicate Demand table is permitted.
12. **CREATE** or **MODIFY** the confirmed canonical reference adapter file — bind LOB, Location, Debt Collector, and category references, including configured Lookup Value fallback only when confirmed.
13. **MODIFY** `Finnova.Repository/Context/FinnovaDbContext.cs` — add only manual-bucket-owned `DbSet`s.
14. **MODIFY** `Finnova.Repository/DependencyInjection.cs` — register the feature repository and confirmed source/reference adapters.

### 4. Backend application CQRS slice

15. **CREATE** `Finnova.Service/ManualBucket/Validators/ManualBucketValidators.cs` — FluentValidation validators for all request/query records.
16. **CREATE** `Finnova.Service/ManualBucket/Mappers/ManualBucketMappers.cs` — source/effective/operation/audit mapping.
17. **CREATE** `Finnova.Service/ManualBucket/Commands/ApplyManualBucketOperationCommand.cs` — Save handler, server-side re-query, atomic transaction, idempotency, concurrency, overlay, and audit orchestration.
18. **CREATE** `Finnova.Service/ManualBucket/Queries/ManualBucketQueries.cs` — references, population, and audit handlers.
19. **MODIFY** `Finnova.Service/DependencyInjection.cs` — register Manual Bucket handlers, validators, options, ports, and adapters in the existing AccountsService graph.

### 5. Backend host, middleware, and gateway

20. **CREATE** `Finnova.AccountsService/Controllers/ManualBucketClassificationController.cs` — authenticated references, population, Save, and audit endpoints.
21. **MODIFY** `Finnova.AccountsService/Program.cs` — bind options, add the configured manual-bucket policy, and register any host-specific source dependencies. Do not create a new host.
22. **MODIFY** `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs` — map typed manual-bucket exceptions to stable ProblemDetails status/code responses.
23. **MODIFY** `Finnova.ApiGateway/appsettings.json` — add the Accounts canonical route if required and the `/api/ua/api/manual-bucket-classification` root/catch-all alias with the existing path transforms.
24. **MODIFY** `Finnova.ApiGateway/appsettings.Development.json` — keep development route/destination settings consistent where applicable.
25. **MIGRATION COMMAND** later run by the implementer: `dotnet ef migrations add AddManualBucketClassification --project Finnova.Repository --startup-project Finnova.AccountsService --context FinnovaDbContext`. Review the generated migration before any database update.

### 6. Backend tests

26. **CREATE** `Finnova.Tests/Unit/ManualBucketRulesTests.cs` — xUnit examples and FsCheck.Xunit properties 1–9, each with at least 100 iterations and the required property tag.
27. **CREATE** `Finnova.Tests/Unit/ManualBucketOperationHandlerTests.cs` — handler examples for validation, no-effect, mixed-invalid, idempotency, audit, and rollback behavior.
28. **CREATE** `Finnova.Tests/Integration/ManualBucketClassificationApiTests.cs` — WebApplicationFactory auth, policy, scope, route, ProblemDetails, Save, replay, conflict, and audit contract tests.
29. **MODIFY** the established test fixture/factory file if needed — register the AccountsService host, feature database provider, canonical source fakes, and JWT claims without weakening production authorization.

### 7. Frontend models and service boundary

30. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\models\manualBucketClassification.model.ts` — UI enums/unions and API models.
31. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\services\interfaces\manualBucketClassification.interface.ts` — service interface.
32. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\services\real\manualBucketClassification.real.ts` — shared-axios implementation.
33. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\services\mock\manualBucketClassification.mock.ts` — canonical-shaped English-only in-memory implementation.
34. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\services\manualBucketClassification.service.ts` — `VITE_USE_MOCK_API` toggle.
35. **MODIFY** `E:\Finnova\Finnova-UI\Finnova-UI\src\services\index.ts` — export the service and interface.

### 8. Frontend components, page, route, and navigation

36. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\components\manualBucket\ManualBucketPopulationGrid.tsx` — MUI DataGrid and exact screenshot columns.
37. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\components\manualBucket\ManualBucketSelectionSummary.tsx` — selection and affected-count display.
38. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\components\manualBucket\ManualBucketTargetSelector.tsx` — mutually exclusive target control.
39. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ManualBucketClassification.tsx` — page state, service calls, Save/Clear/Cancel, loading, empty, error, and conflict behavior.
40. **MODIFY** `E:\Finnova\Finnova-UI\Finnova-UI\src\App.tsx` — add the protected route `/collections/manual-bucket-classification`.
41. **MODIFY** `E:\Finnova\Finnova-UI\Finnova-UI\src\components\Layout.tsx` — add the Operations/Collections navigation item and active route matching.

### 9. Frontend tests

42. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ManualBucketClassification.test.tsx` — Vitest/RTL render, selection, mode, Save/Clear/Cancel, success, validation, conflict, timeout, permission, and English/no-RTL tests.
43. **CREATE** `E:\Finnova\Finnova-UI\Finnova-UI\src\services\manualBucketClassification.service.test.ts` — mock/real service contract, toggle, request mapping, and centralized error propagation tests, following the repository's existing service-test convention.
