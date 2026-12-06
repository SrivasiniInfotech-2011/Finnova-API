# Requirements Document

## Introduction

Debt Collection - Debt Collector Diary, Remarks Inbox/Outbox and Follow-up Scheduling (JIRA: FINNOVA-70, Epic: FINNOVA-29; FRS section 12 "Debt Collector Diary & Remarks Entry"). This spec replaces the earlier proposal, which was rejected in review (CHANGES_REQUESTED). The open decisions D1 to D13 of that draft are closed here as the Assumptions below, so no decision gate remains.

A Debt Collector logs interactions with a debtor against a loan account, schedules follow-ups, and routes tasks to another branch user. Each account has one **Diary** with a **Diary Number** from Document Number Control. Each remark gets a **Remark Reference** `{DiaryNumber}-{NNN}` (for example `15557-001`, `15557-002`). Remarks are General (visible to all users with access) or Confidential (visible only to the sender and the named assignee). A remark with an action other than Remarks Only is a **task**: it appears in the assignee's Remarks Inbox and on their pending follow-ups list until it is closed or reassigned.

The feature uses: `LoanAccount`, Debt Collector Master (`DebtCollectorMaster`, linked to `UserAccount`), active rows of `debt_collector_assignments` (feature `debt-collector-auto-assignment`), User Management (`UserAccount`, `UserBranchAssociation`), Location Master (branches), Document Number Control (DNC), and the stored Demand rows and receipts for the ODI and SOA views.

**Change request 2026-12-06 (product owner):** one diary per account is confirmed; the author can edit own remarks with an immutable edit history; remarks can carry jpg/png images; Remark Types and Sub-Types come from Lookup Master instead of a fixed list; the Debt Collector Dashboard is a separate future story (A21). Requirements R14 to R16 and assumptions A17 to A21 record these changes; R1, R8, R11 to R13 and A3, A16 are amended.

Hosted in `Finnova.SystemAdminService` (routes `/api/debt-collector-diary`) behind `Finnova.ApiGateway`, like the other collections features (`e:\Finnova\Finnova-API`). UI in `E:\Finnova\Finnova-UI\Finnova-UI`. India-only, English-only, no RTL. Amounts in INR.

### Assumptions (decided; product owner to confirm)

