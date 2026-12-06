# Requirements Document

## Introduction

Debt Collector Auto-Assignment (Epic: FINNOVA-29 Debt Collection; new story, JIRA key to be created) automatically assigns every delinquent loan account to a Debt Collector, based on the **Aging Bucket Parameters** (FINNOVA-68). The Jira stories read so far give the building blocks:

- FINNOVA-11 Entity Master holds the Debt Collector parties (`EntityType.DebtCollector`). The **Debt Collector Master** (spec `debt-collector-master`) holds the collectors, the people who receive accounts, each tied to one such party.
- FINNOVA-68 Aging Bucket Parameter Master defines day slabs, value slabs, and categories. Its story text states that the buckets are used for "automated debt collector allocation". This is the criteria source.
- FINNOVA-69 Manual Bucket Classification and Dues Reassignment lets a Collections Supervisor move accounts between collectors by hand, and requires a permanent history log of previous collector, new collector, effective date, and remarks.
- FINNOVA-70 DC Diary and FINNOVA-73 Collections Reporting consume the "active Debt Collector" of an account.
- Demand Processing (existing spec) produces monthly Demand runs with `Arrears` per account. Overdue accounts are read from there.

No Jira story defines the automatic assignment itself. This spec fills that gap. Where the stories are silent, decisions are recorded as **Assumptions** for confirmation.

How it works, in short: a **Collections Supervisor** maintains **Allocation Rules** ("accounts in bucket B2, severity High, Branch X go to collector DC-08, up to 200 accounts"). After a monthly Demand run completes, a background worker (or a supervisor, on demand) reads the overdue accounts, classifies each one with the current Aging Bucket Snapshot, picks the best matching rule and the least loaded eligible collector, and writes an **Assignment** plus a history row. Manual assignments (FINNOVA-69) are never overwritten.

The feature is hosted in `Finnova.SystemAdminService` behind `Finnova.ApiGateway`; it reads Demand tables through the shared database and does not change Demand Processing. The UI is in Finnova-UI. India-only, English-only, no RTL.

### Dependencies and Cross-Cutting Assumptions

