# Design Document — Aging Bucket Parameter Master Management

**Jira:** FINNOVA-68  
**Module:** SystemAdmin  
**Master:** Aging Bucket Parameter  
**Scope:** Backend `e:\Finnova\Finnova-API` and frontend `E:\Finnova\Finnova-UI\Finnova-UI`

## Overview

Aging Bucket Parameter Master provides an authorized System Administrator with one transactional screen for maintaining the delinquency classification configuration for a Line of Business (LOB). The screen follows the FINNOVA-68 screenshot: a canonical LOB selector, Active checkbox, classification-category selection, editable Days slabs, editable Value severity slabs, and Save, Clear, and Cancel actions.

The feature stores one aggregate made up of:

- One active or inactive canonical LOB reference.
- One or more canonical classification references.
- An ordered collection of Days slabs containing inclusive `From`, `To`, English `Description`, and decimal `Credit Weightage`.
- Exactly four Value slabs, one each for `Low`, `Medium`, `High`, and `Very High`, containing integer `From`, integer `To`, and English `Description`.

The backend is a vertical slice through the existing ASP.NET Core, MediatR, FluentValidation, repository, EF Core, and SQL Server layers. The aggregate is hosted by the existing `Finnova.SystemAdminService`; it does not create a new host. The frontend is a React 18 + TypeScript + Vite + Material UI page using React hooks, the shared axios instance, and the established interface/real/mock/toggle service pattern. Redux, RxJS, and feature-specific axios clients are out of scope.

Days validation is the feature's pure business-logic seam and is suitable for FsCheck property tests. Persistence, authorization, gateway forwarding, and React rendering use example-based and integration tests because they depend on external state or UI behavior rather than pure transformations.

### Research findings that shape this design

The design research inspected the current local repositories and found:

1. `Finnova.Repository/Context/FinnovaDbContext.cs` already exposes `LineOfBusiness` and `LookupValue` DbSets and applies all EF configurations from the repository assembly.
2. `Finnova.Repository/Configuration/LineOfBusinessConfiguration.cs` maps the canonical `lines_of_business` table and seeds English India-market LOBs. `ILineOfBusinessReferencePort` and `LineOfBusinessReferenceAdapter` already return active LOB identifiers and labels.
3. `Finnova.Repository/Repositories/LookupReferenceAdapter.cs` already resolves active Lookup Value entries by module and lookup type. No duplicate category table is needed.
4. `Finnova.SystemAdminService/Program.cs` already configures JWT Bearer authentication, the `SystemAdmin` policy, repository registration, MediatR, the FluentValidation pipeline, exception middleware, Swagger, and the `Program` testability shim.
5. `Finnova.ApiGateway/appsettings.json` already aliases SystemAdmin masters from the UI's shared `/api/ua/api` prefix to the SystemAdmin cluster. Aging Bucket Parameter follows that route convention.
6. The UI already has `src/services/api.ts` with JWT injection and centralized HTTP error notifications, `lobProgramService` for active LOB references, and `lookupService` for active lookup dropdowns. The new feature adds its own aggregate service but reuses those reference services.
7. `LookupMaster.tsx`, `LocationMaster.tsx`, and existing MUI tests establish the page, loading, navigation, and testing style. `src/App.tsx` and `src/components/Layout.tsx` are the route and Administration-menu integration points.

The findings are based on the local implementation, not FINNOVA-66. No external service or new persistence provider is introduced.

## Reused versus new components

### Reused backend components

| Existing component | Use in FINNOVA-68 |
| --- | --- |
| `Finnova.SystemAdminService` | Host the controller and feature requests on port 5030. |
| JWT Bearer configuration and `SystemAdmin` policy | Protect every administrator endpoint and preserve 401-before-403 behavior. |
| `FinnovaDbContext` and `AddFinnovaRepository` | SQL Server connection, EF transaction, existing canonical tables, and DI composition. |
| `ValidationBehavior<TRequest,TResponse>` | Run FluentValidation before every command/query handler. |
| `ExceptionHandlingMiddleware` | Map feature exceptions and validation failures to RFC 7807 responses with stable feature error codes. |
| `LineOfBusiness` / `ILineOfBusinessReferencePort` | Resolve and validate active canonical LOB references. |
| `LookupValue` / `ILookupReferencePort` | Resolve and validate canonical classification lookup entries. |
| `PaginatedResponse<T>` | Return deterministic administrative list pages. |
| Existing MediatR command/query folder conventions and static response mappers | Shape the feature slice. |
| Existing SQL Server migration workflow | Create the new aggregate and child tables. |

### New backend components

- `AgingBucketParameter`, `AgingBucketDaySlab`, `AgingBucketValueSlab`, and `AgingBucketParameterCategory` entities.
- `AgingBucketValueSeverity` enum with `Low`, `Medium`, `High`, and `VeryHigh` values.
- Aging Bucket request/response records and reference projections.
- A repository interface and implementation for aggregate retrieval, paged administration queries, and transactional replacement of child rows.
- A feature unit-of-work/transaction boundary that commits the aggregate and all children together. It must not use the generic repository's per-entity `SaveChangesAsync` methods for a multi-table save.
- Pure `AgingBucketSlabValidator` logic for Days and Value structural validation.
- Create, update, administrator list, administrator-by-id, and active-consumer query/command handlers plus FluentValidation validators.
- `AgingBucketParameterController` and feature-specific exception/error-code mappings.
- EF configurations, DbSets, indexes, and a migration.
- Backend unit, FsCheck, and `WebApplicationFactory<Program>` integration test fixtures.

### Reused frontend components

- Shared `api` instance from `src/services/api.ts` for every real request.
- Existing `lobProgramService.getLinesOfBusiness()` for active canonical LOB options.
- Existing `lookupService.getDropdown()` for active canonical category options.
- Existing React Router, `ProtectedRoute`, `Layout`, MUI theme, notification provider, and screen-permission hook conventions.
- Existing MUI `DataGrid`/table and dialog patterns where appropriate.
- Existing Vitest + React Testing Library test setup.

### New frontend components

- Aging Bucket model and request types under `src/models`.
- `IAgingBucketParameterService`, real implementation, mock implementation, toggle module, and service/barrel exports.
- `AgingBucketParameter.tsx` page and focused Days/Value slab grid components if keeping the page below the existing component-size convention requires them.
- Feature-local validation and error-detail mapping that preserves unsaved form state.
- Route in `App.tsx`, Administration navigation item in `Layout.tsx`, and Vitest/RTL coverage.

## Architecture

### Layered architecture

