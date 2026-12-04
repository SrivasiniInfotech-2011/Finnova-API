# Design Document

## Overview

This design defines a documents-only implementation plan for Debt Collector Diary & Remarks Entry. It covers the backend API repository and the React frontend repository without changing either application in this authoring step.

The proposed runtime shape is:

```text
Finnova-UI
   | shared Axios, JWT
   v
Finnova.ApiGateway
   | /api/ua/api/debt-collector-diary/** alias
   v
Finnova.AccountsService
   | MediatR commands/queries, scope filters, authorization
   +-- Finnova.Service
   +-- Finnova.Repository
   +-- Finnova.Models
   |
   +-- existing LoanAccount, Customer, Branch/Location, LOB, Receipt, Demand data
   +-- existing DNC number issuance
```

`Finnova.AccountsService` is the recommended host because the repository already places LoanAccount, demand, receipt, and account operations there. This is an assumption, not an authorization to create a new host. If architecture confirms another host, the controller, policy registration, DI, and gateway route tasks must be moved together.

The feature uses one diary/remark model and exposes different projections of it:

- Diary entry: create and view the collection context.
- Remarks outbox: submitted remarks sent by the current user.
- Remarks inbox: remarks addressed or assigned to the current user.
- Remarks query: authorized cross-record search.
- Detail/history: one scope-checked view with append-only events.

A submitted remark is not copied into separate outbox and inbox tables. The owner record is stored once, and outbox/inbox are filtered views. This avoids divergent text, delivery state, and history. The design does not add an email or message-broker delivery path.

## Scope and unresolved product decisions

The requirements document records all unresolved behavior as assumptions or open decisions. Implementation must stop at the task that depends on an unresolved decision. In particular, code must not silently choose:

- `LoanAccount` versus generic `Account` as the authoritative account.
- `ReceiptChequeDetail` versus a new debt-collection cheque aggregate.
- ODI source and editability.
- SOA route or generation behavior.
- DNC document types and format.
- Draft, submit, delivery, acknowledgement, reassignment, follow-up, completion, cancellation, and delete transitions.
- Single versus multiple recipients.
- Roles allowed to read confidential remarks.
- Exact screenshot labels, field order, buttons, tabs, and routes.

The task file gives a concrete shape with explicit `TODO-CONFIRM` markers where these decisions are required. Those markers are implementation blockers, not defaults.

## Reused versus new

### Reused backend elements

| Existing element | Use |
| --- | --- |
| `LoanAccount` and its repository/query patterns | Account lookup and account link, subject to A1 confirmation. |
| Customer, Branch/Location, LineOfBusiness, UserAccount and access-assignment entities | Scope-filtered selectors and display snapshots. |
| `ReceiptChequeDetail` | Candidate cheque link only after A11 is confirmed. |
| Demand/Billing records | Candidate read-only ODI source only after A9 is confirmed. |
| DNC `NumberingScheme` and issue-number handler | Diary/reference number allocation after A2 is confirmed. |
| `FinnovaDbContext` and EF configurations | New DbSets, mappings, indexes, and transaction support. |
| MediatR, FluentValidation, repository DI, exception middleware | CQRS, validation, dependency injection, and error mapping. |
| JWT policies, branch/LOB assignment records, and claims | Server-side authorization and scope filtering. |
| Existing row-version and pagination contracts | Concurrency and list endpoints. |
| API gateway YARP alias routes | Browser-to-AccountsService routing. |

### New backend elements

- Diary/remark entities, enums, EF configurations, and indexes.
- Diary/remark request and response contracts.
- Repository interfaces and scope-aware implementations.
- Pure visibility, lifecycle, assignment, follow-up, and validation rules.
- MediatR commands and queries for creation, submit, inbox, outbox, query, detail/history, assignment, follow-up, and only approved transitions.
- AccountsService controller and named policies.
- DNC adapter calls for the two approved document types.
- Audit events that never store confidential text in logs.
- Unit, property, integration, and authorization tests.

### Reused frontend elements

