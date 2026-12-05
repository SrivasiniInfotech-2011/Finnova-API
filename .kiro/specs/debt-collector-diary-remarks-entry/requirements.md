# Debt Collector Diary & Remarks Entry

## Introduction

This specification defines the backend and frontend work for the India-only **Debt Collector Diary & Remarks Entry** feature. An authorized collections user records a diary against a loan account, optionally relates an existing receipt cheque, views server-supplied ODI and SOA information, and sends general or confidential remarks to another eligible user. The same remark is presented through sender outbox, recipient inbox, scoped query, detail, assignment/follow-up, and append-only history views.

The backend is in `e:\Finnova\Finnova-API` and is hosted in `Finnova.AccountsService`, because the existing `LoanAccount`, demand, receipt, user-access, and DNC code is already served there. The frontend is in `E:\Finnova\Finnova-UI\Finnova-UI` and uses React 18, TypeScript, MUI, the shared Axios instance, React hooks, `PermissionsContext`, and `useScreenPermissions`.

No inspectable screenshots were available in the supplied material. The API field and lifecycle contract below is therefore an explicit proposed baseline. The exact screen labels, field order, icons, grid columns, and visual states remain an open confirmation item. No implementation task may be applied until the decision gate in `tasks.md` is accepted.

All user-facing values, lookup values, messages, mock values, and contract names are English. The feature has no bilingual fields, Arabic/non-English data, RTL handling, translation layer, or non-India branch/date rules.

## Dependencies and assumptions

### Existing dependencies

- JWT authentication supplies a `ClaimTypes.NameIdentifier` or `sub` claim and role claims. The controller must not accept the actor, branch scope, number, or audit actor from the body.
- `Finnova.Repository.Context.FinnovaDbContext` is the EF context. It is not at `Finnova.Repository/FinnovaDbContext.cs`.
- Existing pagination is `Finnova.Models.Contracts.Common.PaginatedResponse<T>` with `Data`, `Total`, `Page`, `PageSize`, and `TotalPages`.
- Existing authorization uses role assertions and `permission` claims in `Finnova.AccountsService/Program.cs`; there is no existing `AccessScope`, `User.GetRequiredUserId()`, `User.GetAccessScope()`, or `PaginatedResult<T>` helper.
- `LoanAccount`, `ReceiptChequeDetail`, `Demand`/billing records, `UserAccount`, `Location`, `UserBranchAssociation`, `UserAccessAssignment`, and `INumberingSchemeRepository` are existing candidates for the adapters described here.
- Existing DNC issuance accepts `IssueNumberRequest(string DocumentType, NumberScope Scope, Guid? ScopeId)` and supports `Global`, `Company`, and `Branch` scopes. It opens its own serializable transaction; this feature does not falsely claim that the DNC sequence update and diary insert share one transaction.
- Existing frontend permission records are resolved by `useScreenPermissions(programName)` and absent program names fail closed.

### Explicit proposed baseline decisions

These are visible decisions, not silent inventions. The product owner must accept or replace them before the implementation tasks are applied. If a decision changes, revise the affected contract and all dependent tasks together.