```mermaid
flowchart LR
    UI["React Aging Bucket Parameter page\nMUI + hooks"] -->|"shared axios + JWT"| GW["Finnova.ApiGateway\nUI alias /api/ua/api/aging-bucket-parameter"]
    GW -->|"rewrite + Authorization passthrough"| HOST["Finnova.SystemAdminService\nAgingBucketParameterController"]
    HOST -->|"IMediator.Send"| PIPE["MediatR\nValidationBehavior"]
    PIPE --> SVC["Finnova.Service\ncommands, queries, validators, pure rules"]
    SVC --> REPO["Finnova.Repository\naggregate repository + reference ports"]
    REPO --> DB[("SQL Server\naging_bucket_parameter tables\nlines_of_business\nlookup_values")]
    SVC --> CONTRACTS["Finnova.Models\nentities + contracts + enums"]
```

The feature is intentionally a vertical slice. Controllers contain HTTP binding and authorization only. Handlers coordinate validation, canonical-reference resolution, aggregate replacement, mapping, and transactions. The repository contains EF queries and persistence operations. Pure slab rules remain independent of EF so FsCheck can test them without database or network calls.

### Request flows

#### Load the form

1. `AgingBucketParameter.tsx` loads active LOB options through the existing `lobProgramService`.
2. It loads active category options through `lookupService.getDropdown('SystemAdmin', 'AGING_BUCKET_CLASSIFICATION')`.
3. The page renders all six screenshot slots in a fixed English order. The five Jira-approved canonical categories are enabled only when their active canonical lookup code is present. `Cheque Bounce` is displayed as disabled and unavailable unless the confirmed canonical mapping is present.
4. For edit mode, the page calls `GET /aging-bucket-parameter/{id}` and hydrates local state. It does not replace unsaved local state after a failed save.

#### Save the aggregate

```mermaid
sequenceDiagram
    participant UI as Aging Bucket UI
    participant GW as API Gateway
    participant API as AgingBucketParameterController
    participant MED as MediatR + ValidationBehavior
    participant H as Create/Update Handler
    participant REF as LOB + Lookup reference ports
    participant DB as Aging repository + SQL Server

    UI->>GW: POST or PUT complete aggregate
    GW->>API: forward request and Authorization header
    API->>MED: Send(command)
    MED->>MED: FluentValidation request shape
    MED->>H: Handle(command)
    H->>REF: resolve active LOB and canonical category IDs
    H->>H: pure Days/Value validation and normalization
    H->>DB: begin transaction
    H->>DB: replace aggregate and all child rows
    DB-->>H: commit
    H-->>API: normalized response
    API-->>GW: 201 or 200
    GW-->>UI: persisted aggregate
```

The handler validates every rule before beginning mutation. The transaction then replaces the entire child collection in one unit of work. A failure in reference resolution, validation, uniqueness, EF save, or commit leaves the previous persisted aggregate unchanged.

#### Resolve active consumer configuration

Approved consumers call `GET /api/aging-bucket-parameter/active?lineOfBusinessId={id}`. The query filters by the canonical LOB ID, `IsActive = true`, complete valid Days coverage, exactly four severities, and active canonical references. It returns one deterministic configuration according to the confirmed uniqueness rule. It never falls back to an inactive or partial set.

#### Canonical category discrepancy flow

The category lookup scope is `Module = SystemAdmin`, `LookupType = AGING_BUCKET_CLASSIFICATION`. The current approved codes are `Dlinq`, `Legal`, `Repos`, `Wrtoff`, and `Oth`. The UI label mapping is obtained from canonical `LookupValue.Value`; the expected English labels are `Delinquent`, `Legal Action / Court Cases`, `Repossession`, `Written Off`, and `Others`.

`Cheque Bounce` remains a visible screenshot slot but is not silently persisted as free text. Until product confirmation adds a canonical code to the approved category set, the UI renders that slot disabled with an English unavailable message and excludes it from the request. If the canonical lookup is missing for any required Jira category, the page shows a blocking reference-data error and disables Save. If a client submits an unsupported category code, the backend rejects it with a validation ProblemDetails response and does not persist a change. A future confirmation may add `ChequeBounce` to the canonical allow-list and seed it in Lookup Master; that is a controlled contract change, not a client-side exception.

## Data Models

### Aggregate model

`AgingBucketParameter` is the aggregate root. Child rows are owned by the aggregate through `ParameterId`; they are not shared across parameter sets. Category selections are join rows to canonical `LookupValue` rows.

```mermaid
erDiagram
    LINE_OF_BUSINESS ||--o{ AGING_BUCKET_PARAMETER : scopes
    AGING_BUCKET_PARAMETER ||--o{ AGING_BUCKET_PARAMETER_CATEGORY : selects
    LOOKUP_VALUE ||--o{ AGING_BUCKET_PARAMETER_CATEGORY : canonicalizes
    AGING_BUCKET_PARAMETER ||--o{ AGING_BUCKET_DAY_SLAB : contains
    AGING_BUCKET_PARAMETER ||--o{ AGING_BUCKET_VALUE_SLAB : contains

    LINE_OF_BUSINESS {
        uuid Id PK
        string LOB_Name
        bool IsActive
    }
    LOOKUP_VALUE {
        uuid Id PK
        string Module
        string LookupType
        string Code
        string Value
        bool IsActive
    }
    AGING_BUCKET_PARAMETER {
        uuid Id PK
        uuid LineOfBusinessId FK
        bool IsActive
        datetime CreatedAt
        datetime UpdatedAt
    }
    AGING_BUCKET_PARAMETER_CATEGORY {
        uuid ParameterId PK,FK
        uuid LookupValueId PK,FK
    }
    AGING_BUCKET_DAY_SLAB {
        uuid Id PK
        uuid ParameterId FK
        int Sequence
        int FromDay
        int ToDay
        string Description
        decimal CreditWeightage
    }
    AGING_BUCKET_VALUE_SLAB {
        uuid Id PK
        uuid ParameterId FK
        int Sequence
        int Severity
        long FromValue
        long ToValue
        string Description
    }
```

### Entity shape

The future implementation should use these fields and constraints:

```csharp
public sealed class AgingBucketParameter
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LineOfBusinessId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public LineOfBusiness? LineOfBusiness { get; set; }
    public ICollection<AgingBucketParameterCategory> Categories { get; set; } = [];
    public ICollection<AgingBucketDaySlab> DaySlabs { get; set; } = [];
    public ICollection<AgingBucketValueSlab> ValueSlabs { get; set; } = [];
}

public sealed class AgingBucketParameterCategory
{
    public Guid ParameterId { get; set; }
    public Guid LookupValueId { get; set; }
    public AgingBucketParameter? Parameter { get; set; }
    public LookupValue? LookupValue { get; set; }
}

public sealed class AgingBucketDaySlab
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParameterId { get; set; }
    public int Sequence { get; set; }
    public int FromDay { get; set; }
    public int ToDay { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal CreditWeightage { get; set; }
    public AgingBucketParameter? Parameter { get; set; }
}

public sealed class AgingBucketValueSlab
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParameterId { get; set; }
    public int Sequence { get; set; }
    public AgingBucketValueSeverity Severity { get; set; }
    public long FromValue { get; set; }
    public long ToValue { get; set; }
    public string Description { get; set; } = string.Empty;
    public AgingBucketParameter? Parameter { get; set; }
}

public enum AgingBucketValueSeverity
{
    Low = 0,
    Medium = 1,
    High = 2,
    VeryHigh = 3
}
```

`CreditWeightage` uses the requirements assumption of a required non-negative percentage from 0 through 100 with at most two decimal places. `FromDay` and `ToDay` are `int` values from 0 through 999. Value thresholds use `long` to keep integer semantics without floating-point coercion; the final approved maximum and whether negative/open-ended values are allowed remain confirmation items. The frontend uses numeric text inputs and validates the safe integer range before sending.

The aggregate does not duplicate `LineOfBusiness` or category display text. It stores only the canonical IDs and resolves English labels on response. The join row's composite key prevents duplicate category selection for one parameter set.

### Contract model

The request records should be complete replacement contracts:

```csharp
public sealed record AgingBucketDaySlabRequest(
    int FromDay,
    int ToDay,
    string Description,
    decimal CreditWeightage);

public sealed record AgingBucketValueSlabRequest(
    AgingBucketValueSeverity Severity,
    long FromValue,
    long ToValue,
    string Description);

public sealed record AgingBucketParameterRequest(
    Guid LineOfBusinessId,
    bool? IsActive,
    IReadOnlyList<Guid> CategoryLookupValueIds,
    IReadOnlyList<AgingBucketDaySlabRequest> DaySlabs,
    IReadOnlyList<AgingBucketValueSlabRequest> ValueSlabs);
```

The response includes the resolved references and normalized ordered rows:

```csharp
public sealed record AgingBucketCategoryResponse(
    Guid LookupValueId,
    string Code,
    string Label);

public sealed record AgingBucketDaySlabResponse(
    Guid Id,
    int Sequence,
    int FromDay,
    int ToDay,
    string Description,
    decimal CreditWeightage);

public sealed record AgingBucketValueSlabResponse(
    Guid Id,
    int Sequence,
    AgingBucketValueSeverity Severity,
    long FromValue,
    long ToValue,
    string Description);

public sealed record AgingBucketParameterResponse(
    Guid Id,
    Guid LineOfBusinessId,
    string LineOfBusinessName,
    bool IsActive,
    IReadOnlyList<AgingBucketCategoryResponse> Categories,
    IReadOnlyList<AgingBucketDaySlabResponse> DaySlabs,
    IReadOnlyList<AgingBucketValueSlabResponse> ValueSlabs,
    DateTime CreatedAt,
    DateTime UpdatedAt);
```

The final implementation may use the repository's existing record naming conventions, but it must retain the same wire-level fields and avoid language-suffixed display fields.

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system-essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

The property tests target the pure `AgingBucketSlabValidator`/normalization helpers. They must use FsCheck.Xunit with at least 100 iterations per property. HTTP binding, EF persistence, and React behavior are covered by the example and integration tests described below rather than by generated external calls.

### Property 1: Days endpoints stay within the supported domain

For any generated Days slab endpoint, the validator SHALL accept the endpoint exactly when it is an integer in the inclusive range 0 through 999, and SHALL reject values outside that range.

**Validates: Requirements 3.1, 3.7**

### Property 2: Days ranges have a valid direction

For any generated pair of integer Days endpoints, the validator SHALL accept the range only when `FromDay` is less than or equal to `ToDay`, and SHALL reject every pair where `FromDay` is greater than `ToDay`.

**Validates: Requirements 3.2**

### Property 3: Ordered Days rows are contiguous

For any generated ordered collection of otherwise valid Days rows, the validator SHALL accept the collection's structural continuity only when every row after the first has `FromDay = prior ToDay + 1`; a collection with an overlap or a gap SHALL be rejected.

**Validates: Requirements 3.3, 3.5**

### Property 4: Days descriptions satisfy the trimmed English length rule

For any generated Days description, after trimming leading and trailing whitespace, the validator SHALL accept it only when it is non-empty and no longer than 200 characters.

**Validates: Requirements 4.1, 4.2**

### Property 5: Credit Weightage obeys percentage precision

For any generated decimal Credit Weightage, the validator SHALL accept it only when it is between 0 and 100 inclusive and has no more than two decimal places; all negative, greater-than-100, or over-precision values SHALL be rejected.

**Validates: Requirements 4.3, 4.4, 4.5**

### Property 6: Value ranges preserve integer order

For any generated pair of supported integer Value thresholds, the validator SHALL preserve both values without rounding and SHALL accept the row only when `FromValue` is less than or equal to `ToValue` and the values satisfy the confirmed non-negative boundary.

**Validates: Requirements 6.1, 6.3, 6.4, 6.5**

Redundancy reflection removed duplicate tests for the same weightage range, duplicate Days boundary checks, and fixed four-row severity cardinality. The fixed severity set, exact four-row boundary, category allow-list, exact overlap wording, persistence rollback, authorization, and UI interactions remain example or integration cases because their behavior is concrete or depends on external state.

## Components and interfaces

### Backend contracts and reference ports

The feature adds contracts under `Finnova.Models/Contracts/AgingBucketParameters/` and keeps the request/response boundary free of EF navigation properties. The request contains canonical `LineOfBusinessId` and `CategoryLookupValueIds`, never LOB names or category display strings as identifiers. The response contains resolved labels for display and consumer use.

The service layer uses the existing `ILineOfBusinessReferencePort` for active LOB validation and the existing `ILookupReferencePort` for category lookup resolution. Because the existing lookup port resolves one code at a time and the feature needs a set, add a feature-specific adapter method only if the current repository interface cannot efficiently resolve the complete selected ID set. That adapter must query `LookupValue` by ID, active state, module, lookup type, and approved code set; it must not add a new category table.

The feature's repository interface should expose operations equivalent to:

```csharp
public interface IAgingBucketParameterRepository
{
    Task<AgingBucketParameter?> GetAggregateAsync(Guid id, CancellationToken ct);
    Task<(IReadOnlyList<AgingBucketParameter> Items, int Total)> GetPagedAsync(
        Guid? lineOfBusinessId, bool? isActive, int page, int pageSize, CancellationToken ct);
    Task<AgingBucketParameter?> GetActiveCompleteByLineOfBusinessAsync(Guid lineOfBusinessId, CancellationToken ct);
    Task<bool> ExistsForLineOfBusinessAsync(Guid lineOfBusinessId, Guid? excludingId, CancellationToken ct);
    Task AddAggregateAsync(AgingBucketParameter aggregate, CancellationToken ct);
    Task ReplaceAggregateAsync(AgingBucketParameter aggregate, CancellationToken ct);
}
```

`GetAggregateAsync` and query methods use `AsNoTracking()` with `Include`/projection and deterministic child ordering. Mutation methods run through an `IAgingBucketParameterUnitOfWork` or an equivalent feature repository method that opens one EF transaction, removes/replaces children, calls one `SaveChangesAsync`, and commits. The generic `RepositoryBase<T>.AddAsync`/`UpdateAsync` methods must not be composed across five tables because each call saves independently.

### CQRS slice

The implementation-ordered feature slice is:

- `CreateAgingBucketParameterCommand` and validator.
- `UpdateAgingBucketParameterCommand` and validator.
- `GetAgingBucketParametersPagedQuery` and validator.
- `GetAgingBucketParameterByIdQuery`.
- `GetActiveAgingBucketParameterQuery`.
- `AgingBucketParameterMapper` for normalized response projection.
- `AgingBucketSlabValidator` for pure Days and Value rules.
- `AgingBucketParameterReferenceResolver` for LOB/category canonical resolution and label projection.

The create and update handlers follow this order:

1. Validate request shape through `ValidationBehavior`.
2. Apply pure structural validation and normalize descriptions by trimming.
3. Resolve the LOB and category IDs against active canonical sources.
4. Enforce category uniqueness, approved category codes, exact Value severities, and active Days coverage.
5. Check the confirmed uniqueness scope for the LOB.
6. Build a new aggregate graph with deterministic `Sequence` values.
7. Execute the aggregate replacement in one transaction.
8. Map the committed graph to a response using canonical reference labels.

No handler accepts an arbitrary category label, arbitrary severity string, or free-text LOB name as a substitute for an ID.

### API endpoints

All controller routes use `api/aging-bucket-parameter` and `[Authorize(Policy = "SystemAdmin")]` unless a future consumer policy is explicitly approved.

| Method | Endpoint | Purpose | Response |
| --- | --- | --- | --- |
| `GET` | `/api/aging-bucket-parameter?page=1&pageSize=20&lineOfBusinessId=&isActive=` | Paged administrative list with optional canonical LOB and Active filters. | `200 PaginatedResponse<AgingBucketParameterSummaryResponse>` |
| `GET` | `/api/aging-bucket-parameter/{id}` | Retrieve one complete aggregate for edit/query. | `200 AgingBucketParameterResponse`, `404` unknown ID |
| `POST` | `/api/aging-bucket-parameter` | Create a complete parameter set. | `201 AgingBucketParameterResponse` |
| `PUT` | `/api/aging-bucket-parameter/{id}` | Replace the complete parameter set atomically. | `200 AgingBucketParameterResponse`, `404` unknown ID |
| `GET` | `/api/aging-bucket-parameter/active?lineOfBusinessId={id}` | Resolve the active complete consumer configuration. | `200 AgingBucketParameterResponse` or the confirmed stable empty/no-match contract |

The list summary contains `id`, LOB ID/name, Active, category labels/count, Days row count, Value row count, and timestamps. It does not omit the complete detail endpoint. There is no hard-delete endpoint in FINNOVA-68; deactivation is the lifecycle operation.

The UI reference calls remain:

- `GET /api/user/ref/lines-of-business` through the existing UI alias, exposed by `lobProgramService`.
- `GET /api/lookup/dropdown?module=SystemAdmin&type=AGING_BUCKET_CLASSIFICATION` through the existing UI alias, exposed by `lookupService`.

The exact gateway-facing UI paths are `/api/ua/api/user/ref/lines-of-business`, `/api/ua/api/lookup/dropdown`, and `/api/ua/api/aging-bucket-parameter...`; the shared axios base URL already supplies `/api/ua/api` in the current UI environment.

### Database schema and EF configuration

Add these configurations under `Finnova.Repository/Configuration/`:

- `AgingBucketParameterConfiguration`
  - Table `aging_bucket_parameters`.
  - Primary key `Id`.
  - Required `LineOfBusinessId`, `IsActive`, `CreatedAt`, and `UpdatedAt`.
  - Foreign key to `lines_of_business` with `DeleteBehavior.Restrict` so deleting a canonical LOB cannot silently delete configuration.
  - Unique index on `LineOfBusinessId` if the confirmed scope is one parameter set per LOB. If product confirms versioned/effective-dated sets, replace this with the approved scope before implementation.
  - Query index on `{ LineOfBusinessId, IsActive }`.

- `AgingBucketParameterCategoryConfiguration`
  - Table `aging_bucket_parameter_categories`.
  - Composite primary key `{ ParameterId, LookupValueId }`.
  - Restricting foreign keys to the aggregate and `lookup_values`.
  - Index on `LookupValueId`.

- `AgingBucketDaySlabConfiguration`
  - Table `aging_bucket_day_slabs`.
  - Required `Description` max length 200 and `CreditWeightage` `decimal(5,2)`.
  - `FromDay`/`ToDay` stored as `int`.
  - Unique index `{ ParameterId, Sequence }` and query index `{ ParameterId, FromDay }`.
  - Cascade delete from the aggregate only, because child rows have no meaning without the root.

- `AgingBucketValueSlabConfiguration`
  - Table `aging_bucket_value_slabs`.
  - Severity stored as string with max length 20 to match the API's natural enum names, or use the repository's established enum conversion convention consistently.
  - `FromValue`/`ToValue` stored as `bigint`.
  - Description max length 200.
  - Unique index `{ ParameterId, Severity }` and `{ ParameterId, Sequence }`.
  - Cascade delete from the aggregate.

Do not add `LineOfBusiness` or category entities, tables, bilingual columns, or free-text category columns. Existing canonical seed data remains the source of LOB and category identity. Category seed data is a separate confirmation item because the current repository's lookup seed does not establish all FINNOVA-68 category codes.