- `src/services/api.ts` shared Axios instance and centralized error/toast behavior.
- Existing model, service interface, real implementation, mock implementation, and toggle conventions.
- MUI forms, `DataGrid`, dialogs, loading/error states, and date controls.
- `useScreenPermissions`, `PermissionsContext`, and navigation permission patterns.
- Existing lookup and account services where their response contracts are sufficient.
- `App.tsx` route registration and `Layout.tsx` navigation.
- Vitest and React Testing Library setup.

### New frontend elements

- Debt collector diary/remark models and service family.
- Diary entry form, outbox page, inbox page, query page, detail/history drawer or page, and approved dialogs.
- Permission-gated routes and navigation items.
- Mock data containing English-only, non-sensitive values.
- Component and service tests.

## Requirements coverage map

| Requirement | Design coverage |
| --- | --- |
| R1 Create diary | `CreateDiaryCommand`, `Diary` aggregate, scoped selectors, transaction, audit. |
| R2 Numbering | `IDocumentNumberIssuer` adapter over DNC; owner-row uniqueness; confirmed DNC settings. |
| R3 Prerequisites | `GetDiaryPrerequisitesQuery`, branch/user/account selectors, server-side scope checks. |
| R4 Account/cheque | `AccountReference` projection; confirmed account aggregate adapter; confirmed cheque adapter. |
| R5 ODI/SOA | `IOdiReader` and `ISoaLinkProvider` seams with explicit unavailable behavior; no duplicate ledger. |
| R6 Remark submission | `SubmitRemarkCommand`, visibility enum, immutable text after submit, audit. |
| R7 Outbox | `GetRemarksOutboxQuery`, owner/sender filter, deterministic pagination. |
| R8 Inbox | `GetRemarksInboxQuery`, recipient/assignee filter, permission and scope enforcement. |
| R9 Query/history | `SearchDiaryRemarksQuery`, `GetDiaryHistoryQuery`, safe projections, append-only events. |
| R10 Assignment/follow-up | `AssignRemarkCommand`, `SetFollowUpCommand`, concurrency and audit. |
| R11 Validation/concurrency | FluentValidation, pure rules, row version, transaction boundaries. |
| R12 Security | named policies, repository scope predicates, confidential authorization, redaction. |
| R13 Frontend | service family, MUI pages/forms, permission gating, explicit screenshot matrix blocker. |
| R14 API/gateway | AccountsService controller and `/api/ua/api/debt-collector-diary` alias. |
| R15 Tests | unit/property/integration and Vitest/RTL task sections. |
| R16 Open decisions | `TODO-CONFIRM` gates and decision register task. |

## Domain model

The following model is deliberately normalized around one remark record. Names and enum members are proposed English names and must be reconciled with approved terminology before code is committed.

### `DebtCollectorDiary`

| Field | Type | Rule |
| --- | --- | --- |
| `Id` | `Guid` | Primary key. |
| `DiaryNumber` | `string` | DNC-issued, unique, immutable after creation. |
| `DiaryDate` | `DateOnly` | Business date under confirmed India date rule. |
| `BranchId` | `Guid` | Required; scope checked. |
| `LineOfBusinessId` | `Guid?` | Required when account/branch model requires it. |
| `CollectorUserId` | `Guid` | Creator/collector selection after eligibility check. |
| `AccountId` | `Guid` | `LoanAccount` link unless A1 changes. |
| `AccountNumberSnapshot` | `string` | Display snapshot, never the authorization source. |
| `CustomerDisplaySnapshot` | `string` | English display snapshot. |
| `ChequeId` | `Guid?` | Candidate receipt cheque link; blocked by A11 until confirmed. |
| `OdiSourceReference` | `string?` | Source identifier, not a client-provided amount. |
| `OdiAmount` | `decimal?` | Read-only source value when approved. |
| `OdiAsOfUtc` | `DateTime?` | Source timestamp. |
| `SoaReference` | `string?` | Stored reference only if SOA decision permits it. |
| `SoaUrl` | `string?` | Only a server-generated/approved route; do not accept arbitrary URLs. |
| `Status` | `DiaryStatus` | Proposed values: `Draft`, `Open`, `Closed`, `Cancelled`; exact state machine open. |
| `CreatedByUserId` | `Guid` | Derived from JWT. |
| `CreatedAtUtc`/`UpdatedAtUtc` | `DateTime` | UTC. |
| `RowVersion` | `byte[]` | Optimistic concurrency. |