| ID | Baseline used by the executable task plan | Open confirmation required before coding |
| --- | --- | --- |
| D1 | `LoanAccount` is authoritative. `DebtCollectorDiary.AccountId` is an FK to `LoanAccount.Id`; generic `Account` is not used. | Confirm account aggregate and display fields. |
| D2 | Cheque links use existing `ReceiptChequeDetail` and are accepted only when the selected cheque belongs to the selected loan account through the receipt/account relationship. | Confirm receipt cheque is the collection instrument; otherwise replace the adapter and FK before task 3. |
| D3 | ODI is read-only and comes from the existing demand/billing source. The adapter returns amount, source reference, and UTC as-of time. A missing source is a prerequisite failure for create. | Confirm exact demand/billing row and as-of rule. No client ODI amount is accepted. |
| D4 | SOA is read-only. `ISoaLinkProvider` returns a server-approved route/reference; no arbitrary URL is accepted or stored. If no provider is configured, create is blocked. | Confirm statement route/provider and whether a reference is stored. |
| D5 | DNC document types are `DebtCollectorDiary` and `DebtCollectorRemark`, each configured at `NumberScope.Branch` with `BranchId` as scope ID. The number is allocated on diary create and remark submit, never on drafts. Sequence gaps are allowed when DNC commits before a later owner insert fails. | Confirm document types, configured formats, branch scope, reset rule, and gap policy in DNC master data. |
| D6 | Diary creation is atomic from the API perspective: it either returns a persisted open diary or returns an error. It has no draft state. Remark states are `Draft -> Delivered -> Read -> Closed`; submission allocates the reference number and creates the delivered inbox/outbox record in one owner transaction. | Confirm draft need and whether delivery/read/close are required. No `Submitted`, `Acknowledged`, `Cancelled`, or `Deleted` state is included in the baseline. |
| D7 | Each remark has exactly one recipient and at most one assignee. The recipient is the inbox owner; the assignee defaults to the recipient and can be changed by an authorized modifier. | Confirm multiple recipients, groups, CC, and reassignment rules. |
| D8 | General visibility requires normal branch/LOB/account scope. Confidential visibility requires that scope plus `BranchManager`, `Operations`, or `SystemAdmin`; sender and recipient do not bypass this rule. | Confirm confidential role inheritance. The API applies the same rule to list, detail, history, and query. |
| D9 | Follow-up date is optional, is an India business date, cannot be before the current `Asia/Kolkata` date, and has a 1,000-character optional note. A past date is rejected. No reminder worker or overdue state is added. | Confirm timezone/business-calendar and reminder needs. |
| D10 | History is append-only, newest first, page size 1–100, retained with the owner records, and cannot be exported by this feature. History contains action/status/actor/time and safe IDs, never remark text or sensitive source payloads. | Confirm retention/export requirements. |
| D11 | `ClientRequestId` is required for diary create and remark submit, is 1–100 characters, and is stored with actor, operation, SHA-256 payload hash, owner ID, and response JSON for 90 days. Same actor/operation/key plus same hash returns the original response; a different hash returns conflict. | Confirm retention and whether clients can omit the key. The baseline does not permit omission. |
| D12 | Backend routes are under `/api/debt-collector-diary`; the UI gateway alias is `/api/ua/api/debt-collector-diary/**`; host is `Finnova.AccountsService`. | Confirm route and host ownership. |
| D13 | UI permission keys are `DebtCollectorDiary` (create/modify/query) and `DebtCollectorRemarks` (create/modify/query). The API still enforces role policy and scope. A missing UI catalog row hides the route/actions. | Seed/confirm these exact `ProgramAccessCatalog.ProgramName` values before enabling navigation. |

### Open screenshot and product questions

- Confirm exact screen names, labels, field order, tabs, button captions, required markers, grid columns, and detail layout from the ticket screenshots.
- Confirm whether diary entry and remark entry are one screen or two linked screens. The API remains independent of that presentation choice.
- Confirm whether the SOA action opens a same-origin route or downloads a resource. The provider contract forbids arbitrary client URLs until then.
- Confirm final DNC scheme records before database migration.

## Glossary

| Term | Meaning |
| --- | --- |
| Diary | A numbered open record of a debt-collection activity and its account context. |
| Remark | English operational text attached to a diary and routed to one eligible user. |
| Outbox | Remarks sent by the authenticated user, including drafts owned by that user. |
| Inbox | Delivered or later-state remarks for which the authenticated user is the recipient or current assignee. |
| General | Visibility permitted by normal branch, line-of-business, and account scope. |
| Confidential | General visibility plus the approved confidential role policy. |
| ODI | The read-only overdue-demand value supplied by the approved demand/billing adapter. |
| SOA | Statement of Account capability reference supplied by the approved provider. |
| DNC | Document Number Control, the existing numbering-scheme service. |
| Scope | Server-side branch, line-of-business, account, and role visibility; it is never a client-provided object. |
| History | Append-only lifecycle events for a diary or remark. |

## EARS requirements

### R1. Diary creation and prerequisites