### Migration commands

After the entity, configuration, DbSet, repository, and service registrations are complete, the implementation task must generate the migration from the repository project using the existing SystemAdmin host:

```powershell
dotnet ef migrations add AddAgingBucketParameterMaster `
  --project Finnova.Repository `
  --startup-project Finnova.SystemAdminService

dotnet ef database update `
  --project Finnova.Repository `
  --startup-project Finnova.SystemAdminService
```

The migration task must be reviewed for the four new tables, foreign keys, indexes, `decimal(5,2)`, `bigint`, and no accidental duplicate reference-table creation. The workflow requires the user to run these commands during implementation; this design phase does not run them.

## Requirements coverage map

| Requirement | Design coverage |
| --- | --- |
| R1 Canonical aggregate and references | Aggregate entities, canonical ports, complete request/response contracts, reference resolver, controller create/update. |
| R2 Categories and Active lifecycle | Composite category join, five-code allow-list, duplicate/empty checks, Active state transition, inactive admin retention and consumer exclusion. |
| R3 Days bounds/continuity | Pure `AgingBucketSlabValidator`, ordered normalization, exact overlap message, gap identification, active 0..999 coverage. |
| R4 Days description/weightage | Trimmed max-200 English description, required `decimal(5,2)` weightage 0..100, field-level validation. |
| R5 Exactly four severities | Enum, unique severity index, fixed sequence mapping, backend cardinality validator, UI Add/Edit/Delete invariant. |
| R6 Integer Value thresholds | `long` API/domain values, `bigint` storage, no decimal coercion, `From <= To`, confirmed non-negative boundary. |
| R7 Atomic persistence | Feature unit-of-work, one EF transaction, complete child replacement, rollback tests. |
| R8 Retrieval/consumer resolution | Paged admin query, detail query, active consumer query, deterministic ordering, canonical labels. |
| R9 ProblemDetails/errors | Middleware branch, stable `ERR-ABP-*` codes, field details, overlap/fifth-row messages, 404/409 mapping. |
| R10 Auth/gateway | Existing JWT + `SystemAdmin`, controller attributes, gateway SystemAdmin route and UI alias, shared axios. |
| R11 Screenshot-shaped UI | LOB selector, Active checkbox, category slots, Days grid, Value grid controls, Save/Clear/Cancel, route and nav. |
| R12 UI validation/feedback | Hook-local validation, loading gates, 10-second feature request timeout, error preservation, MUI English LTR rendering. |
| R13 Tests | xUnit examples/edges, FsCheck properties with 100+ iterations, WebApplicationFactory, Vitest/RTL. |

## Error Handling

### Backend validation stages

FluentValidation handles request shape and cheap field checks:

- Required LOB ID and category list.
- Page bounds (`page >= 1`, `1 <= pageSize <= 100`).
- Maximum collection sizes appropriate to the screen.
- Description non-empty and maximum 200 characters after trim.
- Days boundary primitive range and weightage primitive format.
- Value severity enum binding and basic integer range.

The domain helper then handles cross-row rules:

- Days ordering, overlap, gap, duplicate range, and active full coverage.
- Exactly four unique Value severities in fixed order.
- Value `From <= To` and approved non-negative/range policy.
- At least one category and no duplicate category IDs.

Reference resolution then checks that:

- LOB exists and is active.
- Every category ID is an active `LookupValue` in the exact configured module/type.
- Every category code is in the approved five-code set.
- No display-text fallback occurs.

### ProblemDetails contract

The existing middleware returns RFC 7807 `ProblemDetails` with status, title/code, detail, correlation ID, and `X-Correlation-Id`. The Aging branch should use these stable code families:

- `ERR-ABP-400` for FluentValidation/domain validation failures.
- `ERR-ABP-404` for unknown parameter-set IDs.
- `ERR-ABP-409` for uniqueness or persistence conflicts.
- `ERR-ABP-500` for unexpected feature failures.
- `ERR-ABP-503` only if a required canonical reference provider is unavailable under an explicitly approved dependency policy.

To remain compatible with `src/services/api.ts`, the response writer must expose the English detail through the existing frontend-readable `message` field as well as RFC 7807 `detail`, or the shared `ApiErrorResponse` mapping must be extended once for `detail`. The feature must not create a second axios interceptor. Field-level errors should be exposed in a `details`/`errors` object keyed by paths such as `DaySlabs[1].FromDay` and `ValueSlabs[3].Severity`; the exact property name must match the existing middleware/client convention selected during implementation.

The exact overlap example is preserved: when the prior range is `0-30` and the next submitted range starts at `25`, the response message is `Day range overlaps with existing slab (0-30)`. Other overlaps identify their actual conflicting range. Fifth-row responses state that only four severity rows are permitted.

The UI validates locally before calling the service, displays row/field messages, preserves local form state after 400/409/timeout failures, and relies on the shared axios interceptor for 401/403 toast and redirect behavior. A successful Save alone may replace local state with the normalized response.

## Security

- Every Aging Bucket administrative endpoint uses `[Authorize(Policy = "SystemAdmin")]`, matching current SystemAdmin master conventions.
- `UseAuthentication()` remains before `UseAuthorization()`; the existing middleware order produces 401 for missing/invalid JWT before a 403 role failure.
- JWT issuer, audience, lifetime, and signing-key validation are reused from `Finnova.SystemAdminService/Program.cs`.
- The acting identity is not accepted from the request body. FINNOVA-68 does not require audit fields; if audit is later approved, actor identity must come from the validated JWT.
- LOB and category identifiers are validated server-side against active canonical records. A caller cannot substitute a display label or another tenant's/reference scope.
- Consumers must use an explicitly confirmed authenticated/service policy. Until that policy is approved, the active consumer endpoint uses the same authenticated SystemAdmin policy rather than weakening access.
- EF queries use parameterized LINQ. No raw SQL or interpolated SQL is required.
- The UI sends through shared axios so the existing Bearer token injection and 401/403 handling remain in effect.
- All persisted and rendered values are English-only and India-specific. No RTL or bilingual fields are introduced.

## Transaction, uniqueness, and concurrency behavior

### Transaction boundary

Create and update are complete replacement mutations. The handler builds the full graph first, then the feature unit-of-work starts one SQL Server transaction, writes the root, replaces category rows, replaces Days rows, replaces Value rows, calls one `SaveChangesAsync`, and commits. Any exception rolls back the transaction and the middleware returns an error; the prior aggregate is not exposed as a successful partial save.

### Uniqueness scope