### `DebtCollectorRemark`

| Field | Type | Rule |
| --- | --- | --- |
| `Id` | `Guid` | Primary key. |
| `ReferenceNumber` | `string` | DNC-issued on approved allocation point. |
| `DiaryId` | `Guid` | Required. |
| `AccountId` | `Guid` | Required when account-linked remarks are approved. |
| `SenderUserId` | `Guid` | Derived from JWT. |
| `RecipientUserId` | `Guid` | One recipient in the proposed first version; multiple recipients open. |
| `AssignedUserId` | `Guid?` | Current responsible user. |
| `Visibility` | `RemarkVisibility` | `General` or `Confidential`. |
| `Text` | `string` | Trimmed, length bounded, immutable after submit. |
| `Status` | `RemarkStatus` | Proposed values: `Draft`, `Submitted`, `Delivered`, `Read`, `Acknowledged`, `Closed`, `Cancelled`; exact transitions open. |
| `FollowUpDate` | `DateOnly?` | Validated against approved business-date rule. |
| `FollowUpNote` | `string?` | English, length bounded, no sensitive logging. |
| `SubmittedAtUtc` | `DateTime?` | Set by server. |
| `ReadAtUtc`/`AcknowledgedAtUtc` | `DateTime?` | Only if those transitions are approved. |
| `CreatedAtUtc`/`UpdatedAtUtc` | `DateTime` | UTC. |
| `RowVersion` | `byte[]` | Optimistic concurrency. |

### `DebtCollectorRemarkHistory`

Append-only row with `Id`, `DiaryId`, `RemarkId?`, `Action`, `ActorUserId`, `FromStatus?`, `ToStatus?`, `FromAssigneeId?`, `ToAssigneeId?`, `FollowUpDate?`, `Visibility`, safe reference values, `OccurredAtUtc`, and `CorrelationId`. It must not store confidential remark text, PAN/Aadhaar, credentials, or arbitrary client payloads.

### Enums

```csharp
public enum RemarkVisibility { General = 0, Confidential = 1 }
public enum DiaryStatus { Draft = 0, Open = 1, Closed = 2, Cancelled = 3 }
public enum RemarkStatus { Draft = 0, Submitted = 1, Delivered = 2, Read = 3, Acknowledged = 4, Closed = 5, Cancelled = 6 }
public enum DiaryHistoryAction { Created, Updated, RemarkSubmitted, Delivered, Read, Acknowledged, Assigned, FollowUpChanged, Closed, Cancelled }
```

If the confirmed lifecycle has fewer states, remove unused enum members rather than persisting states that no handler can reach.

## Persistence and relationships

Add EF mappings under the existing `Finnova.Repository/Configuration` convention and DbSets to `FinnovaDbContext`:

- `DebtCollectorDiaries` -> `debt_collector_diaries`.
- `DebtCollectorRemarks` -> `debt_collector_remarks`.
- `DebtCollectorRemarkHistories` -> `debt_collector_remark_histories`.

Recommended constraints:

- Unique index on `DiaryNumber` and `ReferenceNumber`.
- Indexes on `(AccountId, DiaryDate)`, `(BranchId, DiaryDate)`, `(CollectorUserId, CreatedAtUtc)`, `(RecipientUserId, Status, CreatedAtUtc)`, `(SenderUserId, Status, CreatedAtUtc)`, and `(Visibility, CreatedAtUtc)`.
- Foreign keys to diary and remark with restrict/delete behavior that preserves history.
- SQL decimal precision matching existing monetary fields.
- Maximum string lengths enforced in EF and FluentValidation.
- RowVersion configured using the existing SQL Server row-version convention.

The migration task must be generated only after A1, A2, A9, A10, and A11 are confirmed. A migration command belongs in `tasks.md`, but this authoring step does not run it.

## Contracts

Proposed contracts use records in `Finnova.Models/Contracts/DebtCollectorDiary` and follow existing pagination/error conventions.

