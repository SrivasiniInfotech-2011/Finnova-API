# Design Document

**Feature:** Debt Collector Master
**Module:** SystemAdmin
**Repositories:** `e:\Finnova\Finnova-API`, `E:\Finnova\Finnova-UI\Finnova-UI`

## Overview

Debt Collector Master is an authorized SystemAdmin vertical slice for maintaining collector assignments. It stores one collector header and its period detail rows. A header belongs to the company resolved from the authenticated request and has a normalized nullable LOB/branch scope. The collector is either an active employee reference or a third-party identity entered by the user. Details carry an applicable LOB, a normalized period, target amount, commission percentage, and optional special commission percentage.

The existing `Finnova.SystemAdminService` remains the host. MediatR handlers perform use-case coordination, FluentValidation handles request shape validation, a pure period/scope component handles business rules, repository ports isolate EF Core, and the existing exception middleware produces stable ProblemDetails. The gateway exposes the feature through the UI's existing `/api/ua/api` base prefix. The frontend uses React hooks and the existing interface/mock/real/toggle service pattern.

The design does not add product, value, bucket, or category persistence until assumption 1 is confirmed. Those values can remain inputs to downstream overdue-allocation resolution.

## Reused versus new architecture

### Reused backend

| Existing component | Use |
| --- | --- |
| `Finnova.SystemAdminService` | Host the controller on the existing SystemAdmin service. |
| JWT Bearer authentication and SystemAdmin authorization | Authenticate the acting user and protect endpoints. |
| `FinnovaDbContext` and `ApplyConfigurationsFromAssembly` | Persist the aggregate and discover EF configurations. |
| MediatR and shared `ValidationBehavior` | Dispatch commands/queries and run FluentValidation. |
| `ExceptionHandlingMiddleware` | Map validation, not-found, conflict, and domain errors to ProblemDetails. |
| Existing repository DI composition | Register collector repositories and reference adapters. |
| `LineOfBusiness`, `Location`, and employee/UTPA reference models | Resolve active reference choices through dedicated ports. |
| Existing permission policy/catalog conventions | Add feature permission entries without bypassing the permission layer. |
| YARP gateway | Alias the UI-composed path to the SystemAdmin cluster. |

### New backend

- `DebtCollector`, `DebtCollectorDetail`, and `DebtCollectorPeriodGranularity` domain types.
- Collector type and period granularity enums.
- Request, response, summary, and reference contracts.
- Dedicated `IDebtCollectorRepository`, `IDebtCollectorReferencePort`, and `ICompanyContextAccessor` ports.
- EF configurations, indexes, DbSets, and an EF migration.
- Pure `DebtCollectorScopeRules` and `DebtCollectorPeriodRules` services.
- Create, modify, delete, list, detail, and reference CQRS slices.
- Typed exceptions and stable error codes.
- SystemAdmin controller and policy/catalog registration.
- Frontend models, service implementations, master grid, form, detail editor, routes, and tests.

## Localization constraints

The feature is India-only and English-only. All labels, lookup values, error messages, examples, mock values, and persisted display fields are English. The design adds no language-suffixed columns, translation scaffolding, Arabic/non-English data, RTL attributes, or bidirectional layout code.

## Domain and scope model

### Aggregate

`DebtCollector` is the aggregate root. It owns its detail rows and audit state.

```text
DebtCollector
  Id: Guid
  CompanyCode: string
  CollectorType: Employee | ThirdParty
  CollectorCode: string
  ThirdPartyNameAddress: string?       // only for ThirdParty
  EmployeeReferenceId: Guid?            // only for Employee
  NextLevelEmployeeId: Guid?            // optional, Employee only
  SuperLevelEmployeeId: Guid?           // optional, Employee only
  ScopeLineOfBusinessId: Guid?          // null means all LOBs under assumption 5
  ScopeBranchId: Guid?                  // null means all branches under assumption 5
  IsDeleted: bool
  CreatedBy: string
  CreatedAt: DateTimeOffset
  ModifiedBy: string?
  TransactionDate: DateTimeOffset
  DeletedBy: string?
  DeletedAt: DateTimeOffset?
  Details: DebtCollectorDetail[]
```

