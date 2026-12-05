# Debt Collector Diary & Remarks Entry

## 1. Overview

The feature is one backend vertical slice in `Finnova.AccountsService` and one frontend feature family in `Finnova-UI`. The browser calls the shared Axios instance. The gateway rewrites `/api/ua/api/debt-collector-diary` to `/api/debt-collector-diary` on `accounts-cluster`. The AccountsService controller sends MediatR requests. Handlers use scope-aware repositories and source ports, then map to contracts.

```text
React pages and hooks
  -> debtCollectorDiary.service.ts -> src/services/api.ts
  -> /api/ua/api/debt-collector-diary/**
  -> YARP accounts-cluster
  -> DebtCollectorDiaryController
  -> MediatR handlers and validators
  -> repositories / source ports / DNC adapter
  -> FinnovaDbContext and existing loan-account, receipt, demand, user-access data
```

One `DebtCollectorRemark` row is the source of truth. Outbox, inbox, and query are filtered projections; there are no duplicate delivery rows. A submitted remark becomes `Delivered` in the same owner transaction, so the inbox is a database view rather than an external message broker. Drafts are not numbered or delivered. The explicit lifecycle and all baseline values are in requirements D1–D13.

This design does not create application source files. `tasks.md` contains the implementation instructions and source blocks.

## 2. Reused and new elements

### Reused backend elements

| Existing element | Use |
| --- | --- |
| `Finnova.Repository.Context.FinnovaDbContext` | DbSets, transaction boundary for owner writes, assembly-scanned configurations. |
| `LoanAccount` and `ILoanAccountRepository` patterns | Authoritative account lookup and account/branch/LOB validation. |
| `ReceiptChequeDetail` and receipt reference repositories | Cheque candidate adapter after the D2 check. |
| Demand/billing repositories | ODI reader adapter after the D3 check. |
| Numbering `INumberingSchemeRepository` and `NumberScope` | `DebtCollectorNumberIssuer`; DNC owns formatting and sequence. |
| `UserAccount`, `Location`, `UserBranchAssociation`, `UserAccessAssignment` | Active selector data and server-side scope predicates. |
| `PaginatedResponse<T>` | Every list/history response. |
| MediatR, FluentValidation, repository DI, `AddFinnovaServices` assembly scan | CQRS and validation. |
| `ExceptionHandlingMiddleware` | Add typed feature exceptions and stable ProblemDetails branches. |
| JWT role claims and the existing policy style | Coarse endpoint authorization. Handler/repository checks enforce row scope. |

### New backend elements

- `DebtCollectorDiary`, `DebtCollectorRemark`, `DebtCollectorRemarkHistory`, and `DebtCollectorIdempotencyRecord` entities.
- `DiaryStatus`, `RemarkStatus`, `RemarkVisibility`, and `DiaryHistoryAction` enums.
- Contract records, query filters, source result records, and `DebtCollectorActor`.
- Scope-aware repositories with no controller-facing `IQueryable`.
- `IDebtCollectorNumberIssuer`, `IOdiReader`, `ISoaLinkProvider`, `IChequeReader`, and idempotency repository ports.
- Rules, validators, handlers, mapper, typed exceptions, controller, policies, and gateway alias.

### Reused frontend elements

- `src/services/api.ts`, which already attaches `finnova_token` and handles common 401/403/409/timeout toasts.
- Existing interface/real/mock/toggle service structure.
- MUI `TextField`, `Select`, `Autocomplete`, `DataGrid`, `Dialog`, loading and alert conventions.
- `PermissionsContext` and `useScreenPermissions`.
- Static `App.tsx` routes and `Layout.tsx` menu arrays.
- Vitest and React Testing Library.

### New frontend elements

- `src/models/debtCollectorDiary.model.ts`.
- Interface, real, mock, and toggle service modules.
- Permission gate, diary entry page, outbox, inbox, query, detail/history page, and tests.

## 3. Requirements coverage map

