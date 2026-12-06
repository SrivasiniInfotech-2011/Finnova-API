# Requirements Document

## Introduction

Debt Collection - Manual Bucket Classification and Dues Reassignment (JIRA: FINNOVA-69, Epic: FINNOVA-29; FRS Collections section 6). No spec existed for FINNOVA-69 in this repository; this spec is new.

A Collections Supervisor can move overdue accounts from one Debt Collector to another, or to another **Category** (Delinquent, Legal, Repossession, Write Off, Others), for example when a collector resigns or an account escalates. Every move is logged permanently with the previous collector, the new collector, the effective date, and the supervisor's remarks. The log can be queried.

The feature builds on the tables of `debt-collector-auto-assignment` (assignments and history) and the collectors of `debt-collector-master`. A manual move writes a `Manual` assignment. The automatic assignment run never overwrites it (its `MANUAL_LOCK` rule), unless the collector becomes inactive.

Hosted in `Finnova.SystemAdminService` behind `Finnova.ApiGateway`. UI in Finnova-UI. India-only, English-only, no RTL.

### Dependencies and Cross-Cutting Assumptions

- **Dependency D1:** `debt-collector-auto-assignment` (assignments, history, engine tables, Demand source port) and `debt-collector-master` (collectors). Apply those first.
- **Dependency D2:** A completed monthly Demand run exists for the LOB (FRS 6.3.5).
- **Assumption A1 (Source population):** The list of dues to move is the set of **Active** assignments of the selected collector, for the selected LOB (and Branch when given), taken from the **latest completed monthly Demand run** of the LOB (Jira: "most recent monthly Demand run"). Accounts whose assignment is from an earlier period are not listed.
- **Assumption A2 (Grain: account per Demand, confirmed):** A move is per **account (contract)** for the latest monthly Demand period, and it moves all dues of that account. Moving individual Due Sl No is **not** part of this spec. **Confirmed by the product owner.**
- **Assumption A3 (Collector LOV rule):** The target collector must cover the account's LOB and Branch (FRS 6.4.15, `Covers` from the master). The target must be active and must differ from the source. The **source** collector may be inactive (the resigned case).
- **Assumption A4 (Category move):** Moving to a Category assigns each account to the collector chosen by the allocation rules of that Category: rules whose day slab belongs to that Category, matching the account's LOB, Branch and Region, lowest current load first (FRS 6.4.21). If no such rule exists for an account, the whole move is rejected with "Category-wise transfer is not possible" (FRS 6.4.24). The account keeps its day slab; the new **Category override** is stored on the assignment for reports (FRS 6.4.25).
- **Assumption A5 (Capacity ignored, confirmed):** A manual move ignores the rule capacity cap. Capacity handling can be added later if needed. **Confirmed by the product owner.**
- **Assumption A6 (Effective date, confirmed):** The effective date is the business date (Asia/Kolkata) of the move. Back-dated and future-dated moves are not allowed. **Confirmed by the product owner.**
- **Assumption A7 (All or nothing):** One move request is one transaction. If any account fails a check, nothing changes.
- **Assumption A8 (Remarks):** Supervisor remarks are required (max 500).
- **Assumption A9 (Customer-level asset class marking, deferred):** FRS 6.4.6 to 6.4.13 describe marking customers with an asset class (Standard, Special Mention, Sub-standard, Doubtful, Loss) and a CBO report feed. The product owner will handle this through an **AI/ML prediction model in a separate story**. It is **out of scope** here.
- **Assumption A10 (Totals):** The FRS keeps a header "Amount" per collector (6.4.18, 6.4.19). Here each collector's total is computed from active assignments, so it cannot drift. No header table is added.
- **Assumption A11 (Permissions):** New program `DebtCollectorTransfer` (module `Collections`): Query to read, Add to move.
- **Note (Localization):** India-only, English-only. Amounts in INR.

## Glossary

- **Transfer**: One saved move request (header) and its account lines.
- **Source Collector**: The collector the dues leave. **Target Collector**: the collector they go to.
- **Category**: `Dlinq` (Delinquent), `Legal`, `Repos` (Repossession), `Wrtoff` (Write Off), `Oth` (Others).
- **Category override**: The Category set by a manual move; reports use it instead of the day slab's Category.
- **Candidate**: An Active assignment of the source collector in the latest Demand period.
- **Transfer_Service**: The backend slice.
- **Transfer_UI**: The React screens.

## Requirements

### Requirement 1: List the dues to move

**User Story:** As a Collections Supervisor, I want to see the accounts held by a collector, so that I can choose what to move.

#### Acceptance Criteria

1. WHEN an authorized user supplies a Line of Business and a Debt Collector (and optionally a Branch), THE Transfer_Service SHALL return the latest completed Demand period of the LOB and the collector's Active assignments of that period (A1).
2. THE list SHALL show per account: account display, Branch, day slab, severity, overdue days, overdue amount, source (Auto or Manual) and Category override, paged (page size 1 to 200), ordered by overdue days descending then account id.
3. THE response SHALL include the total count and total overdue amount of all candidates, not only the page.
4. IF no completed Demand run exists for the LOB, THEN THE Transfer_Service SHALL return HTTP 404 with code `ERR-DCT-404`.
5. THE Transfer_Service SHALL list the eligible target collectors for a LOB and Branch: active collectors that cover them, excluding a given collector (FRS 6.4.15).