```text
DebtCollectorDetail
  Id: Guid
  DebtCollectorId: Guid
  LineOfBusinessId: Guid?               // null follows the provisional Select all rule
  Period: string                         // canonical representation returned by API
  PeriodGranularity: Month | Quarter | FinancialYear
  PeriodStart: DateOnly
  PeriodEnd: DateOnly
  TargetAmount: decimal(14,4)
  CommissionPercentage: decimal(5,2)
  SpecialCommissionPercentage: decimal(5,2)?
```

The API stores `PeriodStart`, `PeriodEnd`, and `PeriodGranularity` in addition to the original canonical period string. This makes overlap and consistency checks deterministic and avoids comparing display strings. `DateOnly` columns are mapped to SQL `date`. `CompanyCode` is written only from the company context. Collector-code uniqueness is enforced with a normalized code column or a database-compatible normalized index; the exact migration implementation must match the existing SQL Server conventions.

### Scope normalization

`DebtCollectorScope` is a value object with `Guid? LineOfBusinessId` and `Guid? BranchId`. The four valid combinations are:

| LOB | Branch | Scope level |
| --- | --- | --- |
| null | null | Company |
| value | null | LOB |
| null | value | Branch |
| value | value | LOB plus Branch |

`DebtCollectorScopeRules.Normalize` rejects invalid identifiers and returns a stable scope key containing the company code and nullable IDs. It also verifies that a detail LOB is either null under the same all rule or is within the header's applicable LOB. A branch-to-LOB relationship is checked through the reference port when the Branch Master supplies it.

### Period rules

`DebtCollectorPeriodRules` is a pure service-layer component with no EF or HTTP dependencies. It parses:

- Month: `YYYYMM`, where month is `01` through `12`.
- FinancialYear: `YYYY`, subject to confirmation of financial-year semantics.
- Quarter: `YYYYQ1` through `YYYYQ4`, subject to confirmation of the final grammar.

It returns a `PeriodWindow(Start, End, Granularity, CanonicalValue)`. It compares closed intervals, rejects malformed values, rejects different granularity from the existing scope rule, and rejects any interval where `candidate.Start <= existing.End && existing.Start <= candidate.End`. New rows are checked against one another before the repository transaction begins. A transaction that intentionally discontinues a scope's old logic is out of this first release and requires the confirmation in assumption 9.

## Persistence model

### Tables

| Table | Purpose | Important constraints |
| --- | --- | --- |
| `debt_collectors` | Header and audit state | Company/code normalized uniqueness, scope indexes, restricted reference FKs. |
| `debt_collector_details` | Period target and commission rows | FK cascade from header, unique collector/period identity, period index. |

The design does not create copies of LOB, branch, or employee masters. Detail and header foreign keys use restricted delete behavior for reference data. Header-to-detail deletion is cascade only for the provisional soft-delete archive workflow; physical deletion, if confirmed, requires an explicit migration decision.

Suggested indexes:

- `debt_collectors(CompanyCode, NormalizedCollectorCode)` unique.
- `debt_collectors(CompanyCode, ScopeLineOfBusinessId, ScopeBranchId, IsDeleted)`.
- `debt_collector_details(DebtCollectorId, PeriodStart, PeriodEnd)`.
- `debt_collector_details(CompanyCode, ScopeLineOfBusinessId, ScopeBranchId, PeriodStart)` if denormalized scope columns are needed for efficient cross-collector rule checks.

The repository must query existing active/non-deleted details for the normalized scope when validating a new or changed period set. It must use one transaction for aggregate mutation.

## API and contracts

### Routes

The controller route is `/api/debt-collectors` inside `Finnova.SystemAdminService`. Gateway and UI paths are:

| Operation | SystemAdmin endpoint | UI service path |
| --- | --- | --- |
| List | `GET /api/debt-collectors` | `GET /debt-collectors` |
| Detail | `GET /api/debt-collectors/{id}` | `GET /debt-collectors/{id}` |
| Create | `POST /api/debt-collectors` | `POST /debt-collectors` |
| Modify | `PUT /api/debt-collectors/{id}` | `PUT /debt-collectors/{id}` |
| Delete | `DELETE /api/debt-collectors/{id}` | `DELETE /debt-collectors/{id}` |
| Reference LOVs | `GET /api/debt-collectors/references?lineOfBusinessId={id}` | `GET /debt-collectors/references?lineOfBusinessId={id}` |