- **Dependency D1:** `aging-bucket-parameter-master` (FINNOVA-68 spec in this repo) must be applied first. Rules reference day slab **codes** from the Current configuration.
- **Dependency D2:** Debt Collector Master (spec `debt-collector-master`, apply first). A Debt Collector is an active collector row whose Entity Master Debt Collector is also active. The collector's LOB and Branch fill a rule's blank LOB and Branch. Assignment is branch-wise or general according to the collectors' scope (see that spec's design).
- **Dependency D3:** Demand Processing. A "completed Demand run" is a `DemandRun` with status `Completed` or `PartiallyFailed` at its `CurrentRevisionNumber`.
- **Assumption A1 (Overdue value):** Overdue amount = `Arrears` on the account's Demand row. It excludes current due, ODI, and other charges. Confirm.
- **Assumption A2 (Overdue days, confirmed by the product owner):** Overdue days are counted from the **Demand Run Date** (the Asia/Kolkata business date the monthly Demand run was requested; the earliest run date when a period has several branch-scoped runs) to the **as-of date** (the business date the assignment run executes). When an account has arrears in consecutive earlier monthly periods, the days count from the Demand Run Date of the **oldest period in the unbroken chain** (standard days-past-due practice; look-back 36 periods). The same rule feeds the Days Past Due report, so bucketing and assignment always agree. The rule is pure and sits behind `IOverdueAccountSource`.
- **Assumption A3 (Assignment grain):** One active assignment per **account** (contract). Due-serial-level assignment is out of scope here and belongs to FINNOVA-69.
- **Assumption A4 (Rule criteria):** A rule has a required Day Slab code and optional Severity, Line of Business, Region, and Branch. An empty optional criterion means "any".
- **Assumption A5 (Rule choice):** Among matching rules the most specific wins (Branch weighs 8, Region 4, LOB 2, Severity 1). Rules of equal specificity form a pool.
- **Assumption A6 (Collector choice):** Inside the pool, the collector with the fewest active assignments wins. Ties break on rule Priority (lower first), then rule Code. A rule may cap a collector with `MaxActiveAccounts`. A capped-out collector is skipped.
- **Assumption A7 (Sticky):** An auto assignment stays with its collector while the account stays in the same day slab and that collector is still eligible in the winning pool. This avoids churn.
- **Assumption A8 (Bucket change):** When the account moves to a different day slab, it is re-evaluated and may be reassigned (history action `Reassigned`).
- **Assumption A9 (Manual lock):** A `Manual` assignment is never changed by a run while its collector is active. If its collector is deactivated, the run may reassign it.
- **Assumption A10 (Release):** When an account that holds an active assignment has no arrears any more, the run releases the assignment (status `Released`, history action `Released`), whether it was Auto or Manual.
- **Assumption A11 (Unassigned):** An account with no matching rule, or whose matching collectors are all at capacity, stays unassigned and is listed as an exception for the supervisor.
- **Assumption A12 (Trigger):** A hosted worker polls (default every 300 s) for the latest completed Demand run revision of each LOB that has no assignment run yet, and runs once per revision. Supervisors can also start a run by hand and can request a dry run.
- **Assumption A13 (Scope):** Runs are system-wide operations. Branch-level access isolation is not applied to the run itself. Query endpoints return all branches to authorized users. Confirm if branch isolation is needed.
- **Assumption A14 (Category):** Rules match on day slab code, so any slab category (`Dlinq`, `Legal`, `Repos`, `Wrtoff`, `Oth`) can have rules. No category is excluded automatically.
- **Assumption A15 (Permissions):** New programs `DebtCollectorAllocationRule` and `DebtCollectorAssignment` (module `Collections`). Reads need `Query`, rule create needs `Add`, rule change needs `Modify`, starting a run needs `Add` on `DebtCollectorAssignment`.
- **Assumption A16 (Monthly only, confirmed):** Only Demand runs with frequency `Monthly` are used.
- **Assumption A17 (Central batch, next-day SLA, confirmed):** One scheduled batch runs centrally for all branches of an LOB (no per-branch jobs). It starts on the day **after** the Demand Run Date, not before 01:00 Asia/Kolkata, so the assignment and Days Past Due reports are ready by the afternoon of that day. Target: 50,000 accounts in under 5 minutes; a run over 30 minutes logs a warning.
- **Assumption A18 (As-of date):** Each run stores its as-of date. A re-run for the same Demand revision set is a no-op, so numbers shown in the morning do not change in the afternoon.
- **Assumption A19 (No Jira story):** The story does not exist. Suggested: "Debt Collection - Automatic Debt Collector Assignment by Aging Bucket", Epic FINNOVA-29, linked to FINNOVA-11, FINNOVA-68, FINNOVA-69. Add the key here once created.
- **Assumption A20 (No sample data):** No sample data exists. Tests build their own data. Slab codes and collectors in examples are illustrative.
- **Assumption A21 (Region, from the Location Master):** A rule may name a Region (a Location Master node). An account's Region is the ancestor of its Branch (a Location at level 5) at the configured `RegionLevel` (default 1). Specificity weights are Branch 8, Region 4, LOB 2, Severity 1. Confirm `RegionLevel` against the Location Master data. See task 14.
- **Note (Localization):** India-only, English-only. Amounts are INR `decimal(19,2)`.

## Glossary

- **Allocation Rule**: A row that maps criteria (Day Slab code, optional Severity, LOB, Branch) to one Debt Collector, with Priority and optional capacity.
- **Specificity**: Branch 4 + LOB 2 + Severity 1, counting only criteria the rule sets.
- **Pool**: The rules with the highest specificity among those that match an account.
- **Assignment**: The link from one account to one Debt Collector. Status `Active`, `Superseded`, or `Released`. Source `Auto` or `Manual`.
- **Assignment History**: Permanent log of every assignment change (shared with FINNOVA-69).
- **Assignment Run**: One execution of the engine for one LOB and one Demand run revision.
- **Overdue Account**: An account with `Arrears > 0` in a completed Demand run.
- **Classification**: The result of the Aging Bucket Snapshot: Day Slab code, Category, Severity.
- **Load**: A collector's number of Active assignments.
- **Exception**: An account the run could not assign, with a reason code.
- **Dry Run**: A run that returns the decisions and saves nothing.
- **Auto_Assignment_Service**: The backend slice for rules, runs, and queries.
- **Auto_Assignment_Worker**: The hosted background service that triggers runs.
- **Collections_UI**: The React screens in Finnova-UI.