### Requirement 2: Move dues to another collector

#### Acceptance Criteria

1. WHEN an authorized user submits a move with a target collector, THE Transfer_Service SHALL replace each selected account's Active assignment with a new Active `Manual` assignment to the target collector and mark the old one `Superseded`.
2. THE user SHALL select either specific accounts or all candidates (`SelectAll`).
3. THE Transfer_Service SHALL require the target collector to be active, to differ from the source, and to cover the account's LOB and Branch (A3). IF an account is not covered, THEN the whole move SHALL be rejected naming up to 10 accounts.
4. THE new assignment SHALL copy day slab, severity, overdue days, overdue amount, demand period and bucket version from the old one.

### Requirement 3: Move dues to another Category

#### Acceptance Criteria

1. WHEN an authorized user submits a move with a target Category, THE Transfer_Service SHALL choose the collector for each account as in A4 and SHALL store the Category override on the new assignment.
2. IF no collector can be chosen for any selected account, THEN THE Transfer_Service SHALL reject the move with HTTP 409, code `ERR-DCT-409`, and the message "Category-wise transfer is not possible for this Line of Business and Branch."
3. THE request SHALL name exactly one of target collector or target Category. Both or neither SHALL be rejected (FRS 6.4.23).

### Requirement 4: Control and safety

#### Acceptance Criteria

1. THE request SHALL require remarks (max 500) and SHALL accept at most 10,000 accounts.
2. WHEN a selected account is no longer an Active assignment of the source collector in the latest period (for example, an assignment run changed it), THE Transfer_Service SHALL reject the move with HTTP 409 and SHALL change nothing.
3. THE Transfer_Service SHALL apply the move in one transaction, in batches of 1,000 changes, closing old assignments before inserting new ones so that at most one Active assignment per account exists.
4. THE request MAY carry an `Idempotency-Key`. WHEN the same key is sent again, THE Transfer_Service SHALL return the stored transfer and SHALL NOT repeat it.
5. THE effective date SHALL be the Asia/Kolkata business date of the move (A6).

### Requirement 5: Permanent history

#### Acceptance Criteria

1. THE Transfer_Service SHALL write, per moved account, one history row: action `ManualReassigned`, source `Manual`, previous collector, new collector, reason (`MANUAL_TRANSFER` or `MANUAL_CATEGORY`), remarks, transfer id, effective date, day slab, overdue days, overdue amount, actor, UTC time.
2. THE Transfer_Service SHALL save one transfer header with LOB, Branch, source collector, target collector or Category, demand period, effective date, remarks, account count, total amount, actor and time.
3. THE Transfer_Service SHALL NOT update or delete history rows or transfer headers.
4. WHEN an authorized user lists transfers (filters: LOB, Branch, source collector, target collector, date range), THE Transfer_Service SHALL return them newest first, paged.
5. WHEN an authorized user opens a transfer, THE Transfer_Service SHALL return the header and its account lines (FRS 6.12.3.4).

### Requirement 6: Interplay with automatic assignment

#### Acceptance Criteria

1. A `Manual` assignment SHALL NOT be changed by an automatic run while its collector is active (existing `MANUAL_LOCK`).
2. WHEN a manual move set a Category override, reports SHALL show that Category instead of the day slab's Category.
3. WHEN the automatic run releases an account that is no longer overdue, the Category override SHALL end with the assignment.

### Requirement 7: Authorization, errors, security

#### Acceptance Criteria

1. Every endpoint SHALL require an authenticated caller with program access `DebtCollectorTransfer` (Query to read, Add to move). The actor SHALL come from the JWT principal.
2. Errors SHALL be RFC 7807 problem details with `code` and `correlationId`: `ERR-DCT-400` validation, `ERR-DCT-404` not found, `ERR-DCT-409` conflict (Category not possible, stale selection), `ERR-DCT-500` unexpected.
3. Responses SHALL carry ids, codes, and account display text only, no customer names or contact data.

### Requirement 8: Transfer_UI (Finnova-UI)

#### Acceptance Criteria

1. THE Transfer_UI SHALL offer filters (LOB, Branch, Debt Collector), the candidate grid with check boxes and a "select all" switch, a total and a selected-amount display, a change panel with a choice of target collector or target Category, a remarks field, and a Move button.
2. THE Transfer_UI SHALL show only eligible collectors in the target list and SHALL run the same checks as the backend before sending.
3. WHEN the API returns 409, THE Transfer_UI SHALL show the message, keep the selection, and reload the candidates.
4. THE Transfer_UI SHALL show a transfer history list and a detail view.

### Requirement 9: Tests

#### Acceptance Criteria

1. Backend tests SHALL cover: collector move, category move, coverage failure, same-collector failure, stale selection, mutual exclusion, idempotent replay, all-or-nothing, history rows, and the effective date.
2. An FsCheck property (min 100 iterations) SHALL show: for any accounts and rules, a category plan never picks a collector outside the account's scope, and the total number of moves equals the number of accounts.
3. Frontend Vitest tests SHALL cover the validation helper, the mock service, and the page selection logic.
