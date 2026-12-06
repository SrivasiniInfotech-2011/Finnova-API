# Design Document

## Overview

One vertical slice in `Finnova.SystemAdminService` (decision A1) and one UI feature family.

```text
React pages (DC Diary, Inbox, Outbox, Query) + dialogs (ODI, SOA, history)
  -> debtCollectorDiary.service.ts (toggle) -> real: shared Axios, base /api/ua/api
  -> Finnova.ApiGateway alias /api/ua/api/debt-collector-diary/**  (systemadmin-cluster)
  -> DebtCollectorDiaryController (policies DebtCollectorDiary Query/Add/Modify)
  -> MediatR handlers in Finnova.Service/CollectorDiary
  -> IDebtCollectorDiaryRepository (EF) and the DNC IssueNumberCommand (fallback resolver)
  -> FinnovaDbContext
```

The service namespace is `Finnova.Service.CollectorDiary` because a namespace must not equal an entity type name (`DebtCollectorDiary`).

## Change request 2026-12-06 (edit with history, images, Lookup Master types)

Migration `ExtendDebtCollectorDiary` (idempotent script `docs/DebtCollection/ExtendDebtCollectorDiary.sql`) adds `RowVersion` to `debt_collector_remarks`, the tables `debt_collector_remark_edits` and `debt_collector_remark_images`, and seeds Lookup Master. Details are in the sections "Edit", "Images" and "Lookup Master catalogue" below.

## Reused

`LoanAccount`, `DebtCollectorMaster` (UserAccountId), `DebtCollectorAssignment` (Active), `UserAccount`, `UserBranchAssociation`, `Location` (level 5 = branch), `LineOfBusiness`, `DemandRow` + `DemandBatch`, `Receipt` + `ReceiptLine` + `ReceiptChequeDetail`, `IssueNumberCommand` (`UseFallback`), `IClock`, `PaginatedResponse<T>`, `ExceptionHandlingMiddleware`, `ProgramAccessCatalog`, `DevJwt` and `SystemAdminAppFactory` in tests.

## Data model (migration `AddDebtCollectorDiary`)

| Table | Key columns |
| --- | --- |
| `debt_collector_diaries` | Id, DiaryNumber (unique, 100), AccountId (unique), AccountNumber, CustomerName (snapshots), BranchId, LineOfBusinessId, LastRemarkSequence, CreatedByUserId, timestamps, RowVersion |
| `debt_collector_remarks` | Id, **RowVersion (rowversion, edit concurrency token)**, DiaryId (FK restrict), Sequence, ReferenceNumber (unique), AccountId, RemarkType, RemarkSubType, Comments (500), ActionType/Visibility/TaskStatus (string), SenderUserId, AssignedBranchId, AssignedUserId, NextActionStartDate/EndDate/Date (date), ChequeNumber, ParentRemarkId, ClosedAtUtc, ClosedByUserId, IdempotencyKey, timestamps |
| `debt_collector_remark_edits` | Id, RemarkId, DiaryId, EditorUserId, OldValuesJson, NewValuesJson (changed fields only), EditedAtUtc. Index (RemarkId, EditedAtUtc). Insert only. |
| `debt_collector_remark_images` | Id, RemarkId, DiaryId, FileName (200), ContentType (50), SizeBytes, StorageKey (300), ContentHash (SHA-256 hex), UploadedByUserId, UploadedAtUtc, IsDeleted, DeletedAtUtc, DeletedByUserId. Index (RemarkId, IsDeleted). |
| `debt_collector_remark_events` | Id, RemarkId, DiaryId, EventType, ActorUserId, FromUserId, ToUserId, Note (500), OccurredAtUtc |

Indexes: unique (DiaryId, Sequence); unique (SenderUserId, IdempotencyKey) with the explicit filter `[IdempotencyKey] IS NOT NULL` so many keyless rows coexist (review finding 8); (AssignedUserId, TaskStatus, NextActionDate) for the inbox and pending list; (SenderUserId, CreatedAtUtc) for the outbox. The migration also seeds screen program 31 `DebtCollectorDiary`.

## Endpoints (all under `/api/debt-collector-diary`)