```csharp
public sealed record CreateDiaryRequest(
    DateOnly DiaryDate,
    Guid BranchId,
    Guid? LineOfBusinessId,
    Guid CollectorUserId,
    Guid AccountId,
    Guid? ChequeId,
    string? SoaReference,
    string? ClientRequestId);

public sealed record SubmitRemarkRequest(
    Guid DiaryId,
    Guid RecipientUserId,
    Guid? AssignedUserId,
    RemarkVisibility Visibility,
    string Text,
    DateOnly? FollowUpDate,
    string? FollowUpNote,
    string? ClientRequestId,
    string RowVersion);

public sealed record UpdateAssignmentRequest(Guid? AssignedUserId, string RowVersion);
public sealed record SetFollowUpRequest(DateOnly? FollowUpDate, string? FollowUpNote, string RowVersion);

public sealed record DiaryListItemResponse(
    Guid Id, string DiaryNumber, DateOnly DiaryDate, string BranchName,
    string CollectorName, string AccountNumber, string CustomerDisplay,
    DiaryStatus Status, DateTime CreatedAtUtc);

public sealed record DiaryDetailResponse(
    Guid Id, string DiaryNumber, DateOnly DiaryDate, string BranchName,
    string CollectorName, string AccountNumber, string CustomerDisplay,
    DiaryStatus Status, decimal? OdiAmount, DateTime? OdiAsOfUtc,
    string? SoaReference, string? SoaUrl, IReadOnlyList<RemarkListItemResponse> Remarks,
    IReadOnlyList<HistoryItemResponse> History, string RowVersion);

public sealed record RemarkListItemResponse(
    Guid Id, string ReferenceNumber, Guid DiaryId, string DiaryNumber,
    string AccountNumber, string SenderName, string RecipientName,
    string? AssignedUserName, RemarkVisibility Visibility, RemarkStatus Status,
    DateOnly? FollowUpDate, DateTime? SubmittedAtUtc, string RowVersion);

public sealed record RemarkDetailResponse(
    Guid Id, string ReferenceNumber, Guid DiaryId, string DiaryNumber,
    string AccountNumber, string CustomerDisplay, string Text,
    RemarkVisibility Visibility, RemarkStatus Status, string SenderName,
    string RecipientName, string? AssignedUserName, DateOnly? FollowUpDate,
    string? FollowUpNote, IReadOnlyList<HistoryItemResponse> History,
    string RowVersion);
```

The actual contract must be reduced or extended only by the approved field matrix. Do not expose raw account, cheque, ODI, or SOA data by copying entities into responses.

### API surface

| Verb | Route | Policy | Purpose |
| --- | --- | --- | --- |
| `GET` | `/api/debt-collector-diary/prerequisites` | `DebtCollectorDiaryCreate` | Branch/user/account/lookup data. |
| `POST` | `/api/debt-collector-diary` | `DebtCollectorDiaryCreate` | Create diary. |
| `GET` | `/api/debt-collector-diary/{id}` | `DebtCollectorDiaryQuery` | Detail, permitted account context, and history. |
| `POST` | `/api/debt-collector-diary/{id}/remarks` | `DebtCollectorRemarkCreate` | Submit or save a remark according to confirmed lifecycle. |
| `GET` | `/api/debt-collector-diary/outbox` | `DebtCollectorRemarkQuery` | Current user's outbox. |
| `GET` | `/api/debt-collector-diary/inbox` | `DebtCollectorRemarkQuery` | Current user's inbox. |
| `GET` | `/api/debt-collector-diary/query` | `DebtCollectorRemarkQuery` | Scope-filtered query. |
| `GET` | `/api/debt-collector-diary/remarks/{id}` | `DebtCollectorRemarkQuery` | Detail and history. |
| `PUT` | `/api/debt-collector-diary/remarks/{id}/assignment` | `DebtCollectorRemarkModify` | Assign/reassign if approved. |
| `PUT` | `/api/debt-collector-diary/remarks/{id}/follow-up` | `DebtCollectorRemarkModify` | Set/change follow-up if approved. |
| `POST` | `/api/debt-collector-diary/remarks/{id}/read` | `DebtCollectorRemarkAcknowledge` | Only if acknowledgement decision is approved. |