- **A1 (Host):** The earlier draft chose `Finnova.AccountsService`. This spec hosts the feature in `Finnova.SystemAdminService` with the UI alias route `/api/ua/api/debt-collector-diary/**`, like every other collections feature, so one host, one gateway cluster and one set of program-access policies serve all of them. The data is shared through the one `FinnovaDbContext`, so the choice has no data impact.
- **A2 (One diary per account):** The first remark of an account creates its diary and takes the Diary Number from DNC document type `DebtCollectorDiary`. Later remarks reuse it. This matches the Gherkin: the second remark of Contract ACC-889021 is `15557-002`. The diary has no separate create screen, because the FRS says the system generates the number "automatically".
- **A3 (Remark types, amended 2026-12-06):** Types and sub-types are read from Lookup Master (A17). The catalogue seeded on day one is the former fixed list: CRS, Collections, Delinquency, General, each with sub-types (Collections: PTP, Call, Visit, Notice, Dispute, Other), so behaviour is unchanged until an administrator edits Lookup Master. `DiaryRules.DefaultCatalogue` only feeds the seed.
- **A4 (Who may write):** A user who is an active collector (a `DebtCollectorMaster` row linked to their `UserAccount`) may record remarks only for accounts with an Active assignment to them (FRS 12.4.1). Any other user with the Add permission may record remarks for any active account (FRS 12.4.7: "remarks entry can be given separately").
- **A5 (ODI):** No Overdue Interest calculation engine exists outside Demand processing. The "View ODI Calculations" modal shows the stored Demand rows of the account (latest 12 monthly periods: current due, arrears, ODI, other charges, total demand). A new ODI engine is out of scope.
- **A6 (SOA):** No ledger statement exists. "View SOA" is a simple statement built from the same Demand rows (debits: instalment due and charges, dated the first day of the period) and receipt lines of the account (credits; receipts that are cancelled, revoked or bounced are left out) with a running balance. The response names its source. It is not an authoritative ledger.
- **A7 (Cheque returns):** "Cheque returns of the account" (FRS 12.4.5) are bounced receipts with cheque details that have a line for the account. A remark may name one of them by instrument number.
- **A8 (Confidential):** A Confidential remark is visible only to its sender and its assigned user. No role overrides this (including SystemAdmin) because the FRS says only users named by the person assigning can view it. A hidden remark returns 404, not 403, so its existence is not disclosed.
- **A9 (Assignees):** The target user of Assign Call must be an active `UserAccount` with a `UserBranchAssociation` for the selected branch (or ALL). Group-level associations are not read (known limit).
- **A10 (Dates):** "Today" is the Asia/Kolkata business date. Next Action Date, Start Date and End Date must be after today. Next Action Date is required for Assign Call and Self Follow-Up and optional for Remarks Only. The FRS data table lists Next Action Date as mandatory (item 12) while 12.4.4 says optional; Jira makes it mandatory only for Self Follow-Up, and Assign Call is treated the same way.
- **A11 (Date range filter):** On Remarks Query, the start and end action dates filter on the remark's Next Action Date. Remarks without one do not match when a range is given.
- **A12 (Reassign and reply):** Acting on an inbox task creates a new remark under the same diary with `ParentRemarkId`. Assign Call or Self Follow-Up marks the parent `Reassigned`. Remarks Only is a reply and leaves the parent pending. Close sets the task `Closed`. Only the assigned user may reply or reassign; the assigned user or the sender may close.
- **A13 (Numbering):** The diary number is issued with the existing fallback resolver (LOB + Branch, LOB, Branch, then Global scheme) for document type `DebtCollectorDiary`. An administrator must create that scheme in Document Number Control before the first remark. Without it the API returns 503 `ERR-DCD-503` and saves nothing. A number issued before a later insert fails leaves a gap, which DNC allows. Remark references are not DNC numbers: they are the diary number plus a sequence kept on the diary row.
- **A14 (Idempotency):** The optional `Idempotency-Key` header is stored on the remark (unique per sender). A repeated key returns the stored remark.
- **A15 (Dashboard):** The Dashboard page is not changed. The pending follow-ups panel is on the diary page and in the Remarks Inbox (filter "Pending only"). `GET /api/debt-collector-diary/pending` is ready for a Dashboard widget.
- **A16 (Permissions, amended 2026-12-06):** One program `DebtCollectorDiary` (module Collections, screen program 31) with Query (read, list, view an image), Add (create remark, upload images) and Modify (close, edit a remark, delete an image). The menu entries share it.
- **A17 (Types from Lookup Master; sub-type to type relation):** Module `Collections`. Lookup type `DIARY_REMARK_TYPE` holds the types (code = type code, value = label). Lookup type `DIARY_REMARK_SUBTYPE` holds the sub-types; the **code is `{TypeCode}.{SubTypeCode}`** (for example `Collections.PTP`) and the value is the label. Lookup Master has no parent column, and this naming convention needs no schema change: an administrator adds a sub-type by entering that code. The remark stores the plain type code and sub-type code (`Collections`, `PTP`), as before. Type and sub-type codes must be at most 30 characters, a type code must not contain a dot, and a sub-type whose type is missing or inactive is not offered. The seeded rows are not system locked so administrators can extend them. Only active values can be chosen; a remark keeps its stored codes if a value is deactivated later, and an edit that does not change type and sub-type is not re-validated against Lookup Master.
- **A18 (Edit):** Only the author (the sender) edits a remark, and only while its task is not closed: status None (Remarks Only) or Pending. Closed and Reassigned remarks are final (409). Editable fields are Remarks Type, Sub-Type, Comments, Visibility and Next Action Date; the account, action, assignee, cheque, start and end dates, and the remark number never change. Next Action Date follows the create rule (required for Assign Call and Self Follow-Up, after today in the India business date), but is checked only when the edit changes it, so a comment can still be corrected on an overdue task. A collector author must still have the account assigned (A4); replies are exempt, as at create. An edit that changes nothing writes no history. The edit history row stores only the changed fields, old and new, as JSON, the editor and the UTC time; history rows are never updated or deleted. SystemAdmin has no override. The row version of the remark is the concurrency token: any other write to the remark (another edit, close, reply that reassigns it) changes it.
- **A19 (Images):** Assumed limits: jpg or png only, at most 5 MB each and at most 5 per remark (not counting deleted ones). The check uses the declared content type and the file's magic bytes, and both must agree. Bytes are stored through the platform blob storage abstraction (`IBlobStorageService`, Azure or AWS by configuration, container `DebtCollectorDiary:Images:Container`) under a generated key; the database keeps file name, type, size, SHA-256 and the key only. The author adds images when the remark is created (the UI uploads right after saving) and later while the task is open. A delete by the author is a soft delete: the row is flagged and hidden, the blob is kept for audit. An image is exactly as visible as its remark (A8). PDF is not accepted.
- **A20 (Image count limit race):** The 5-image limit is checked, not locked. Two uploads at the same instant could pass it; this is accepted for a per-remark, single-author action.
- **A21 (Dashboard):** The Debt Collector Dashboard is a separate future story and is out of scope here (A15 still holds).
- **Dependency D1:** features `debt-collector-master` and `debt-collector-auto-assignment`. **D2:** DNC scheme for `DebtCollectorDiary`. **D3:** Branch Master, User Management and LOB are defined (FRS 12.3).