| Method and path | Policy | Result |
| --- | --- | --- |
| GET `references` | Query | types, branches, current user, business date |
| GET `accounts?search&branchId` | Query | up to 25 account options |
| GET `accounts/{id}/context` | Query | account context with cheque returns |
| GET `accounts/{id}/odi`, `accounts/{id}/soa` | Query | drill-down models |
| GET `accounts/{id}/history` | Query | visible remarks of the account (page) |
| GET `users?branchId` | Query | assignee options |
| POST `remarks` (+ `Idempotency-Key`) | Add | 201 `RemarkResponse` |
| POST `remarks/{id}/close` | Modify | `RemarkResponse` |
| PUT `remarks/{id}` | Modify | `RemarkResponse`; 409 on a stale row version |
| POST `remarks/{id}/images` (multipart `files`) | Add | 201 `RemarkImageResponse[]` |
| GET `remarks/{id}/images/{imageId}` | Query | image bytes (same visibility as the remark) |
| DELETE `remarks/{id}/images/{imageId}` | Modify | 204, soft delete |
| GET `remarks/{id}`, `diaries/{id}` | Query | detail with events; diary trail |
| GET `inbox?pendingOnly`, `outbox`, `pending`, `query` | Query | `PaginatedResponse<RemarkResponse>` |

History has one contract: the account route and the remark detail route (review finding 4). The UI uses both.

## Remark transition table

| From | Action | To | Event |
| --- | --- | --- | --- |
| (new) Remarks Only | create | None | Created |
| (new) Assign Call / Self Follow-Up | create | Pending | Created |
| Pending | reply (Remarks Only child) | Pending | Replied on parent, Created on child |
| Pending | reassign (Assign Call or Self Follow-Up child) | Reassigned | Reassigned on parent, Created on child |
| Pending | close | Closed | Closed |
| Closed, Reassigned, None | any change | rejected 409 | none |

## Edit

`EditRemarkCommandHandler`: load through `GetVisibleAsync` (hidden confidential remark is 404), then `DiaryMapper.EnsureAuthorMayChangeAsync` (author only 403, status None or Pending else 409, collector assignment for non-replies 403). The submitted base64 `RowVersion` is compared with the loaded one (409 on mismatch) and set as the original value of the concurrency token (`SetExpectedRowVersion`), so a change committed between load and save raises `DbUpdateConcurrencyException`, mapped to 409. Fields are validated as at create; the date only when changed. `DiaryRules.Snapshot` and `DiaryRules.Diff` produce the changed fields; the handler saves the remark update and one `DebtCollectorRemarkEdit` in the same `SaveChanges`. Every remark response carries the base64 row version, the edit count and the image count (two grouped queries per page, not per row).

## Images

`AddRemarkImagesCommandHandler` validates all files first (declared type via `DiaryRules.NormalizeImageContentType`, magic bytes via `DiaryRules.DetectImageType`, size, count with the existing active images), then stores each file with `IDiaryImageStore` and saves the rows once; on failure it deletes the bytes it stored. `BlobDiaryImageStore` wraps `IBlobStorageService` (the abstraction in `Finnova.Service/Storage`, Azure or AWS by the `BlobStorage` section; the host calls `AddBlobStorage`). It resolves that service on first use so hosts without blob settings still start; a missing or failing storage becomes `DebtCollectorDiaryStorageException` (503). The store is registered in `AddFinnovaServices` because every host that scans handlers validates them. Keys are `{remarkId}/{guid}.bin`, never derived from the client file name, and the download sets `X-Content-Type-Options: nosniff` and `Cache-Control: private, no-store`. Download uses `GetVisibleAsync`, so the confidential rule applies. Delete sets `IsDeleted` and keeps the blob. The UI fetches images with the Axios instance (bearer token) as blobs and shows them through object URLs.

## Lookup Master catalogue

`ILookupReferencePort.GetActiveAsync` is read twice (types, sub-types); `DiaryCatalog` groups sub-types by the part of their code before the first dot (A17) and drops sub-types of missing or inactive types. `GET /references` returns that list; create and a type-changing edit validate against it. The migration seeds lookup ids 200 to 203 (types) and 210 to 225 (sub-types) through `LookupValueConfiguration.HasData`, built from `DiaryRules.DefaultCatalogue`, matching how lookups are seeded today. The EF InMemory provider does not generate row versions, so the tests stamp them with `RowVersionStampInterceptor`.

## Visibility predicate (one place)

`Visible(actor) = Visibility == General || SenderUserId == actor || AssignedUserId == actor`, applied in `DebtCollectorDiaryRepository.Visible` to every list, count and history query; `DiaryRules.CanView` is the same rule for single reads (404 when false). It does not depend on roles, so the earlier role mapping problem (finding 9) does not arise.