| Requirement | Implementation location |
| --- | --- |
| R1/R2 diary and fields | `CreateDiaryCommand`, `GetDiaryPrerequisitesQuery`, source adapters, diary entity/config, entry page. |
| R3 DNC | `DebtCollectorNumberIssuer`, DNC document constants, unique indexes, numbering exception branch, tests for gap/failure. |
| R4 lifecycle | `RemarkStatus`, draft/submit/read/close commands, transition rule, history rows, lifecycle tests. |
| R5 visibility/content | `RemarkVisibility`, `DebtCollectorVisibilityRules`, repository predicate, confidential policy, field validators, redaction tests. |
| R6 outbox/inbox | `GetOutboxQuery`, `GetInboxQuery`, sender/recipient/assignee predicates, paginated UI grids. |
| R7 query/detail/history | `SearchQuery`, detail/history handlers, `PaginatedResponse<T>`, stable sort and scope tests. |
| R8 assignment/follow-up | mutation handlers, row-version check, history, UI dialogs. |
| R9 authorization | concrete role policies in `Program.cs`, `DebtCollectorActorReader`, scope repository predicates, UI program keys. |
| R10 errors | `DebtCollectorException`, middleware branches, Axios-compatible `code`/`message` response. |
| R11 UI | page/service/permission tasks and RTL tests. |
| R12 quality constraint | backend and frontend test tasks; this authoring step runs neither. |

## 4. Data model

All IDs are `Guid`; all timestamps are UTC; business dates use `DateOnly` and are validated against `Asia/Kolkata`. Snapshot fields are display-only and never authorization sources.

### DebtCollectorDiary

| Field | Type | Constraint |
| --- | --- | --- |
| `Id` | `Guid` | PK. |
| `DiaryNumber` | `string` | Required, max 100, unique, DNC. |
| `DiaryDate` | `DateOnly` | Required. |
| `BranchId` | `Guid` | Required FK to `Location`, restricted delete. |
| `LineOfBusinessId` | `Guid` | Required, copied from account after scope validation. |
| `CollectorUserId` | `Guid` | Required FK to `UserAccount`, restricted delete. |
| `AccountId` | `Guid` | Required FK to `LoanAccount`, restricted delete. |
| `AccountNumberSnapshot` | `string` | Required, max 100. |
| `CustomerDisplaySnapshot` | `string` | Required, max 300. |
| `ChequeId` | `Guid?` | Optional external FK validated by `IChequeReader`; restricted/no cascade. |
| `OdiSourceReference`/`OdiAmount`/`OdiAsOfUtc` | `string?`/`decimal?`/`DateTime?` | Server-only snapshot from `IOdiReader`. |
| `SoaReference`/`SoaRoute` | `string?` | Server-only provider output, max 200/500. |
| `Status` | `DiaryStatus` | Always `Open` after create in baseline. |
| `CreatedByUserId`/`CreatedAtUtc`/`UpdatedAtUtc` | `Guid`/`DateTime`/`DateTime` | Actor and server timestamps. |
| `RowVersion` | `byte[]` | SQL rowversion. |

### DebtCollectorRemark

| Field | Type | Constraint |
| --- | --- | --- |
| `Id` | `Guid` | PK. |
| `ReferenceNumber` | `string?` | Null only for draft; unique when present. |
| `DiaryId`/`AccountId` | `Guid` | Restricted FKs to diary/loan account. |
| `SenderUserId`/`RecipientUserId`/`AssignedUserId` | `Guid`/`Guid`/`Guid?` | Active users; recipient required; assignee defaults to recipient. |
| `Visibility` | `RemarkVisibility` | `General` or `Confidential`. |
| `Text`/`FollowUpNote` | `string`/`string?` | 1–4,000 / 0–1,000 after trim. |
| `Status` | `RemarkStatus` | Draft, Delivered, Read, Closed only. |
| `FollowUpDate` | `DateOnly?` | No earlier than India current date. |
| `CreatedAtUtc`, `SubmittedAtUtc`, `ReadAtUtc`, `ClosedAtUtc`, `UpdatedAtUtc` | `DateTime?` | Server-controlled. |
| `RowVersion` | `byte[]` | SQL rowversion. |

### History and idempotency

`DebtCollectorRemarkHistory` has `Id`, `DiaryId` (required FK restrict), `RemarkId` (optional FK restrict), `Action`, actor, previous/new status, previous/new assignee, follow-up date, visibility, diary/reference safe snapshots, correlation ID, and occurrence time. It never stores text, cheque numbers, ODI payloads, SOA payloads, or raw request JSON.