The initial design assumes one parameter set per LOB, with a unique database index on `LineOfBusinessId`. If product confirms effective-dated/versioned sets, the unique key must be changed before migration to the confirmed business scope. The design must not silently allow multiple active configurations for one LOB because consumer resolution would become ambiguous.

### Concurrency

FINNOVA-68 requirements do not currently request an audit trail, idempotency key, or optimistic concurrency token. The initial design therefore uses an atomic transaction and last-writer-wins behavior for two simultaneous updates, with database uniqueness conflicts mapped to 409. This is an explicit assumption, not an invisible omission. If design review requires optimistic concurrency, add a SQL Server `rowversion` column to the root, return it as an opaque version token, require it on update, and map stale updates to `412 Precondition Failed` without changing the child replacement model. The migration and frontend contract must not include a token until that decision is confirmed.

## Frontend design

### Models and services

Add a feature model file, for example `src/models/agingBucketParameter.model.ts`, with:

- `AgingBucketValueSeverity = 'Low' | 'Medium' | 'High' | 'VeryHigh'`.
- `AgingBucketCategory` with canonical lookup ID, code, and label.
- `AgingBucketDaySlab` and `AgingBucketValueSlab` with stable row IDs for UI editing.
- `AgingBucketParameter` and `AgingBucketParameterFormData`.
- `AgingBucketParameterSummary` and the paginated response reuse from `api.model.ts`.
- Reference option types that reuse the existing `LineOfBusinessRef` and `LookupDropdownItem` shapes where possible.

The feature service interface exposes:

```typescript
export interface IAgingBucketParameterService {
  getPaged(params: AgingBucketParameterQuery): Promise<PaginatedResponse<AgingBucketParameterSummary>>;
  getById(id: string): Promise<AgingBucketParameter>;
  getActive(lineOfBusinessId: string): Promise<AgingBucketParameter | null>;
  create(data: AgingBucketParameterFormData): Promise<AgingBucketParameter>;
  update(id: string, data: AgingBucketParameterFormData): Promise<AgingBucketParameter>;
}
```

`agingBucketParameter.real.ts` imports only the shared `api` instance and maps API DTOs to the UI model. Its mutation calls use the feature path and a per-request `timeout: 10000` option on the shared axios instance so FINNOVA-68 meets the ten-second actionable-state rule without creating a new axios client. `agingBucketParameter.mock.ts` returns English seeded LOB/category/row examples and reproduces 400/409/timeout-shaped errors for component tests. `agingBucketParameter.service.ts` selects mock or real using `VITE_USE_MOCK_API`, matching `location.service.ts` and `lookup.service.ts`.

Reference loading reuses `lobProgramService` and `lookupService`. The feature must not introduce `lobService`, `categoryService`, or duplicate reference endpoints merely to rename existing data.

### Page and components

The page should be named consistently with the existing pages, for example `AgingBucketParameterMaster.tsx`, and use `useState`, `useEffect`, `useCallback`, and `useMemo` only. It contains:

1. Header/title with the English `Aging Bucket Parameter` label.
2. LOB MUI `TextField select` populated by canonical IDs and labels.
3. Active MUI checkbox/switch.
4. Category checkbox group in the screenshot order. The five approved canonical slots use lookup IDs; `Cheque Bounce` is disabled/unavailable until its canonical mapping is approved and loaded.
5. Days slab grid with `From`, `To`, `Description`, and `Credit Weightage`. Add/delete controls may be supplied if the screenshot/reference convention needs them, but the page must never submit invalid partial rows.
6. Value slab grid with `From`, `To`, `Description`, severity display, and Add/Edit/Delete controls. The UI prevents more than four rows and prevents deletion that would omit a required severity from Save.
7. Save, Clear, and Cancel buttons.
8. Loading, disabled, and inline validation states.

Use small feature components (`AgingBucketCategorySelector`, `AgingBucketDaySlabGrid`, `AgingBucketValueSlabGrid`) only if they make the page testable and do not introduce a new state-management library. Form state remains in the page or a feature-local hook, not Redux or RxJS.

Clear restores create defaults without an API request. Cancel discards local changes and navigates to the configured Administration master destination. Save submits the full aggregate, then reloads the saved record to display canonical labels and normalized order. A failed request leaves all local rows and values intact.

### Routing and navigation

Add protected routes in `src/App.tsx` following existing master patterns:

- `/aging-bucket-parameters` for the page/list/create entry.
- `/aging-bucket-parameters/new` for a clean form if the page uses a separate create route.
- `/aging-bucket-parameters/edit/:id` for edit mode if the page uses a separate edit route.

The final choice should follow the existing master route convention confirmed during implementation. Add `Aging Bucket Parameter` to the Administration group in `src/components/Layout.tsx`, with an icon that is already available from MUI or added as a direct import. Do not add a second navigation framework or permission system. Apply `useScreenPermissions` only if the existing screen-permission catalog contains this program; otherwise keep the route protected by the existing authenticated layout and document the permission-catalog follow-up.

## Gateway routing

Add two YARP routes in `Finnova.ApiGateway/appsettings.json`, mirroring Lookup/Nationality aliases:

```json
"ua-aging-bucket-parameter-alias-route": {
  "ClusterId": "systemadmin-cluster",
  "Match": { "Path": "/api/ua/api/aging-bucket-parameter/{**catch-all}" },
  "Transforms": [
    { "PathRemovePrefix": "/api/ua/api" },
    { "PathPrefix": "/api" }
  ]
},
"ua-aging-bucket-parameter-alias-root": {
  "ClusterId": "systemadmin-cluster",
  "Match": { "Path": "/api/ua/api/aging-bucket-parameter" },
  "Transforms": [
    { "PathRemovePrefix": "/api/ua/api" },
    { "PathPrefix": "/api" }
  ]
}
```

The existing `systemadmin-route` remains the direct gateway path for administrative or integration callers. YARP forwards the `Authorization` header by default; no route should strip or recreate it. The UI real service uses the shared `/api/ua/api` base convention and a service-relative `/aging-bucket-parameter` path.

## Testing strategy

### Backend unit and property tests

- xUnit validator tests cover valid contiguous Days slabs, the exact `0-30`/`25` overlap message, gaps, out-of-range boundaries, duplicate ranges, description whitespace/length, malformed/out-of-range weightage, category failures, missing severities, fifth-row rejection, unknown LOB/category, and unknown aggregate ID.
- FsCheck.Xunit tests cover Properties 1–6, with minimum 100 iterations per property. Each test has a comment in this exact form:

  `Feature: aging-bucket-parameter-master-management, Property N: [property text]`