## Glossary

| Term | Meaning |
| --- | --- |
| Diary | The numbered record of an account's collection follow-ups. One per account. |
| Remark | One entry in a diary trail with a reference `{DiaryNumber}-{NNN}`. |
| Task | A remark whose action is Assign Call or Self Follow-Up. Status Pending, Closed or Reassigned. |
| Inbox | Remarks whose assigned user is the logged-in user. |
| Outbox | Remarks entered by the logged-in user. |
| General / Confidential | Visibility of a remark (A8). |
| ODI | Overdue Interest as stored in Demand rows. |
| SOA | Statement of Account (A6). |
| DNC | Document Number Control. |

## Requirements (EARS)

### R1. Remark entry

1. **When** an authorised user saves a valid remark for an active loan account, **the system shall** create the remark, give it the reference `{DiaryNumber}-{NNN}` with NNN one higher than the diary's last remark, and return it (HTTP 201).
2. **When** the account has no diary, **the system shall** create it with a Diary Number from DNC in the same request.
3. **The system shall** require Comments (1 to 500 characters after trimming), a Remarks Type and Sub-Type that are active in Lookup Master (A17), a defined Action and Visibility.
4. **If** the account does not exist, **the system shall** return 404 `ERR-DCD-404`. **If** it is not Active, **the system shall** return 400 `ERR-DCD-400`.
5. **If** the caller is an active collector and the account has no Active assignment to them, **the system shall** return 403 `ERR-DCD-403` (A4).
6. **Where** a cheque number is given, **the system shall** accept it only if it is a returned cheque of the account (A7).

### R2. Actions and follow-up scheduling

1. **When** the action is Remarks Only, **the system shall** log the remark without a task.
2. **When** the action is Assign Call, **the system shall** require Branch and User, validate the user against the branch (A9), store them, and create a Pending task that appears in that user's Remarks Inbox.
3. **When** the action is Self Follow-Up, **the system shall** assign the task to the logged-in user and ignore any client-supplied user.
4. **If** Next Action Date is missing for Assign Call or Self Follow-Up, **the system shall** return 400 with a message that it is required.
5. **If** Next Action Date is today or earlier, **the system shall** return 400 `ERR-DCD-400` with the message `Next Action Date must be a future date`. **If** Start or End Date is today or earlier, or End is before Start, **the system shall** return 400 with a message naming the field.
6. **When** a Self Follow-Up with Next Action Date 2026-11-20 is saved for ACC-889021 as the second remark of diary 15557, **the system shall** return Remark Reference `15557-002` and a Pending task due 2026-11-20 that is listed by `GET /pending` for that user.

### R3. Visibility

1. **When** a remark is General, **the system shall** return it to every user with Query access.
2. **When** a remark is Confidential, **the system shall** return it only to its sender and its assigned user, in every list, detail and history response, and shall answer 404 to anyone else.
3. **The system shall** apply this rule inside the database query so that totals and pages never count hidden remarks.

### R4. Inbox, Outbox, pending and history