`DebtCollectorIdempotencyRecord` has `Id`, `ActorUserId`, `Operation` (`CreateDiary`, `SaveRemarkDraft`, `SubmitRemark`, `MarkRemarkRead`, `CloseRemark`), `ClientRequestId`, `PayloadHash`, `OwnerId`, `ResponseJson`, `CreatedAtUtc`, `ExpiresAtUtc`, and `FailedAtUtc?`. A unique index covers actor, operation, and client key. Payload hash is SHA-256 over canonical JSON written by the handler. The record is deleted/archived after 90 days by the existing operational cleanup process; no new worker is added in this feature.

### Relationships and delete policy

- Diary -> loan account, branch, collector: required restricted foreign keys.
- Remark -> diary and loan account: required restricted foreign keys.
- History -> diary and optional remark: restricted foreign keys. History cannot become an orphan by deleting a remark.
- Idempotency -> owner IDs are external scalar references, not cascade relationships; cleanup never deletes a live owner.
- Cheque is validated through the adapter because the exact receipt navigation is an existing reference boundary, not copied into the new aggregate.

## 5. Contracts and API

### Shared actor and response contracts

```csharp
public sealed record DebtCollectorActor(Guid UserId, bool IsSystemAdmin, bool CanReadConfidential);
public sealed record DiaryPrerequisitesResponse(
    IReadOnlyList<LookupItem> Branches,
    IReadOnlyList<LookupItem> Collectors,
    IReadOnlyList<AccountLookupItem> Accounts,
    bool DncDiaryReady,
    bool DncRemarkReady,
    bool OdiReady,
    bool SoaReady);
public sealed record LookupItem(Guid Id, string Code, string Name);
public sealed record AccountLookupItem(Guid Id, string AccountNumber, string CustomerName, Guid BranchId, Guid LineOfBusinessId, string Status);
public sealed record OdiSnapshot(decimal Amount, string SourceReference, DateTime AsOfUtc);
public sealed record SoaSnapshot(string Reference, string Route);
public sealed record ChequeSnapshot(Guid Id, string InstrumentNumber, DateOnly InstrumentDate, decimal Amount);
```

### Request contracts

```csharp
public sealed record CreateDiaryRequest(
    DateOnly DiaryDate, Guid BranchId, Guid CollectorUserId, Guid AccountId,
    Guid? ChequeId, string ClientRequestId);
public sealed record SaveRemarkDraftRequest(
    Guid RecipientUserId, Guid? AssignedUserId, RemarkVisibility Visibility,
    string Text, DateOnly? FollowUpDate, string? FollowUpNote,
    string ClientRequestId, string? RowVersion);
public sealed record SubmitRemarkRequest(
    Guid? DraftId, Guid RecipientUserId, Guid? AssignedUserId,
    RemarkVisibility Visibility, string Text, DateOnly? FollowUpDate,
    string? FollowUpNote, string ClientRequestId, string? RowVersion);
public sealed record RowVersionRequest(string RowVersion, string ClientRequestId);
public sealed record AssignmentRequest(Guid? AssignedUserId, string RowVersion, string ClientRequestId);
public sealed record FollowUpRequest(DateOnly? FollowUpDate, string? FollowUpNote, string RowVersion, string ClientRequestId);
public sealed record DiaryRemarksQuery(
    string? DiaryNumber, string? ReferenceNumber, string? AccountNumber,
    Guid? BranchId, Guid? SenderUserId, Guid? RecipientUserId, Guid? AssignedUserId,
    RemarkVisibility? Visibility, RemarkStatus? Status, DateOnly? FromDate,
    DateOnly? ToDate, int Page = 1, int PageSize = 25);
```

The nested remark body deliberately has no `DiaryId`; the diary is only the route resource. The controller passes the route ID to the command, eliminating duplicate identity fields.

### Response contracts