The gateway aliases `/api/ua/api/debt-collectors/{**catch-all}` to the SystemAdmin cluster and rewrites the prefix to `/api/debt-collectors/{**catch-all}`. The UI service always uses the shared Axios instance and relative paths above.

### Request contracts

```csharp
public enum DebtCollectorType { Employee = 1, ThirdParty = 2 }
public enum DebtCollectorPeriodGranularity { Month = 1, Quarter = 2, FinancialYear = 3 }

public sealed record DebtCollectorDetailRequest(
    Guid? LineOfBusinessId,
    string Period,
    decimal TargetAmount,
    decimal CommissionPercentage,
    decimal? SpecialCommissionPercentage);

public sealed record DebtCollectorRequest(
    DebtCollectorType CollectorType,
    Guid? EmployeeReferenceId,
    string CollectorCode,
    string? ThirdPartyNameAddress,
    Guid? NextLevelEmployeeId,
    Guid? SuperLevelEmployeeId,
    Guid? ScopeLineOfBusinessId,
    Guid? ScopeBranchId,
    IReadOnlyList<DebtCollectorDetailRequest> Details);
```

The request deliberately has no company code, created/modified user, transaction date, or display-only employee name/address. An Employee request supplies the employee reference; a Third Party request supplies code and name/address. `CollectorCode` is the selected employee code after resolution or the typed third-party code.

### Response contracts

```csharp
public sealed record DebtCollectorReferenceResponse(Guid Id, string Code, string Name, string? Address);

public sealed record DebtCollectorDetailResponse(
    Guid Id,
    Guid? LineOfBusinessId,
    string? LineOfBusinessName,
    string Period,
    DebtCollectorPeriodGranularity PeriodGranularity,
    decimal TargetAmount,
    decimal CommissionPercentage,
    decimal? SpecialCommissionPercentage);

public sealed record DebtCollectorResponse(
    Guid Id,
    DebtCollectorType CollectorType,
    string CollectorCode,
    string? CollectorName,
    string? CollectorAddress,
    DebtCollectorReferenceResponse? Employee,
    DebtCollectorReferenceResponse? NextLevel,
    DebtCollectorReferenceResponse? SuperLevel,
    Guid? ScopeLineOfBusinessId,
    string? ScopeLineOfBusinessName,
    Guid? ScopeBranchId,
    string? ScopeBranchName,
    IReadOnlyList<DebtCollectorDetailResponse> Details,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ModifiedBy,
    DateTimeOffset TransactionDate);

public sealed record DebtCollectorSummaryResponse(
    Guid Id,
    DebtCollectorType CollectorType,
    string CollectorCode,
    string? CollectorName,
    string ScopeLabel,
    int DetailCount,
    DateTimeOffset TransactionDate);
```

The combined reference endpoint returns `DebtCollectorReferencesResponse` with active LOB, branch, and employee lists. Responses resolve English names at read time and never accept display names as write authority.

## Backend components and interfaces

### Repository ports

```csharp
public interface IDebtCollectorRepository
{
    Task<DebtCollector?> GetAsync(string companyCode, Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<DebtCollector>> ListAsync(string companyCode, CancellationToken cancellationToken);
    Task<bool> CodeExistsAsync(string companyCode, string normalizedCode, Guid? excludingId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DebtCollectorDetail>> GetScopeDetailsAsync(
        string companyCode, DebtCollectorScope scope, Guid? excludingCollectorId, CancellationToken cancellationToken);
    Task AddAsync(DebtCollector collector, CancellationToken cancellationToken);
    Task SaveAsync(DebtCollector collector, CancellationToken cancellationToken);
    Task CommitAsync(CancellationToken cancellationToken);
}

public interface IDebtCollectorReferencePort
{
    Task<IReadOnlyList<DebtCollectorReference>> GetActiveLobsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<DebtCollectorReference>> GetActiveBranchesAsync(Guid? lineOfBusinessId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DebtCollectorReference>> GetActiveEmployeesAsync(CancellationToken cancellationToken);
    Task<DebtCollectorReference?> GetEmployeeAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> IsActiveLobAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> IsActiveBranchAsync(Guid id, CancellationToken cancellationToken);
}

public interface ICompanyContextAccessor
{
    string GetRequiredCompanyCode(ClaimsPrincipal user);
    string GetRequiredUserCode(ClaimsPrincipal user);
}
```