The controller should be thin: bind request, add authenticated actor and correlation ID, send MediatR request, and return the existing response types. It must not perform ad-hoc database queries or trust client actor/scope values.

## Backend components and interfaces

### Repository interfaces

- `IDebtCollectorDiaryRepository`: create, get scoped detail, query scoped diaries, and update mutable diary fields.
- `IDebtCollectorRemarkRepository`: create, get scoped detail, inbox, outbox, query, and update mutable lifecycle fields.
- `IDebtCollectorHistoryRepository`: append only and scoped history read.
- `IDebtCollectorScopeReader`: validates branch, LOB, account, collector, recipient, and cheque relationships.
- `IDocumentNumberIssuer`: issue an approved DNC document number within the current transaction boundary.
- `IOdiReader`: read ODI from the confirmed source and return source reference/value/as-of data.
- `ISoaLinkProvider`: return a server-approved SOA reference or unavailable result; no arbitrary URL pass-through.

Repositories must accept an `AccessScope` or authenticated actor context so every query includes branch/LOB and confidential predicates. A repository method that returns an unfiltered `IQueryable` to a controller is not acceptable.

### Service/CQRS slice

- `CreateDiaryCommand` + validator + handler.
- `GetDiaryPrerequisitesQuery` + handler.
- `GetDiaryByIdQuery` + handler.
- `SubmitRemarkCommand` + validator + handler.
- `GetRemarksOutboxQuery` + handler.
- `GetRemarksInboxQuery` + handler.
- `SearchDiaryRemarksQuery` + validator + handler.
- `GetRemarkByIdQuery` + handler.
- `AssignRemarkCommand` + validator + handler.
- `SetRemarkFollowUpCommand` + validator + handler.
- `MarkRemarkReadCommand` only after the lifecycle decision is approved.
- `RemarkVisibilityRules`, `DiaryLifecycleRules`, `RemarkLifecycleRules`, `AssignmentRules`, and `FollowUpRules` as small pure classes.

Handlers must place audit insertion in the same unit of work as the state mutation. DNC allocation must participate in the existing transaction approach or use a documented reservation/compensation strategy; a number that can be returned without an owner record is an unresolved failure mode.

## Authorization and data protection

Register named policies in `Finnova.AccountsService/Program.cs` using existing authentication and claims. Proposed policies are `DebtCollectorDiaryCreate`, `DebtCollectorRemarkCreate`, `DebtCollectorRemarkQuery`, `DebtCollectorRemarkModify`, and `DebtCollectorRemarkConfidentialRead`. Exact claim names must align with the existing policy catalog.

Authorization occurs at four layers:

1. Controller policy rejects unauthenticated or clearly unauthorized callers.
2. Handler checks the action-specific permission and authenticated actor.
3. Scope reader validates branch, LOB, account, user, and cheque relationships.
4. Repository predicates prevent unauthorized rows from entering a result set.

Confidential access is evaluated before selecting text and sensitive linked fields. For a denied detail request, the API should use the established not-found/forbidden convention without confirming that a confidential record exists. Logs contain IDs, action, result, and correlation ID only. They do not contain remark text, ODI payloads, cheque numbers, or raw identifiers whose logging is prohibited by platform policy.

## Error handling

Use existing exception handling middleware and error shape. Proposed stable codes are:

| Condition | Code/category | HTTP |
| --- | --- | --- |
| Invalid request | validation contract | 400 |
| Missing prerequisite | `DEBT_DIARY_PREREQUISITE` | 409 or 422 per existing convention |
| Not found within scope | existing not-found convention | 404 |
| Permission denied | existing authorization convention | 403 |
| DNC unavailable | `DEBT_DIARY_NUMBERING_UNAVAILABLE` | 409/503 per existing convention |
| Duplicate idempotency key with different payload | conflict convention | 409 |
| Stale row version | concurrency conflict convention | 409 |
| Invalid lifecycle transition | `DEBT_REMARK_INVALID_TRANSITION` | 409 |
| ODI/SOA source unavailable | `DEBT_DIARY_SOURCE_UNAVAILABLE` | 409 or 503 based on approved optionality |