- Property tests use generated pure request values and no EF, HTTP, filesystem, or external reference calls. Property tests do not attempt to prove SQL Server or MUI behavior.
- Repository tests use a relational test provider appropriate to the existing `Finnova.Tests` infrastructure when transaction behavior is under test. If SQLite cannot represent the SQL Server-specific decimal/row behavior, use the existing test database strategy rather than weakening atomicity assertions.

### Backend integration tests

Use `WebApplicationFactory<Program>` against `Finnova.SystemAdminService` and cover:

- Missing/invalid JWT returns 401 before role evaluation.
- Valid non-SystemAdmin token returns 403.
- SystemAdmin create/update/list/detail/active paths.
- Gateway/host route shape where the existing integration harness permits it.
- Canonical LOB and Lookup Value resolution, including unavailable `Cheque Bounce` behavior.
- Validation ProblemDetails shape, stable code, field paths, correlation header, exact overlap message, 404, and 409.
- Transaction rollback after injected failure and successful complete retrieval after commit.

### Frontend tests

Use Vitest and React Testing Library with `jsdom`:

- Service tests mock the shared `api` module and verify the exact endpoint, payload, `timeout: 10000`, and DTO mapping. They must not instantiate axios.
- Page tests mock `agingBucketParameterService`, `lobProgramService`, and `lookupService` to cover loading states, canonical selection, category toggles, row editing, Add/Edit/Delete, the fifth-row guard, Save/Clear/Cancel, normalized refresh, 400/409/timeout preservation, and disabled Save while references load.
- Render tests assert English labels, the screenshot-shaped controls, and no RTL direction behavior.
- Mocks and fixtures use only India-market English values such as `Retail Lending`, `Delinquent`, `Legal Action / Court Cases`, `Repossession`, `Written Off`, `Others`, `Low`, `Medium`, `High`, and `Very High`.

No build, test, migration, or source-code execution is part of this design phase.

## Observability

- Reuse the existing ASP.NET Core structured logging and request tracing. The middleware adds `correlationId` and `X-Correlation-Id` to errors; the UI must leave that header available for diagnostics.
- Add feature-scoped information-level logs for create/update start and successful commit with aggregate ID and LOB ID, without logging category payloads unnecessarily.
- Log warning-level validation/reference failures with correlation ID and stable error code. Do not log JWTs, raw Authorization headers, or sensitive account data.
- Log conflict/rollback events with aggregate ID, LOB ID, and exception category. Preserve the original exception for server logs while returning a safe English ProblemDetails message to clients.
- Add health/diagnostic coverage only through existing host health checks. FINNOVA-68 does not introduce a new telemetry provider, metrics backend, or audit table.

## Design decisions and tradeoffs

1. **Existing SystemAdmin host instead of a new host.** This minimizes deployment and gateway changes and matches the current Lookup/Nationality masters.
2. **Canonical IDs instead of duplicated names.** IDs prevent drift when an LOB or lookup label changes. Response mapping still provides the English label needed by the screen.
3. **Lookup Value fallback for categories.** The repository already has a general Lookup Value master and no dedicated aging-category table. The scope `SystemAdmin/AGING_BUCKET_CLASSIFICATION` isolates the codes without creating a duplicate reference table.
4. **Disabled Cheque Bounce slot until confirmed.** The screenshot and Jira disagree. Showing the slot preserves the authoritative screen shape; disabling and excluding it prevents unsupported free text from entering the canonical five-code contract.
5. **Complete replacement save.** The screenshot edits one coherent configuration. Replacing child rows inside one transaction is easier to reason about and prevents stale child rows after updates.
6. **One parameter set per LOB initially.** This keeps active consumer resolution deterministic. Effective dating/versioning is not added without confirmation because it would alter the unique key and API semantics.
7. **`decimal(5,2)` weightage.** This implements the requirements' explicit assumption of a 0–100 percentage with two decimal places. If business confirms a different range/precision, change the contract, validator, and migration together.
8. **`long` Value thresholds.** This preserves integer semantics and avoids floating-point rounding. The final maximum/open-ended policy remains a product confirmation item; the UI must avoid unsafe JavaScript numeric coercion.
9. **No optimistic concurrency token initially.** Requirements do not request one. Atomic transactions and 409 conflict mapping are included; a `rowversion` token remains the documented upgrade path if review requires lost-update protection.
10. **Per-request shared-axios timeout.** The existing global client timeout is 30 seconds, while FINNOVA-68 requires 10 seconds. Passing `timeout: 10000` to feature calls meets the feature contract without an ad-hoc client or global behavior change.

## Implementation-ordered task list

This is the design-phase task sequence for the later `tasks.md`. Each step must contain complete copy-paste code for every listed file, with `CREATE <path>` or `MODIFY <path>` markers. No code is being applied in this phase, and `tasks.md` is intentionally not created now.

1. **Backend domain entities and enum**
   - `CREATE Finnova.Models/Domain/Entities/AgingBucketParameter.cs`
   - `CREATE Finnova.Models/Domain/Entities/AgingBucketParameterCategory.cs`
   - `CREATE Finnova.Models/Domain/Entities/AgingBucketDaySlab.cs`
   - `CREATE Finnova.Models/Domain/Entities/AgingBucketValueSlab.cs`
   - `CREATE Finnova.Models/Domain/Enums/AgingBucketValueSeverity.cs`
   - `MODIFY Finnova.Repository/Context/FinnovaDbContext.cs` to add the four DbSets.

2. **Backend feature exceptions and error codes**
   - `CREATE Finnova.Models/Domain/Exceptions/AgingBucketParameterExceptions.cs` with typed not-found, validation, conflict, and reference exceptions plus stable `ERR-ABP-*` codes.

3. **Backend request/response contracts**
   - `CREATE Finnova.Models/Contracts/AgingBucketParameters/AgingBucketParameterRequests.cs`
   - `CREATE Finnova.Models/Contracts/AgingBucketParameters/AgingBucketParameterResponses.cs`
   - Reuse `Finnova.Models/Contracts/Common/PaginatedResponse.cs`; do not create a second pagination contract.