```csharp
public sealed record DiaryListItemResponse(Guid Id, string DiaryNumber, DateOnly DiaryDate,
    string BranchName, string CollectorName, string AccountNumber, string CustomerDisplay,
    DiaryStatus Status, DateTime CreatedAtUtc, string RowVersion);
public sealed record RemarkListItemResponse(Guid Id, string? ReferenceNumber, Guid DiaryId,
    string DiaryNumber, string AccountNumber, string SenderName, string RecipientName,
    string? AssignedUserName, RemarkVisibility Visibility, RemarkStatus Status,
    DateOnly? FollowUpDate, DateTime CreatedAtUtc, DateTime? SubmittedAtUtc,
    DateTime? ReadAtUtc, DateTime? ClosedAtUtc, string RowVersion);
public sealed record HistoryItemResponse(Guid Id, DiaryHistoryAction Action,
    string ActorName, RemarkStatus? FromStatus, RemarkStatus? ToStatus,
    DateOnly? FollowUpDate, DateTime OccurredAtUtc);
public sealed record RemarkDetailResponse(Guid Id, string? ReferenceNumber, Guid DiaryId,
    string DiaryNumber, string AccountNumber, string CustomerDisplay, string Text,
    RemarkVisibility Visibility, RemarkStatus Status, string SenderName, string RecipientName,
    string? AssignedUserName, DateOnly? FollowUpDate, string? FollowUpNote,
    DateTime CreatedAtUtc, DateTime? SubmittedAtUtc, DateTime? ReadAtUtc,
    DateTime? ClosedAtUtc, IReadOnlyList<HistoryItemResponse> History, string RowVersion);
```

`DiaryDetailResponse` contains the diary fields, `OdiSnapshot?`, `SoaSnapshot?`, optional `ChequeSnapshot?`, remarks, and history. Query/list routes use `PaginatedResponse<T>` from `Finnova.Models.Contracts.Common`.

### API routes

| Method and route | Policy | Handler |
| --- | --- | --- |
| `GET /api/debt-collector-diary/prerequisites` | `DebtCollectorDiaryQuery` | `GetDiaryPrerequisitesQuery` |
| `POST /api/debt-collector-diary` | `DebtCollectorDiaryCreate` | `CreateDiaryCommand` |
| `GET /api/debt-collector-diary/{id}` | `DebtCollectorDiaryQuery` | `GetDiaryQuery` |
| `POST /api/debt-collector-diary/{id}/remarks/draft` | `DebtCollectorRemarkCreate` | `SaveRemarkDraftCommand` |
| `POST /api/debt-collector-diary/{id}/remarks` | `DebtCollectorRemarkCreate` | `SubmitRemarkCommand` |
| `GET /api/debt-collector-diary/outbox` | `DebtCollectorRemarkQuery` | `GetOutboxQuery` |
| `GET /api/debt-collector-diary/inbox` | `DebtCollectorRemarkQuery` | `GetInboxQuery` |
| `GET /api/debt-collector-diary/query` | `DebtCollectorRemarkQuery` | `SearchRemarksQuery` |
| `GET /api/debt-collector-diary/remarks/{id}` | `DebtCollectorRemarkQuery` | `GetRemarkQuery` |
| `GET /api/debt-collector-diary/remarks/{id}/history` | `DebtCollectorRemarkQuery` | `GetHistoryQuery` |
| `POST /api/debt-collector-diary/remarks/{id}/read` | `DebtCollectorRemarkModify` | `MarkRemarkReadCommand` |
| `POST /api/debt-collector-diary/remarks/{id}/close` | `DebtCollectorRemarkModify` | `CloseRemarkCommand` |
| `PUT /api/debt-collector-diary/remarks/{id}/assignment` | `DebtCollectorRemarkModify` | `AssignRemarkCommand` |
| `PUT /api/debt-collector-diary/remarks/{id}/follow-up` | `DebtCollectorRemarkModify` | `SetFollowUpCommand` |

The `GET /prerequisites` route is explicitly part of the controller and contract; it is not an undocumented UI call.

## 6. Components and interfaces

### Backend ports