The repository implementation owns EF queries and transactions. The reference adapter may compose existing `LineOfBusiness`, level-5 `Location`, and employee/UTPA sources, but the service layer depends only on the dedicated port. A missing employee address is returned as null until assumption 4 identifies its source.

### CQRS slices

- `CreateDebtCollectorCommand` and validator: validate shape, references, type-specific fields, scope, periods, code, and details; resolve context; persist atomically.
- `ModifyDebtCollectorCommand` and validator: load company-owned non-deleted aggregate, apply the same complete-replacement rules, preserve creation audit, and update modification audit.
- `DeleteDebtCollectorCommand`: load company-owned aggregate, apply provisional soft delete, set audit, commit.
- `GetDebtCollectorsQuery`: list deterministic summaries for the company.
- `GetDebtCollectorQuery`: return one full response.
- `GetDebtCollectorReferencesQuery`: return active LOB, branch, and employee lists.

Handlers call the pure scope/period rules before opening the mutation transaction. Repository conflict exceptions are translated to `ERR-DC-409` rather than leaking provider errors.

### Error model

Stable codes are:

| Code | Meaning |
| --- | --- |
| `ERR-DC-400` | Invalid request or scope. |
| `ERR-DC-401` | Unauthenticated request when middleware handles it. |
| `ERR-DC-403` | Missing feature permission. |
| `ERR-DC-404` | Collector not found for the company. |
| `ERR-DC-409` | Duplicate collector code or persistence conflict. |
| `ERR-DC-PERIOD-001` | Invalid period grammar. |
| `ERR-DC-PERIOD-002` | Inconsistent granularity. |
| `ERR-DC-PERIOD-003` | Overlapping period. |
| `ERR-DC-REF-001` | Invalid or inactive reference. |
| `ERR-DC-AUDIT-001` | Missing authenticated company or user context. |

Messages are English and include a field or period where safe. The middleware maps typed domain exceptions to the existing RFC 7807 shape. It must not include connection strings, claims dumps, or another company's record.

## Frontend design

### Models and services

Add `src/models/debtCollector.ts` and export its types from `src/models/index.ts`. Add:

- `src/services/interfaces/debtCollector.interface.ts`
- `src/services/real/debtCollector.real.ts`
- `src/services/mock/debtCollector.mock.ts`
- `src/services/debtCollector.service.ts`
- interface and service barrel exports.

The interface includes `list`, `getById`, `create`, `update`, `delete`, `getLobs`, `getBranches`, and `getEmployees`. The real implementation calls only the shared `api` instance. The mock implementation uses English India-market values and the same DTO shape. `VITE_USE_MOCK_API` selects the implementation.

### Screens and modes

- `DebtCollectorMaster.tsx` loads the list and displays a MUI grid/table with collector code, type, name, scope, detail count, transaction date, and Query/Modify actions.
- `DebtCollectorForm.tsx` reads `new`, `edit/:id`, or `view/:id` route state and loads references/details as needed.
- `DebtCollectorDetailsEditor.tsx` manages detail rows with LOB select, period, target, commission, and optional special commission.
- `DebtCollectorForm` hides company code, changes Employee/Third Party controls by type, displays employee name/address read-only, and validates required fields before submit.
- Query mode uses `readOnly = true`, disables Save and Delete, and never calls mutation methods.
- Delete uses an explicit confirmation dialog in modify mode and refreshes the list after success.

All labels and messages are English. The page reuses the existing permission hook, loading/error patterns, shared notification provider, MUI fields, and React Router. It does not add Redux, RxJS, an Axios client, RTL, or translation files.

## Security and audit

1. Authentication and permission checks execute before handler logic.
2. Company code is read from `ICompanyContextAccessor`; request DTOs do not contain it.
3. Acting user, creation date, modification date, and deletion date are server-owned.
4. Every query includes company filtering. A cross-company ID is reported as not found.
5. Employee, LOB, and branch identifiers are revalidated on the backend even when selected through LOVs.
6. Database uniqueness protects against concurrent duplicate collector codes; handler checks provide an actionable error before commit.
7. All mutations are atomic. Failed validation or commit leaves the prior state unchanged.
8. Audit values are shown in detail/query responses only to authorized users.