1. **When** `GET /inbox` is called, **the system shall** return the remarks assigned to the caller, soonest Next Action Date first, with an optional `pendingOnly` filter.
2. **When** `GET /outbox` is called, **the system shall** return the remarks entered by the caller, newest first.
3. **When** `GET /pending` is called, **the system shall** return the caller's Pending tasks, soonest due first, each with `isOverdue` true when the due date is before today.
4. **When** `GET /accounts/{id}/history` or `GET /diaries/{id}` is called, **the system shall** return the visible remarks of that account or diary.
5. **When** `GET /remarks/{id}` is called, **the system shall** return the remark with its event trail (Created, Reassigned, Replied, Closed).
6. **The system shall** return `PaginatedResponse<T>` (`Data`, `Total`, `Page`, `PageSize`, `TotalPages`) for lists, with page size 1 to 200.

### R5. Inbox actions

1. **When** the assigned user submits a remark with `ParentRemarkId`, **the system shall** create a new remark under the same diary and account (A12).
2. **If** the caller is not the parent's assigned user, **the system shall** return 403. **If** a reassignment targets a parent that is no longer Pending, **the system shall** return 409 `ERR-DCD-409`.
3. **When** the assigned user or the sender closes a Pending remark, **the system shall** set it Closed, record the time, user and optional note (up to 500 characters), and append a Closed event. **If** it is not Pending, **the system shall** return 409.

### R6. Remarks Query

1. **When** the caller searches, **the system shall** require at least one of Account number, Diary number or Customer name (partial match for account and customer, exact for diary or reference), and may filter by action date range (A11) and pending only.
2. **If** no criterion is given, **the system shall** return 400.
3. **The system shall** include remarks whether or not a call is assigned (FRS 12.4.25).

### R7. Financial drill-downs

1. **When** `GET /accounts/{id}/odi` is called, **the system shall** return the stored Demand rows of the account (A5) with the latest ODI, and an empty list with zero when no Demand exists.
2. **When** `GET /accounts/{id}/soa` is called, **the system shall** return dated debit and credit lines with a running balance and totals (A6).
3. **The system shall not** return fixed or invented values: both responses are computed from stored rows and name their source.
4. **If** the account does not exist, **the system shall** return 404.

### R8. Reference data

1. **When** `GET /references` is called, **the system shall** return the remark types with their sub-types from Lookup Master (code and label, in display order), active branches (Location level 5), the current user (and whether they are a collector), and the India business date.
2. **When** `GET /accounts` is called, **the system shall** return up to 25 active accounts matching a search text and optional branch. **Where** the caller is an active collector, **the system shall** return only their assigned accounts.
3. **When** `GET /accounts/{id}/context` is called, **the system shall** return the account, its branch and LOB, its diary number, remark and pending counts, collector, and cheque returns.
4. **When** `GET /users?branchId=` is called, **the system shall** return active users with access to the branch.

### R9. Numbering

1. **When** a diary is created, **the system shall** issue its number through the DNC fallback resolver for document type `DebtCollectorDiary` (A13).
2. **If** DNC has no active scheme, the scheme is inactive or exhausted, or the account has no LOB or Branch, **the system shall** return 503 `ERR-DCD-503` (the last case 400) and shall save no diary or remark.
3. **The system shall** keep Diary Numbers and Remark References unique (unique indexes) and shall retry a remark sequence that two requests took at once.

### R10. Idempotency

1. **When** a create request repeats the same `Idempotency-Key` for the same sender, **the system shall** return the stored remark and create nothing.

### R11. Authorization and errors

1. **The system shall** require program access `DebtCollectorDiary`: Query for reads and image download, Add for create and image upload, Modify for close, edit and image delete. Missing token gives 401; missing access gives 403.
2. **The system shall** take the acting user only from the JWT `NameIdentifier` or `sub` claim, never from the body.
3. **The system shall** return ProblemDetails with `code`: `ERR-DCD-400`, `-403`, `-404`, `-409`, `-503` (also when image storage is not configured or fails), and `ERR-DCD-500` for unexpected failures on these routes.

### R12. User interface