```csharp
public interface IDebtCollectorNumberIssuer
{
    Task<string> IssueAsync(string documentType, Guid branchId, CancellationToken ct);
}
public interface IOdiReader
{
    Task<OdiSnapshot?> ReadAsync(Guid accountId, DateOnly asOfDate, CancellationToken ct);
}
public interface ISoaLinkProvider
{
    Task<SoaSnapshot?> GetAsync(Guid accountId, CancellationToken ct);
}
public interface IChequeReader
{
    Task<ChequeSnapshot?> GetForAccountAsync(Guid chequeId, Guid accountId, Guid actorId, CancellationToken ct);
}
public interface IDebtCollectorScopeReader
{
    Task<bool> CanUseBranchAsync(Guid actorId, Guid branchId, CancellationToken ct);
    Task<LoanAccount?> GetAccountAsync(Guid actorId, Guid accountId, CancellationToken ct);
    Task<bool> CanUseCollectorAsync(Guid actorId, Guid collectorId, Guid branchId, Guid lobId, CancellationToken ct);
    Task<bool> CanAssignAsync(Guid actorId, Guid targetUserId, Guid branchId, Guid lobId, CancellationToken ct);
    Task<IReadOnlyList<LookupItem>> GetBranchesAsync(Guid actorId, CancellationToken ct);
}
```

`DebtCollectorNumberIssuer` is an adapter over the existing `INumberingSchemeRepository.IssueNextAsync(documentType, NumberScope.Branch, branchId, utcNow, ct)` and `NumberFormatter` path. It does not invent `IDocumentNumberIssuer`, `AccessScope`, or a second DNC transaction. The adapter is called only after source validation. DNC's transaction commits the sequence; owner creation then runs in a `FinnovaDbContext` transaction. A number gap is a documented D5 tradeoff.

### Repositories

`IDebtCollectorDiaryRepository` exposes `AddAsync`, `GetScopedAsync`, `SaveChangesAsync`, and `GetPagedAsync`; `IDebtCollectorRemarkRepository` exposes add, draft lookup, scoped detail, outbox, inbox, query, mutable update, and save methods; `IDebtCollectorHistoryRepository` exposes append and paged scoped read; `IDebtCollectorIdempotencyRepository` exposes `FindAsync`, `AddAsync`, and `SaveChangesAsync`. Each read accepts `DebtCollectorActor` and applies branch/LOB plus confidential predicates before projection. Repositories return entities to handlers only when the handler needs tracked mutation, and return list projections for read routes.

### CQRS behavior

- Create diary: validate actor/scope and sources, reserve DNC number, begin owner transaction, add diary/history/idempotency, save, commit, map.
- Save draft: validate diary/scope, no DNC, begin transaction, add or update draft, history only on creation/update, idempotency.
- Submit: validate draft or new body, reserve DNC, begin transaction, add/update remark as `Delivered`, append both submit/deliver history, idempotency.
- Read/close/assign/follow-up: load tracked scoped row, validate transition and row version, mutate plus history in one transaction, commit.
- Lists and details: query with actor predicates and project only allowed fields. Confidential text is selected only after `CanReadConfidential` is true.

### Frontend components

- `DebtCollectorPermissionGate`: calls `useScreenPermissions` and renders a `Navigate` to `/dashboard` when the requested action is false. It fails closed while permission data is loading.
- `DebtCollectorDiaryEntry`: loads prerequisites, keeps form state with `useState`, submits create/draft/remark requests, and displays server numbers.
- `DebtCollectorRemarkOutbox` and `DebtCollectorRemarkInbox`: load paginated rows, render MUI DataGrid, and open detail without putting text in the URL.
- `DebtCollectorRemarkQuery`: controls filters and opens detail/history.
- `DebtCollectorDiaryDetail`: displays account/source summaries, remarks, history, assignment, follow-up, read, and close actions according to permission flags.
- `debtCollectorDiary.service.ts`: selects mock or real implementation using `VITE_USE_MOCK_API` and no ad-hoc Axios instance.

## 7. Authorization and data protection

`Program.cs` adds policies with real existing role semantics:

- Create: authenticated and one of `BranchCollectionOfficer`, `Operations`, `Accounts`, or `SystemAdmin`.
- Query: the same roles plus `BranchManager`.
- Modify: `BranchCollectionOfficer`, `BranchManager`, `Operations`, or `SystemAdmin`.
- Confidential: `BranchManager`, `Operations`, or `SystemAdmin`.