## Requirements

### Requirement 1: Maintain allocation rules

**User Story:** As a Collections Supervisor, I want to define which collector handles which bucket, branch and severity, so that assignment follows our policy.

#### Acceptance Criteria

1. WHEN an authorized user creates a rule with Code, Debt Collector, Day Slab code, and optional Severity, LOB, Branch, Priority, MaxActiveAccounts, THE Auto_Assignment_Service SHALL persist it and return it with the collector's code and name.
2. THE Auto_Assignment_Service SHALL require the Debt Collector to be an existing, active collector in the Debt Collector Master whose Entity Master Debt Collector is active, and SHALL reject a rule whose LOB or Branch conflicts with the collector's.
3. THE Auto_Assignment_Service SHALL require the Day Slab code to exist in the Current Aging Bucket configuration.
4. WHERE LOB or Branch is supplied, THE Auto_Assignment_Service SHALL require it to exist and be active.
5. THE Auto_Assignment_Service SHALL require Code to be unique (case-insensitive, trimmed, max 30 characters).
6. IF a rule with the same collector and the same criteria already exists, THEN THE Auto_Assignment_Service SHALL reject the request with HTTP 409 and code `ERR-DCA-409`.
7. THE Auto_Assignment_Service SHALL default Priority to 100 and IsActive to true, and SHALL require Priority from 1 to 9999 and MaxActiveAccounts of at least 1 when supplied.
8. WHEN an authorized user updates a rule, THE Auto_Assignment_Service SHALL apply the same checks. Code is not editable.
9. THE Auto_Assignment_Service SHALL support activate and deactivate. There is no delete.
10. THE Auto_Assignment_Service SHALL write one audit entry (action, old and new values, actor, UTC time) for every create, update, activate, and deactivate, and SHALL expose the audit trail per rule.
11. WHEN an authorized user lists rules, THE Auto_Assignment_Service SHALL support filters (collector, day slab code, branch, LOB, active) and paging (page size 1 to 100), ordered by Day Slab code, then Priority, then Code.

### Requirement 2: Match rules to an account

**User Story:** As the engine, I want one deterministic answer for each account.

#### Acceptance Criteria

1. THE engine SHALL classify each overdue account with the Current Aging Bucket Snapshot using (overdue days, overdue amount).
2. A rule SHALL match an account WHEN the rule is active, its collector is active, the rule's Day Slab code equals the classification, and each optional criterion is empty or equal to the account's value.
3. THE engine SHALL keep only the matching rules with the highest specificity (Assumption A5).
4. IF no rule matches, THEN THE engine SHALL decide `Unassigned` with reason `NO_MATCHING_RULE`.
5. THE engine SHALL be pure and deterministic: the same inputs SHALL give the same decisions in the same order.

### Requirement 3: Choose the collector

#### Acceptance Criteria

1. THE engine SHALL group the pool by collector and use, for each collector, the rule with the lowest Priority (then Code) as that collector's rule.
2. THE engine SHALL skip a collector whose current Load is at or above its rule's MaxActiveAccounts.
3. THE engine SHALL choose the remaining collector with the lowest Load, then lowest Priority, then lowest rule Code (ordinal).
4. IF the pool is not empty and every collector is at capacity, THEN THE engine SHALL decide `Unassigned` with reason `CAPACITY_EXHAUSTED`.
5. THE engine SHALL process accounts in the order: overdue days descending, then account id ascending. It SHALL update Load after each decision so that later accounts see it.

### Requirement 4: Assignment lifecycle

#### Acceptance Criteria