## Sequence allocation

`AppendRemarkAsync` loads the diary, sets `Sequence = LastRemarkSequence + 1`, and saves the remark, event, parent change and diary in one `SaveChanges`. The diary row version (and the unique (DiaryId, Sequence) index) rejects a concurrent allocation; the method reloads and retries up to 5 times. Diary creation races are handled by the unique AccountId index: the loser reloads the winner's diary.

## Numbering

`IssueNumberCommand(DebtCollectorDiary, Global, null, actor, lob, branch, UseFallback: true)` is sent through MediatR, so the branch token and the LOB/Branch/Global resolution are supplied by the existing handler (review finding 3). `NumberingSchemeNotFound`, `Inactive`, `Validation` and `NumberSequenceExhausted` exceptions become `DebtCollectorDiaryNumberingException` (503).

## ODI and SOA

`GetDemandRowsAsync` joins `DemandRows` to `DemandBatches` (Monthly), keeps the newest revision per period, newest first. ODI returns those rows. SOA turns each period into an "Instalment due" debit (CurrentDue) and an "Overdue interest and other charges" debit (TotalCharges), adds receipt lines as credits from the first period on, and computes a running balance. Both name their source in the response.

## Error mapping

`DebtCollectorDiaryValidation` 400, `Forbidden` 403, `NotFound` 404, `Conflict` 409, `Numbering` 503; the path `/api/debt-collector-diary` gets `ERR-DCD-400` for FluentValidation and `ERR-DCD-500` as fallback.

## UI

`DebtCollectorDiary.tsx` (account picker, context chips, ODI/SOA modals, `RemarkForm`, history table, `PendingFollowUps`), `RemarksInbox.tsx` (Reply, Reassign, Self Follow-Up, Close call using `RemarkForm` with `parentRemarkId`), `RemarksOutbox.tsx`, `RemarksQuery.tsx`, and `components/diary/*`. Validation lives in `utils/diaryValidation.ts` and mirrors `DiaryRules`. The existing Collections pages do not gate on permissions in the UI, so these pages follow that convention; the API enforces access. (The earlier draft's `useScreenPermissions` gate is dropped because the permission context is not used by the other Collections pages; the loading-redirect problem of finding 11 therefore does not occur.)

## Coverage map

| Requirement | Code |
| --- | --- |
| R1, R2, R5, R9, R10 | `CreateRemarkCommandHandler`, `CloseRemarkCommandHandler`, `DiaryRules`, `AppendRemarkAsync` |
| R3, R4, R6 | `Visible`, `SearchRemarksQueryHandler`, `GetRemarkDetailQueryHandler`, `GetDiaryDetailQueryHandler` |
| R7 | `GetOdiQueryHandler`, `GetSoaQueryHandler` |
| R8 | `GetDiaryReferencesQueryHandler`, `SearchDiaryAccountsQueryHandler`, `GetDiaryAccountContextQueryHandler`, `GetDiaryUsersQueryHandler` |
| R11 | `DebtCollectorDiaryController`, `ProgramAccessCatalog`, `ExceptionHandlingMiddleware` |
| R12 | UI pages and components above |
| R14 | `EditRemarkCommandHandler`, `DiaryRules.Diff`, `DebtCollectorRemarkEdit` |
| R15 | `AddRemarkImagesCommandHandler`, `GetRemarkImageQueryHandler`, `DeleteRemarkImageCommandHandler`, `BlobDiaryImageStore` |
| R16 | `DiaryCatalog`, `LookupValueConfiguration` seed |
| R13 | tests listed in `tasks.md` |

## Ordered task list

1. Models: enums, entities, exceptions, `DiaryRules`, contracts.
2. Repository: interface, EF implementation, entity configurations, DbSets, DI, screen program 31.
3. Service: commands, queries, mapper.
4. Host: controller, policies and catalog, middleware arms, gateway alias.
5. Migration `AddDebtCollectorDiary` and the idempotent script.
6. Backend tests.
7. UI: model, validation, service (interface, real, mock, toggle), components, pages, routes, menu.
8. UI tests.
9. Change request: edit with history, images, Lookup Master types (entities, migration `ExtendDebtCollectorDiary`, handlers, controller, UI form/detail/service, tests).