## Requirements coverage map

| Requirement IDs | Design coverage |
| --- | --- |
| REQ-DC-001 to REQ-DC-005 | Localization constraints, contracts, field validation, and security sections. |
| REQ-DC-101 to REQ-DC-106 | Routes, request/response contracts, CQRS slices, and reference ports. |
| REQ-DC-201 to REQ-DC-206 | Frontend modes, type-specific contracts, scope model, and period rules. |
| REQ-DC-301 to REQ-DC-310 | Error model, validators, reference ports, authorization, and transaction rules. |
| REQ-DC-401 | Scope normalization and scope repository index. |
| REQ-DC-402 | Pure period rules and persisted period window columns. |
| REQ-DC-403 | Atomic aggregate mutation and repository transaction. |
| REQ-DC-404 | Frontend screens, modes, grid, and service contract. |
| REQ-DC-405 | Verification strategy and implementation task list. |

## Validation and testing strategy

### Backend

- xUnit facts and theories test type-specific validation, code normalization, scope combinations, reference failures, numeric limits, and command behavior with mocked or in-memory ports.
- FsCheck.Xunit properties run at least 100 iterations for period parsing, interval overlap symmetry, adjacent-period acceptance, and scope normalization invariants.
- `WebApplicationFactory<Program>` tests verify authentication, permission policy, company isolation, create/modify/delete/query routes, error codes, and gateway-compatible path composition.
- Repository tests verify uniqueness indexes, cascade/restrict relationships, transaction behavior, and deterministic ordering.

### Frontend

- Vitest service tests verify real DTO mapping, mock/real toggle selection, and error propagation.
- React Testing Library tests verify reference loading, Employee/Third Party switching, detail-row validation, scope controls, Save disabled in query mode, successful create/modify, delete confirmation, and rendered server errors.
- Tests use English values only and do not introduce non-English or RTL fixtures.

## Design decisions and tradeoffs

- **Nullable scope versus magic sentinel:** nullable IDs preserve the ticket's blank scope semantics and avoid a fake master row. This is simple and queryable, but depends on confirmation of assumption 5.
- **Stored period windows:** storing normalized start/end values makes overlap checks reliable and indexable. It adds columns and migration complexity, but avoids repeated parsing and ambiguous string comparisons.
- **Dedicated reference port:** it keeps the feature independent from unrelated User Management controller contracts and allows employee address to be added without changing the aggregate. It requires an adapter for current master models.
- **Soft delete provision:** it preserves audit and prevents accidental historical loss. It leaves deleted-code reuse and retention policy unresolved until assumption 11 is confirmed.
- **Complete replacement modify:** it keeps header and detail state atomic and makes period validation straightforward. It can replace unchanged rows, so the repository must use one transaction and preserve audit fields.
- **Existing host and gateway alias:** it avoids another deployment surface and follows current UI URL composition. The alias must remain explicit so SystemAdmin host separation is not lost.

## Implementation-ordered task list

1. Backend domain entities, enums, scope value object, and period helper contracts.
2. Backend request, response, and reference contracts.
3. Backend typed exceptions and stable error-code definitions.
4. EF configurations, `FinnovaDbContext` DbSets, indexes, and migration command.
5. Collector repository, reference ports/adapters, and transaction boundary.
6. Repository and service DI registration.
7. Pure scope and period validation implementation with property tests.
8. Create, modify, delete, query, and reference CQRS handlers and validators.
9. Mappers and service-layer unit/property tests.
10. SystemAdmin controller, authorization policies, and middleware mappings.
11. API Gateway route and alias configuration.
12. Backend authorization, unit, property, repository, and integration tests.
13. Frontend models and barrel exports.
14. Frontend interface, real service, mock service, toggle, and barrel exports.
15. Frontend master grid, form, detail editor, mode handling, validation, and delete confirmation.
16. Frontend `App.tsx` routes and `Layout.tsx` navigation.
17. Frontend service and component/page tests.

The task file follows this order and uses the endpoint, type, file, and error names defined here.