1. WHEN an account has no active assignment and the engine picks a collector, THE Auto_Assignment_Service SHALL create an `Active` `Auto` assignment and a history row with action `Assigned`.
2. WHEN an account has an active Auto assignment whose collector is still in the winning pool and whose day slab code is unchanged, THE engine SHALL decide `Unchanged` and SHALL write nothing.
3. WHEN an account has an active Auto assignment and its day slab code changed, or its collector is no longer in the winning pool, THE Auto_Assignment_Service SHALL mark the old assignment `Superseded`, create a new `Active` one, and write a history row with action `Reassigned`, the previous collector, and the new collector.
4. WHEN an account has an active Manual assignment whose collector is active, THE engine SHALL decide `Unchanged` with reason `MANUAL_LOCK`.
5. WHEN an account has an active Manual assignment whose collector is inactive, THE engine SHALL evaluate the account like an unassigned one and a new assignment SHALL replace it (action `Reassigned`, reason `COLLECTOR_INACTIVE`).
6. WHEN an account holds an active assignment from an earlier or the same demand period, is inside the run scope, and is no longer an overdue account, AND every Demand run used by the run has status `Completed` (none is `PartiallyFailed`), THE Auto_Assignment_Service SHALL set the assignment to `Released` and write a history row with action `Released` and reason `NO_LONGER_OVERDUE`. IF any Demand run is `PartiallyFailed`, THE Auto_Assignment_Service SHALL NOT release any assignment, because missing rows may be failures and not cures.
7. THE database SHALL allow at most one `Active` assignment per account (unique filtered index).
8. WHEN the engine decides `Unassigned`, THE Auto_Assignment_Service SHALL write a history row with action `Unassigned` and the reason code, and SHALL NOT create an assignment. IF the account held an active assignment, THE Auto_Assignment_Service SHALL set that assignment to `Released`.
9. WHEN the engine decides `Unchanged`, THE Auto_Assignment_Service SHALL refresh the stored classification fields (day slab, severity, overdue days, overdue amount, period, bucket version) of the existing assignment and SHALL NOT write a history row.

### Requirement 5: Run assignment

**User Story:** As a Collections Supervisor, I want assignment to happen automatically after each Demand run, and to start it by hand when needed.

#### Acceptance Criteria

1. WHEN a supervisor starts a run for an LOB (with optional period, optional Branch, optional DryRun), THE Auto_Assignment_Service SHALL use the latest completed Demand run revision of that LOB for the period, or for the latest period when none is given.
2. IF no completed Demand run exists for the LOB and period, THEN THE Auto_Assignment_Service SHALL return HTTP 404 with code `ERR-DCA-404`.
3. IF no Aging Bucket configuration exists, THEN THE Auto_Assignment_Service SHALL return HTTP 409 with code `ERR-DCA-409` and the message that aging buckets are not configured.
4. THE run SHALL record the Aging Bucket version it used, counts (evaluated, assigned, reassigned, unchanged, released, unassigned), actor, correlation id, start and end times, and a final status `Completed`, `CompletedWithExceptions` (some unassigned), or `Failed`.
5. THE run SHALL apply all changes in one database transaction. WHEN the run fails, no assignment change SHALL remain, and a `Failed` run record with a safe reason SHALL be saved.
6. THE run SHALL be idempotent per key. The worker key is `demand:{demandRunId}:{revision}`. A manual run uses the `Idempotency-Key` header, or a new key when none is given. WHEN a run with the same key exists, THE Auto_Assignment_Service SHALL return that run and SHALL NOT repeat it.
7. WHEN DryRun is true, THE Auto_Assignment_Service SHALL return the summary and up to 500 decisions and SHALL write nothing.
8. THE Auto_Assignment_Worker SHALL poll at the configured interval, SHALL start a period's run only on a business day after its Demand Run Date and not before the configured local time (default 01:00), SHALL run for each LOB's latest completed Demand run revision that has no assignment run, SHALL use the actor `system:auto-assignment`, and SHALL do nothing when `Enabled` is false.
9. WHEN two worker instances race for the same key, exactly one run SHALL be stored and the other SHALL stop without error.

### Requirement 6: Overdue account source

#### Acceptance Criteria