Error messages are English and safe. They name the field or action, not confidential text or internal SQL/provider details.

## Frontend architecture

Create a feature service family following `demandProcessing` and `receipt` conventions:

- `src/models/debtCollectorDiary.model.ts`
- `src/services/interfaces/debtCollectorDiary.interface.ts`
- `src/services/real/debtCollectorDiary.real.ts`
- `src/services/mock/debtCollectorDiary.mock.ts`
- `src/services/debtCollectorDiary.service.ts` toggle module
- `src/pages/DebtCollectorDiary/DebtCollectorDiaryEntry.tsx`
- `src/pages/DebtCollectorDiary/DebtCollectorRemarkOutbox.tsx`
- `src/pages/DebtCollectorDiary/DebtCollectorRemarkInbox.tsx`
- `src/pages/DebtCollectorDiary/DebtCollectorRemarkQuery.tsx`
- `src/pages/DebtCollectorDiary/DebtCollectorDiaryDetail.tsx`

The page components use MUI and existing shared components. They must not create a new Axios client or state-management library. Use local React state and callbacks for form, list, loading, and dialog state. Keep confidential text out of URL query strings and browser logs.

The service interface should expose methods corresponding to the approved API surface. Real methods call the shared Axios instance with `/debt-collector-diary` paths. Mock methods use deterministic English-only records, validate the same required fields, and never use real personal or account data.

Route and navigation names are blocked on the screenshot/permission decision. Once approved, register routes in `App.tsx`, navigation entries in `Layout.tsx`, and permission checks through `useScreenPermissions`. Do not hide a route only in the frontend; the backend policy remains authoritative.

## Design decisions and tradeoffs

### One aggregate versus separate inbox/outbox entities

Use one remark row with filtered projections. It preserves one source of truth and simpler history. Separate inbox/outbox tables would duplicate delivery and visibility state and are not justified by the ticket.

### API host

Use AccountsService because related account and collection data already lives there. This avoids a cross-host aggregation API. The tradeoff is that the host grows another vertical slice; if SystemAdmin ownership is required, the gateway and authorization plan must be changed as one decision.

### DNC versus local counters

Reuse DNC to keep numbering consistent with other Finnova documents. A local counter would be simpler but would create duplicate scope/reset/configuration rules and violate the existing numbering convention.

### Server-side scope filtering

Apply scope filters in repository queries even when the UI sends branch/LOB filters. This costs repeated predicates but prevents data leakage through detail, count, and pagination endpoints.

### Immutable submitted text

Treat submitted text as immutable and keep corrections in a new remark or approved amendment action. This preserves an audit trail. If product requires editing submitted text, it needs a separate versioned amendment design, not an in-place update.

### ODI and SOA seams

Use `IOdiReader` and `ISoaLinkProvider` so the feature does not duplicate demand or statement calculation. The tradeoff is an explicit unavailable state until the source decisions are confirmed.

## Implementation-ordered task list

1. Confirm the decision register and field/screenshot matrix; mark A1-A15 resolved or stop.
2. Add backend enums and diary, remark, and history entities.
3. Add backend request/response contracts and pagination/query models.
4. Add EF configurations, DbSets, indexes, and the approved migration.
5. Add scope, DNC, ODI, SOA, diary, remark, and history repository interfaces and implementations; register DI.
6. Add pure rules, validators, visibility redaction, and mapper functions.
7. Add MediatR commands/queries/handlers and transactional audit behavior.
8. Add AccountsService controller, named policies, middleware mappings, and gateway aliases.
9. Add backend unit, property, integration, authorization, and concurrency tests.
10. Add frontend models and the service interface/real/mock/toggle modules.
11. Add frontend entry, outbox, inbox, query, detail/history components and approved routing/navigation/permission gates.
12. Add frontend Vitest/RTL tests and run the required build/test checks in the implementation workflow.
13. Review the final API contract against the approved screenshots and remove every `TODO-CONFIRM` marker before release.