1. **When** an authenticated user with `DebtCollectorDiaryCreate` opens the entry screen, **the system shall** provide active branch, eligible collector, loan-account, and approved source prerequisites through `GET /api/debt-collector-diary/prerequisites`.
2. **When** a user selects a branch, **the UI shall** constrain collector and account options to the server response for that branch; **the API shall** repeat the same scope checks.
3. **When** a valid create request contains `DiaryDate`, `BranchId`, `CollectorUserId`, `AccountId`, `ClientRequestId`, and the approved optional cheque ID, **the API shall** create one open diary, issue a DNC diary number, append a `Created` history row, and return the complete detail response.
4. **If** a required branch, collector, loan account, DNC scheme, ODI source, or SOA provider is inactive, missing, or outside scope, **the API shall** return a typed prerequisite/authorization error and shall not persist the diary.
5. **If** the same actor repeats the same create operation with the same `ClientRequestId` and payload hash, **the API shall** return the stored original response; **if** the hash differs, it shall return a conflict.

### R2. Diary field contract

1. **The system shall** accept `DiaryDate` as an India business date, `BranchId` and `CollectorUserId` as active IDs, `AccountId` as an active `LoanAccount.Id`, and an optional `ChequeId`.
2. **The API shall** derive creator, branch access, account number, customer display, line of business, ODI amount/source/as-of, and SOA reference/route from server-side sources. It shall ignore no client field silently: unsupported client fields fail validation.
3. **The UI shall** display account number, customer name, branch, product/scheme, account status, cheque display when selected, ODI amount/source/as-of, and SOA action when the provider makes them available.

### R3. Numbering

1. **When** a diary is created or a non-draft remark is submitted, **the API shall** call the DNC adapter with `DebtCollectorDiary` or `DebtCollectorRemark`, `NumberScope.Branch`, and the validated branch ID.
2. **The system shall** enforce unique diary and remark numbers and shall not expose sequence values or DNC internals.
3. **If** DNC has committed a number and owner persistence subsequently fails, **the API shall** return a safe error, leave no partial owner record, and permit the configured sequence gap; the idempotency record shall be marked failed for support diagnosis without storing remark text.

### R4. Draft and submit lifecycle

1. **When** a user saves a valid remark draft, **the API shall** persist text, visibility, diary/account context, recipient, optional assignee, follow-up fields, and `Draft` status without allocating a reference number or delivering it.
2. **When** a user submits a draft or directly submits a valid remark, **the API shall** allocate one reference number and transition the remark to `Delivered`, append `RemarkSubmitted` and `Delivered` history, and make it available in the sender outbox and recipient inbox.
3. **When** a delivered remark is read, **the API shall** transition it once to `Read` and append one `Read` event. Repeating the operation is idempotent.
4. **When** a read remark is closed by an authorized modifier, **the API shall** transition it to `Closed` and append one `Closed` event.
5. **If** a request attempts any other transition, deletion, or cancellation, **the API shall** return `ERR-DC-REMARK-TRANSITION` and shall not mutate the row.

### R5. Remark content and visibility

1. **When** a remark is created or edited as a draft, **the API shall** trim text and require 1–4,000 characters, one recipient, the approved visibility enum, and a valid row version for edits.
2. **If** the text is blank, over 4,000 characters, the recipient is inactive/out of scope, or a follow-up note exceeds 1,000 characters, **the API shall** return the existing validation `ProblemDetails` shape with field names.
3. **When** visibility is `General`, **the API shall** return text only after normal branch/LOB/account scope passes.
4. **When** visibility is `Confidential`, **the API shall** return text, linked source details, and history only when normal scope passes and the actor has an approved confidential role.
5. **The system shall** never write remark text, cheque number, ODI payload, or SOA payload to logs, exception details, URLs, or mock fixtures containing real personal data.

### R6. Outbox and inbox

1. **When** the sender calls `GET /outbox`, **the API shall** return only remarks whose sender is the actor, with page, page size, deterministic `CreatedAtUtc DESC, Id DESC` ordering, and approved filters.
2. **When** the recipient or assignee calls `GET /inbox`, **the API shall** return only delivered/read/closed remarks where the actor is recipient or current assignee and scope/visibility passes.
3. **The API shall** return `PaginatedResponse<T>` with `Data`, `Total`, `Page`, `PageSize`, and `TotalPages` for both lists.
4. **If** a filter names an inaccessible branch, account, sender, recipient, or confidential row, **the API shall** return no matching row rather than disclose existence.