1. **The UI shall** provide, under the Collections menu: DC Diary (`/collections/diary`), Remarks Inbox (`/collections/remarks-inbox`), Remarks Outbox (`/collections/remarks-outbox`), Remarks Query (`/collections/remarks-query`).
2. **On the DC Diary page, the UI shall** let the user pick an account, show customer, branch, LOB, diary number and pending count, offer the links "View ODI Calculations" and "View SOA" (modals), offer the remark form (type, sub-type, returned cheque, comments, visibility, action, branch and user for Assign Call, start, end and next action dates), show the account history, and show the user's pending follow-ups.
3. **The UI shall** validate with the same rules and messages as R1 and R2 before sending, keep the typed text when the server rejects the request, and show the saved Remark Reference.
4. **On the Inbox, the UI shall** offer Reply, Reassign, Self Follow-Up and Close call for Pending tasks, and a detail dialog with the event trail.
5. **In the remark form, the UI shall** load the remark types and sub-types from `GET /references` (no constants), let the user pick images (jpg or png, up to 5 MB each, up to 5) with thumbnail previews, check type, size and count before uploading, and upload them right after the remark is saved.
6. **On the remark detail, the UI shall** show the edit history and the images with a viewer, let the author edit an open remark (with the saved row version), add and delete images, and on 409 tell the user to reload.
7. **The UI shall** use the shared Axios instance, the interface/real/mock/toggle service pattern, React hooks and MUI, with English text only.

### R13. Tests

1. **The backend shall** have unit tests for the rules (with FsCheck properties for visibility, date acceptance and reference format), handler tests (numbering, ordering, visibility, assignment, reassign, close, idempotency, ODI and SOA), and integration tests for authorization, the full flow, error codes, the missing-scheme 503 and the gateway alias.
2. **The backend shall** also have unit tests for edit (author only, closed rejected, history rows, stale version, create rules, no-op), images (type, magic bytes, size, count, visibility, soft delete, storage failure), Lookup-driven validation, FsCheck properties (min 100 runs) for edit rights, diff, file name safety and magic bytes, and integration tests for the edit and image endpoints, the 401 and 403 cases, and the seeded Lookup catalogue.
3. **The UI shall** have Vitest tests for the validation rules, the mock service and the pages.

### R14. Edit a remark with history

1. **When** the author submits `PUT /remarks/{id}` with type, sub-type, comments, visibility, next action date and the row version, **the system shall** update those fields, keep the remark number, write one immutable history row (changed fields old and new as JSON, editor, UTC time) and return the remark with the new row version (A18).
2. **If** the caller is not the author, **the system shall** return 403 (404 for a Confidential remark the caller cannot see). **If** the task is Closed or Reassigned, **the system shall** return 409.
3. **If** the submitted row version differs from the stored one, or the database detects a concurrent change, **the system shall** return 409 `ERR-DCD-409` and change nothing. **If** the row version is missing or not valid, **the system shall** return 400.
4. **The system shall** apply the create rules to comments, to type and sub-type (A17) and to a changed Next Action Date. **If** nothing changed, **the system shall** write no history.
5. **When** `GET /remarks/{id}` is called, **the system shall** include the edit history (editor name, time, old and new values) and each remark in lists shall carry its edit count and row version.

### R15. Images

1. **When** the author posts `multipart/form-data` field `files` to `POST /remarks/{id}/images`, **the system shall** validate every file (jpg or png by declared type and magic bytes, 1 byte to 5 MB, at most 5 per remark, A19) before storing any, store the bytes through the blob storage abstraction, save metadata and the storage key, and return 201 with the image list.
2. **If** a file fails validation, the limit would be exceeded, the caller is not the author or the task is closed, **the system shall** return 400, 400, 403 or 409 and store nothing. **If** saving the rows fails after the bytes were stored, **the system shall** remove the stored bytes.
3. **When** `GET /remarks/{id}/images/{imageId}` is called, **the system shall** return the bytes with the stored content type to anyone who may see the remark (A8) and 404 to anyone else or for a deleted image.
4. **When** the author calls `DELETE /remarks/{id}/images/{imageId}` on an open remark, **the system shall** soft delete the image and keep the bytes (204).
5. **If** image storage is not configured or fails, **the system shall** return 503 `ERR-DCD-503` and save no image row.

### R16. Remark types from Lookup Master

1. **The system shall** seed Lookup Master (module `Collections`) with the former catalogue in the migration `ExtendDebtCollectorDiary`, so day-one behaviour is unchanged (A3, A17).
2. **When** a remark is created or its type is edited, **the system shall** accept only an active type and an active sub-type of that type, and otherwise return 400.

## Out of scope

Reminder notifications and a Dashboard widget (A15), **the Debt Collector Dashboard (a separate future story, A21)**, a new ODI engine, an authoritative ledger statement, group-level user associations (A9), PDF attachments, virus scanning of images, editing the account, action, assignee or cheque of a saved remark.