1. THE Auto_Assignment_Service SHALL read overdue accounts through `IOverdueAccountSource` (account, customer, branch, LOB, overdue days, overdue amount, demand period).
2. THE default source SHALL read only `Monthly` Demand runs, and SHALL read Demand rows of the current revision of every completed Demand run of the LOB and period (a period can have several runs when runs are scoped to different branches), with row status `Completed` and `Arrears > 0`, and SHALL compute overdue days from the Demand Run Date as in Assumption A2.
3. THE overdue-days computation SHALL be a pure function that is covered by tests.

### Requirement 7: History and queries

#### Acceptance Criteria

1. THE Auto_Assignment_Service SHALL keep Assignment History permanently. It SHALL NOT update or delete history rows.
2. WHEN an authorized user lists assignments, THE Auto_Assignment_Service SHALL support filters (collector, branch, LOB, day slab code, status, source, account id), default status `Active`, and paging.
3. WHEN an authorized user requests history for an account, THE Auto_Assignment_Service SHALL return it newest first with previous and new collector, action, source, reason, run id, actor, and time.
4. WHEN an authorized user lists runs or opens a run, THE Auto_Assignment_Service SHALL return summaries; for one run it SHALL also return its exceptions (history rows with action `Unassigned`).
5. THE Auto_Assignment_Service SHALL expose reference lists for the UI: active Debt Collectors, Current day slab codes, active LOBs, and active Branches.

### Requirement 8: Shared model for manual reassignment (FINNOVA-69)

#### Acceptance Criteria

1. THE assignment and history tables SHALL support `Manual` source rows so that FINNOVA-69 can write to them without schema change.
2. THE history table SHALL carry Action values `ManualReassigned` and Source `Manual`, previous and new collector, actor, UTC time, and a remarks field.

### Requirement 9: Authorization and security

#### Acceptance Criteria

1. THE Auto_Assignment_Service SHALL require an authenticated caller on every endpoint and the program access in Assumption A15.
2. THE Auto_Assignment_Service SHALL take the actor id from the validated JWT principal only.
3. THE Auto_Assignment_Service SHALL NOT log or return customer names, phone numbers, or other personal data. Responses carry ids and codes only.
4. THE Auto_Assignment_Worker SHALL NOT need a user token. It SHALL call the application layer directly with the system actor.

### Requirement 10: Error handling

#### Acceptance Criteria

1. THE Auto_Assignment_Service SHALL return RFC 7807 problem details with `code` and `correlationId`.
2. Codes: `ERR-DCA-400` validation, `ERR-DCA-404` not found, `ERR-DCA-409` conflict (duplicate code, duplicate rule, idempotency or concurrency, aging buckets not configured), `ERR-DCA-500` unexpected.

### Requirement 11: Collections UI (Finnova-UI)

#### Acceptance Criteria

1. THE Collections_UI SHALL provide an **Allocation Rules** screen: list with filters, create and edit dialog, activate and deactivate.
2. THE Collections_UI SHALL provide an **Assignment Runs** screen: start run (LOB, optional period and branch, dry-run switch), run list, run detail with counts and exceptions, and dry-run result table.
3. THE Collections_UI SHALL provide an **Assignments** screen: list with filters and a history drawer per account.
4. THE Collections_UI SHALL show reason codes with plain English text.
5. WHEN the API returns 409, THE Collections_UI SHALL show the message and keep the user's input.

### Requirement 12: Non-functional

#### Acceptance Criteria

1. THE run SHALL handle at least 50,000 overdue accounts in one run (target: under 5 minutes on the reference database, so reports are ready by the afternoon of the day after the Demand Run Date), by loading accounts, rules, and current assignments in bulk and saving in batches of 1,000 inside one transaction.
2. THE engine SHALL do no database or network calls.

### Requirement 13: Tests

#### Acceptance Criteria

1. Backend tests SHALL cover: rule validation, specificity, load balancing, capacity, sticky, bucket change, manual lock, inactive collector, release, exceptions, idempotent replay, dry run, and the overdue-days function.
2. FsCheck properties (min 100 iterations) SHALL show: every decision picks a collector that satisfies the rule criteria; no collector exceeds its cap; the engine is deterministic; a second run on its own output changes nothing (idempotence).
3. Frontend Vitest tests SHALL cover the service (mock), the rule dialog validation, and the run screen dry-run flow.