### R7. Query, detail, and history

1. **When** an authorized user queries remarks, **the API shall** apply all supplied filters together with server-side branch/LOB/account and visibility predicates.
2. **The query shall** support diary number, remark reference, account ID/number, branch, sender, recipient, assignee, visibility, status, created/submitted date ranges, and cheque ID where the actor is permitted.
3. **When** a permitted detail is requested, **the API shall** return field-for-field `RemarkDetailResponse`, including `SubmittedAtUtc`, `ReadAtUtc`, `ClosedAtUtc`, row version, and redacted or available source summaries.
4. **When** history is requested, **the API shall** return newest-first append-only events using `PaginatedResponse<HistoryItemResponse>` and shall enforce the same confidentiality predicate before selecting each event.

### R8. Assignment and follow-up

1. **When** an authorized modifier assigns a remark, **the API shall** validate the active target against the diary branch/LOB, update `AssignedUserId`, and append `Assigned` history in the same owner transaction.
2. **When** a follow-up is set or changed, **the API shall** validate the India date and note length, update the remark, and append `FollowUpChanged` history in the same owner transaction.
3. **If** the supplied row version is stale, **the API shall** return `ERR-DC-CONCURRENCY` with HTTP 409 and shall not write a partial assignment/follow-up.

### R9. Authorization and security

1. **The API shall** require named policy authorization for create, draft/submit, query, modify, and read operations. The controller shall apply `DebtCollectorRemarkConfidentialRead` to confidential detail/query endpoints, and the handler shall recheck the role because policy checks cannot express row visibility.
2. **The API shall** use claims to identify the actor and repository predicates to enforce branch/LOB access on prerequisites, create, list, detail, history, count, and mutation operations.
3. **The UI shall** use `useScreenPermissions('DebtCollectorDiary')` and `useScreenPermissions('DebtCollectorRemarks')` to hide routes and actions when the catalog does not grant them; this is in addition to API authorization.
4. **If** authentication or scope authorization fails, **the API shall** return the repository's normal 401/403/404 behavior without revealing inaccessible identifiers.

### R10. Error contract

1. **When** a feature exception reaches `ExceptionHandlingMiddleware`, **the middleware shall** return RFC 7807 `ProblemDetails` with `status`, `title`, `detail`, `code`, `message`, and `correlationId`.
2. **The backend shall** use these stable codes: `ERR-DC-VALIDATION` (400), `ERR-DC-PREREQUISITE` (422), `ERR-DC-NOT-FOUND` (404), `ERR-DC-FORBIDDEN` (403), `ERR-DC-NUMBERING` (503), `ERR-DC-IDEMPOTENCY` (409), `ERR-DC-TRANSITION` (409), and `ERR-DC-CONCURRENCY` (409).
3. **The UI shall** preserve form text on these errors, use the shared Axios interceptor for toast display, and show field-level validation from the response when available.

### R11. Frontend experience

1. **When** `DebtCollectorDiary` query/add permission is granted, **the UI shall** expose diary entry and detail routes; **when** `DebtCollectorRemarks` query permission is granted, **the UI shall** expose outbox, inbox, query, and history/detail routes.
2. **The UI shall** use the shared Axios instance, the interface/real/mock/toggle pattern, React hooks, MUI/DataGrid, and English-only deterministic mocks.
3. **The UI shall** disable save/submit while prerequisites or a mutation are loading, preserve unsaved text on recoverable errors, and display returned diary/reference numbers.
4. **The UI shall** not put confidential text in route parameters or browser logs.

### R12. Testing and delivery constraint

1. **Backend tests shall** cover state transitions, visibility monotonicity, date/text validation, DNC failure/gap behavior, idempotency, scope filtering, confidential redaction, concurrency, policy denial, and all endpoint flows.
2. **Frontend tests shall** cover real/mock service contract, permission gating, prerequisites, form validation, draft/submit success and errors, outbox/inbox/query filters, detail/history, assignment, and follow-up.
3. **This specification-authoring step shall** modify only the four files in the target directory and shall not run builds, tests, migrations, or database commands.