4. **Backend EF configuration and migration preparation**
   - `CREATE Finnova.Repository/Configuration/AgingBucketParameterConfiguration.cs`
   - `CREATE Finnova.Repository/Configuration/AgingBucketParameterCategoryConfiguration.cs`
   - `CREATE Finnova.Repository/Configuration/AgingBucketDaySlabConfiguration.cs`
   - `CREATE Finnova.Repository/Configuration/AgingBucketValueSlabConfiguration.cs`
   - `MODIFY Finnova.Repository/Interfaces/ApplicationReferencePorts.cs` only if a batch canonical-lookup method is required; otherwise add a feature-local reference interface.
   - Add the complete migration file generated by the later implementation command under `Finnova.Repository/Migrations/<timestamp>_AddAgingBucketParameterMaster.cs` and its designer/snapshot updates. The task must include the exact commands, but the commands are not run during this design phase.

5. **Backend repository and transaction boundary**
   - `CREATE Finnova.Repository/Interfaces/IAgingBucketParameterRepository.cs`
   - `CREATE Finnova.Repository/Repositories/AgingBucketParameterRepository.cs`
   - `CREATE Finnova.Repository/Interfaces/IAgingBucketParameterUnitOfWork.cs` if the chosen implementation separates transaction orchestration.
   - `CREATE Finnova.Repository/Repositories/AgingBucketParameterUnitOfWork.cs` if needed.
   - `MODIFY Finnova.Repository/DependencyInjection.cs` to register the repository/unit-of-work and any feature reference adapter.

6. **Backend pure/domain helpers**
   - `CREATE Finnova.Service/AgingBucketParameter/Validation/AgingBucketSlabValidator.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Validation/AgingBucketParameterRules.cs` for approved category codes, severity order, normalization, and error messages.
   - `CREATE Finnova.Service/AgingBucketParameter/References/AgingBucketParameterReferenceResolver.cs` and its interface if required.

7. **Backend CQRS commands, queries, validators, and mappers**
   - `CREATE Finnova.Service/AgingBucketParameter/Commands/CreateAgingBucketParameter/CreateAgingBucketParameterCommand.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Commands/CreateAgingBucketParameter/CreateAgingBucketParameterCommandValidator.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Commands/CreateAgingBucketParameter/CreateAgingBucketParameterCommandHandler.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Commands/UpdateAgingBucketParameter/UpdateAgingBucketParameterCommand.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Commands/UpdateAgingBucketParameter/UpdateAgingBucketParameterCommandValidator.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Commands/UpdateAgingBucketParameter/UpdateAgingBucketParameterCommandHandler.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParametersPaged/GetAgingBucketParametersPagedQuery.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParametersPaged/GetAgingBucketParametersPagedQueryValidator.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParametersPaged/GetAgingBucketParametersPagedQueryHandler.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParameterById/GetAgingBucketParameterByIdQuery.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParameterById/GetAgingBucketParameterByIdQueryHandler.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Queries/GetActiveAgingBucketParameter/GetActiveAgingBucketParameterQuery.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Queries/GetActiveAgingBucketParameter/GetActiveAgingBucketParameterQueryHandler.cs`
   - `CREATE Finnova.Service/AgingBucketParameter/Mappers/AgingBucketParameterMapper.cs`

8. **Backend controller, middleware, and gateway**
   - `CREATE Finnova.SystemAdminService/Controllers/AgingBucketParameterController.cs`
   - `MODIFY Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs` with typed Aging Bucket branches and RFC 7807 `message`/`detail` compatibility.
   - `MODIFY Finnova.ApiGateway/appsettings.json` with both aging-bucket UI alias routes while preserving the existing SystemAdmin cluster route and Authorization forwarding.

9. **Backend tests**
   - `CREATE Finnova.Tests/Unit/AgingBucketParameter/AgingBucketSlabValidatorTests.cs`
   - `CREATE Finnova.Tests/Unit/AgingBucketParameter/AgingBucketParameterHandlerTests.cs`
   - `CREATE Finnova.Tests/Property/AgingBucketParameter/AgingBucketSlabProperties.cs` with FsCheck.Xunit, at least 100 iterations per Property 1–6, and required feature/property comments.
   - `CREATE Finnova.Tests/Integration/AgingBucketParameter/AgingBucketParameterApiTests.cs` using `WebApplicationFactory<Program>` and authenticated principals.
   - `CREATE Finnova.Tests/Infrastructure/AgingBucketParameterTestData.cs` for English India-market canonical LOB/category and slab fixtures only.

10. **Frontend models and service abstraction**
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\models\agingBucketParameter.model.ts`
    - `MODIFY E:\Finnova\Finnova-UI\Finnova-UI\src\models\index.ts` to export the model.
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\services\interfaces\agingBucketParameter.interface.ts`
    - `MODIFY E:\Finnova\Finnova-UI\Finnova-UI\src\services\interfaces\index.ts` to export the interface/types.
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\services\real\agingBucketParameter.real.ts` using only shared `api` and per-request `timeout: 10000`.
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\services\mock\agingBucketParameter.mock.ts` with canonical English mock data and error shapes.
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\services\agingBucketParameter.service.ts` with `VITE_USE_MOCK_API` selection.
    - `MODIFY E:\Finnova\Finnova-UI\Finnova-UI\src\services\index.ts` to export the service.

11. **Frontend page and components**
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\components\agingBucketParameter\AgingBucketCategorySelector.tsx` if component extraction is used.
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\components\agingBucketParameter\AgingBucketDaySlabGrid.tsx` if component extraction is used.
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\components\agingBucketParameter\AgingBucketValueSlabGrid.tsx` if component extraction is used.
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\pages\AgingBucketParameterMaster.tsx` with complete form state, canonical reference loading, local validation, Save/Clear/Cancel, timeout/error preservation, and screenshot-shaped MUI controls.
    - `MODIFY E:\Finnova\Finnova-UI\Finnova-UI\src\App.tsx` with protected create/edit/list routes.
    - `MODIFY E:\Finnova\Finnova-UI\Finnova-UI\src\components\Layout.tsx` with the Administration navigation item.

12. **Frontend Vitest/RTL tests**
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\services\agingBucketParameter.service.test.ts`
    - `CREATE E:\Finnova\Finnova-UI\Finnova-UI\src\pages\AgingBucketParameterMaster.test.tsx`
    - Add component tests only for extracted grid/selector files if extraction occurs; otherwise keep behavior in the page test.
    - Tests must cover reference loading, canonical IDs, Cheque Bounce disabled/missing behavior, row editing, fifth-row prevention, validation, Save/Clear/Cancel, normalized refresh, 400/409/timeout preservation, and English LTR labels.

13. **Implementation-only migration and validation handoff**
    - The later task file must include the exact migration commands, route smoke-test instructions, and the required `dotnet build`, `dotnet test`, `npm run build`, and `npm test -- --run` commands for the user to execute.
    - This design phase deliberately does not run any of those commands and does not modify source code.
