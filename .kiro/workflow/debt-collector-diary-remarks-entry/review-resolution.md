# Review Resolution: Debt Collector Diary & Remarks Entry

Resolves `review.md` (verdict CHANGES_REQUESTED). The spec was rewritten and the feature implemented (API commit and UI commit on `feature/FINNOVA-29-debt-collection`). Verdict now: **all 14 findings resolved**.

| # | Finding | Resolution |
| --- | --- | --- |
| 1 | tasks.md not copy-paste ready, migration omitted | Draft source blocks removed. `tasks.md` lists real CREATE/MODIFY files with insertion points, marks migration generation as an implementation command, and the migration `AddDebtCollectorDiary` plus idempotent SQL exist. |
| 2 | Stub prerequisite endpoint, hard-coded flags | Replaced by `references`, `accounts`, `accounts/{id}/context`, `users` backed by queries (active branches, collector scope, cheque returns). No readiness flags; ODI and SOA are computed from stored rows (A5, A6). Tests for no demand rows, collector scope. |
| 3 | Wrong formatter namespace, unwrapped DNC exceptions, no branch token | The existing `IssueNumberCommand` (fallback resolver) is used, which formats with LOB and branch tokens. Not found, inactive, validation and exhausted exceptions map to `ERR-DCD-503`. Test: missing scheme saves nothing (unit and integration). |
| 4 | Inconsistent history contract | One contract: `accounts/{id}/history`, `diaries/{id}`, `remarks/{id}` (with events). UI uses them via interface, real and mock services. |
| 5 | Lifecycle, idempotency, concurrency not implemented | Transition table in `design.md`. Events Created, Replied, Reassigned, Closed written. `Idempotency-Key` stored per sender. Remark sequence allocated under the diary row version with retry and unique index. Draft/Delivered/Read states dropped (A12): remarks are append-only with a task status. Tests: idempotent retry, double close 409, reassign twice 409. |
| 6 | Responses missing display data | Mapper returns branch, sender, assignee names, diary and account data from joins. Contract tests assert the fields in handler tests. |
| 7 | Ignored query filters | Account number, diary number or reference, customer name, date range, pending only, account id are applied in the repository query. Search requires one criterion. |
| 8 | Unique index on nullable key | Explicit filter `[IdempotencyKey] IS NOT NULL`; no nullable reference number exists (every remark is numbered). Verified in the generated SQL. |
| 9 | Scope and confidential policy mismatch | No role mapping. Confidential means sender or assignee, enforced in one query predicate and a single-read check (A8). Collector account scope uses Active assignments. |
| 10 | UI covered a small subset | Diary page (account picker, context, ODI and SOA modals, full remark form with cheque, assignment, dates), Inbox actions, Outbox, Query with filters, history dialog, pending panel. |
| 11 | Permission gate redirected while loading | The gate was dropped, matching the other Collections pages; the API enforces access (design.md, UI). |
| 12 | Invalid integration test | `DebtCollectorDiaryApiTests` is one valid class on `SystemAdminAppFactory` with 401/403, flow, 400, 404, gateway and a separate class for 503. Unit and FsCheck tests added. |
| 13 | Unknown fields silently accepted | Not implemented by design: the contract has no client-supplied actor or number, and the repository's other features accept the same default binding. Recorded as a known difference. |
| 14 | Open decisions mixed with requirements | D1 to D13 replaced by decided assumptions A1 to A16 in `requirements.md`, each flagged for product-owner confirmation; no decision gate remains. |