The controller applies `DebtCollectorRemarkConfidentialRead` alongside the normal query policy on read routes. This is a coarse endpoint policy that permits the same authenticated collections/query roles; it prevents an unapproved endpoint from bypassing the feature authorization boundary. The handler and repository perform the row-level confidential check: only `BranchManager`, `Operations`, and `SystemAdmin` set `CanReadConfidential`, so a `BranchCollectionOfficer` can query general rows but receives no confidential row/text. The scope reader joins `UserBranchAssociation` by actor and `LineOfBusinessId`, treats `IsAll` as all branches for that LOB, and validates active `Location`/`UserAccount` rows. It never trusts a branch ID supplied only as a filter.

The frontend uses exact constants `DebtCollectorDiary` and `DebtCollectorRemarks` at the route and action boundary. Layout filters the static menu arrays with `useScreenPermissions(...).canQuery`; the page gate checks add/modify/query separately. Missing catalog rows are inaccessible, which makes catalog seeding a prerequisite rather than an accidental allow.

## 8. Error handling

Create `DebtCollectorException(string Code, int StatusCode, string Message)` under `Finnova.Models.Domain.Exceptions`. It accepts only the stable codes in R10. Add an exact `DebtCollectorException dc => (dc.StatusCode, dc.Code, dc.Message)` arm to `ExceptionHandlingMiddleware` before the fallback. FluentValidation remains HTTP 400 and is mapped to `ERR-DC-VALIDATION` for the feature path. Unauthorized role failures remain ASP.NET Core 403; scoped absence is returned as `ERR-DC-NOT-FOUND` without confirming existence. The JSON shape remains `ProblemDetails` with `code`, `message`, and `correlationId`, which the shared Axios interceptor already reads.

Source failures map as follows: no configured source or inactive prerequisite is 422 `ERR-DC-PREREQUISITE`; DNC unavailable is 503 `ERR-DC-NUMBERING`; duplicate key/different payload is 409 `ERR-DC-IDEMPOTENCY`; invalid transition or stale row version is 409 with the corresponding code; scoped missing data is 404.

## 9. Design decisions and tradeoffs

- **Single owner row:** avoids text and state divergence between inbox and outbox; a query adds predicates but no synchronization job.
- **LoanAccount link:** matches the existing collection/account host and avoids generic-account ambiguity. D1 keeps the change reversible before migration.
- **Source ports:** ODI, SOA, and cheque adapters isolate uncertain source schemas and prevent duplicate ledgers. They are required ports, not empty TODOs; each has a result type and failure rule.
- **DNC gap policy:** the existing DNC repository commits its serializable sequence transaction independently. Rewriting DNC for a cross-aggregate transaction is riskier than accepting documented gaps. The owner record is still atomic and never exposed without persistence.
- **Idempotency:** actor + operation + client key + payload hash prevents duplicate owners and makes retry semantics explicit. Response JSON is stored only for the configured 90-day period.
- **No delete/cancel:** these actions would conflict with append-only history and are outside the baseline. A later ticket must add explicit transitions and retention rules.
- **Server-side filtering:** all list, count, detail, and history queries apply scope; UI filters are convenience only.
- **Fail-closed permissions:** exact catalog keys are seeded/confirmed before routes appear; backend roles remain authoritative.

## 10. Implementation-ordered task list

1. Accept D1–D13 and the screenshot matrix; do not proceed on rejected decisions.
2. Create enums, four entities, and typed feature exception.
3. Create all shared contracts, query/filter records, source results, and actor record.
4. Create EF configurations and idempotency constraints; modify the actual `Finnova.Repository/Context/FinnovaDbContext.cs`; generate the migration with the documented command after the gate.
5. Create source ports/adapters, scope-aware repositories, DNC adapter, idempotency repository, and register them in the existing DI files.
6. Create pure rules, validators, mappers, actor claim reader, and MediatR commands/queries/handlers with owner transaction boundaries.
7. Modify `Finnova.AccountsService/Program.cs` policies and create the controller; modify middleware with the typed exception branch.
8. Modify `Finnova.ApiGateway/appsettings.json` using the exact alias snippet.
9. Create backend unit/property/integration/authorization/concurrency tests.
10. Create frontend model, service interface, real/mock/toggle files and permission gate.
11. Create frontend pages and tests; modify `App.tsx` and `Layout.tsx` with exact import/route/menu snippets.
12. In the separate implementation workflow, run `dotnet build`, `dotnet test`, `npm run build`, and `npm test`; this documents-only step does not run them.
