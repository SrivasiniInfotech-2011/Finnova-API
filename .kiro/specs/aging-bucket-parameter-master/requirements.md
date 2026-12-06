# Requirements Document

## Introduction

The Aging Bucket Parameter Master (JIRA: FINNOVA-68, Epic: FINNOVA-29 Debt Collection) lets a Collections Operations Head define how overdue accounts are bucketed: **Days slabs** (how many days overdue), **Value slabs** (how large the overdue amount is, in four severity rows), and a **Classification Category** per day slab. The saved configuration is the single source of truth used for reporting, provisioning, and **automatic Debt Collector allocation** (spec `debt-collector-auto-assignment`).

This spec is a **prerequisite** discovered while specifying automatic Debt Collector assignment: FINNOVA-68 has no spec yet, and the assignment engine needs a stable, versioned bucket definition and a read-only resolver contract.

The configuration is a single global (company-wide) set, saved as an immutable, numbered **version**. Saving replaces the whole set (days slabs + value slabs) in one transaction. Older versions stay readable. The feature is hosted in `Finnova.SystemAdminService`, reached through `Finnova.ApiGateway`. The UI is implemented in Finnova-UI. India-only, English-only, no RTL.

### Dependencies and Cross-Cutting Assumptions

- **Assumption A1 (Scope, repaired to FRS 5.4.1/5.4.2):** A configuration belongs to one scope: **Company** (LOB and Branch blank), **LOB**, **Branch**, or **LOB and Branch**. One scope mode (`AgingBucket:ScopeMode`, default `Company`) applies to every configuration, as FRS 5.4.2 requires. Versions are numbered per scope. Consumers resolve an account's configuration in the order exact (LOB, Branch), Branch only, LOB only, Company.
- **Assumption A2 (Whole-set save):** Create and modify are one operation, "publish a new version". There are no per-row create/update/delete endpoints.
- **Assumption A3a (Day slab description, FRS 5.5 item 5):** Each day slab has a required English Description, max 50 characters (the FRS shows 10, which is too short for text such as `31-60 days`).
- **Assumption A3b (Code is consistent across scopes):** A day slab code keeps one Category in every scope, so allocation rules and reports read it the same everywhere. Publish rejects a clash.
- **Assumption A3 (Day slab code):** Each day slab has a user-supplied stable `Code` (for example `B1`, uppercase letters, digits, underscore, max 20). Downstream rules reference the code, not the row id, so rules survive new versions.
- **Assumption A4 (Last day slab):** The last day slab need not end at 999. Any overdue day count above the last `To Day` is classified into the last slab.
- **Assumption A5 (Value slab meaning):** Each severity row has an inclusive integer `From Value` and `To Value` (INR, whole rupees). The first starts at 0, rows are contiguous (`From` of row N+1 = `To` of row N + 1), and the `Very High` row has no upper limit. Amounts are floored to whole rupees before matching.
- **Assumption A6 (Category per day slab):** The Classification Category (`Dlinq`, `Legal`, `Repos`, `Wrtoff`, `Oth`) is attached to each **day** slab.
- **Assumption A7 (Permissions):** Reuses the `ProgramAccess` model with a new program `AgingBucketMaster` under the `System Admin` role center. `Admin` and `SystemAdmin` roles pass as for other masters.
- **Assumption A8 (Delete):** No delete. History is kept through versions.
- **Note (Localization):** India-only, English-only. Value slab labels are `Low`, `Medium`, `High`, `Very High`.

## Glossary

- **Aging Bucket Configuration**: One saved version of the day slabs and value slabs.
- **Version**: Increasing integer (1, 2, 3...). Exactly one version is **Current**.
- **Day Slab**: A row with `Code`, `From Day`, `To Day`, and `Category`.
- **Value Slab**: A row with `Severity`, `From Value`, `To Value`.
- **Severity**: `Low`, `Medium`, `High`, `Very High`.
- **Category**: `Dlinq` (Delinquent), `Legal` (Legal Action / Court Cases), `Repos` (Repossession), `Wrtoff` (Written Off), `Oth` (Others).
- **Aging Bucket Snapshot**: An in-memory, read-only view of one version that can classify `(overdue days, overdue amount)`.
- **Aging_Bucket_Service**: The backend slice that publishes and reads configurations.
- **Aging_Bucket_Admin_UI**: The React screen in Finnova-UI.

## Requirements

### Requirement 1: Publish an aging bucket configuration

**User Story:** As a Collections Operations Head, I want to save day slabs and value slabs together, so that accounts are bucketed consistently.

#### Acceptance Criteria

1. WHEN an authorized user submits a valid set of day slabs and exactly four value slabs, THE Aging_Bucket_Service SHALL persist them as a new Version, mark it Current, mark the previous Current version not current, and return the saved configuration.
2. WHEN a publish succeeds, THE Aging_Bucket_Service SHALL do the demotion of the previous version and the insert of the new version in one transaction.
3. THE request SHALL carry `ExpectedVersion` (the Current version number the user loaded, or null when none exists).
4. IF `ExpectedVersion` does not equal the Current version number, THEN THE Aging_Bucket_Service SHALL reject the request with HTTP 409 and code `ERR-AGB-409` and SHALL NOT change data.
5. THE Aging_Bucket_Service SHALL record the acting user (from the JWT principal, not the body) and the UTC time on each version.
6. WHERE a `Remarks` text is supplied, THE Aging_Bucket_Service SHALL store it (max 500 characters).

### Requirement 2: Day slab rules

**User Story:** As a Collections Operations Head, I want day slabs to have no gaps or overlaps, so that every overdue day count falls in exactly one slab.

#### Acceptance Criteria

1. THE Aging_Bucket_Service SHALL require at least one day slab.
2. THE Aging_Bucket_Service SHALL require `From Day` and `To Day` to be integers from 0 to 999, with `To Day` greater than or equal to `From Day`.
3. THE Aging_Bucket_Service SHALL require the first slab (lowest `From Day`) to start at day 0.
4. IF a slab starts on or before the `To Day` of the previous slab, THEN THE Aging_Bucket_Service SHALL reject the request with the message `Day range overlaps with existing slab (<from>-<to>)` naming the previous slab.
5. IF a slab starts after the previous `To Day` + 1, THEN THE Aging_Bucket_Service SHALL reject the request with a message that names the previous slab and the required start day.
6. THE Aging_Bucket_Service SHALL require each `Code` to match `^[A-Z0-9_]{1,20}$` and be unique within the configuration.
7. THE Aging_Bucket_Service SHALL require `Category` to be one of `Dlinq`, `Legal`, `Repos`, `Wrtoff`, `Oth`.

### Requirement 3: Value slab rules

**User Story:** As a Collections Operations Head, I want exactly four severity rows, so that overdue amounts map to Low, Medium, High, or Very High.

#### Acceptance Criteria

1. THE Aging_Bucket_Service SHALL require exactly four value slabs with severities `Low`, `Medium`, `High`, `Very High`, in that order, each once.
2. IF the request has a different number of value slabs, THEN THE Aging_Bucket_Service SHALL reject it with the message `Value Slabs must contain exactly 4 rows: Low, Medium, High, Very High`.
3. THE Aging_Bucket_Service SHALL require integer values only, `From Value` of at least 0, and the `Low` row to start at 0.
4. THE Aging_Bucket_Service SHALL require rows to be contiguous: `From Value` of row N+1 equals `To Value` of row N plus 1.
5. THE Aging_Bucket_Service SHALL require `To Value` greater than or equal to `From Value` for rows `Low`, `Medium`, `High`, and SHALL require the `Very High` row to have no `To Value`.

### Requirement 3a: Scope (FRS 5.4.1, 5.4.2)

#### Acceptance Criteria

1. THE request SHALL carry an optional Line of Business and an optional Branch. Blank means all.
2. THE Aging_Bucket_Service SHALL validate the LOB and Branch against the configured scope mode (`Company`: both blank; `Lob`: LOB only; `Branch`: Branch only; `LobBranch`: both) and SHALL reject a mismatch with HTTP 400 `ERR-AGB-400` naming the mode.
3. WHERE LOB or Branch is supplied, THE Aging_Bucket_Service SHALL require it to exist and be active.
4. THE Aging_Bucket_Service SHALL keep one Current version per scope and number versions per scope.
5. IF a day slab code is already used with another Category in another scope's Current version, THEN THE Aging_Bucket_Service SHALL reject the publish.
6. THE Aging_Bucket_Service SHALL require each day slab Description (max 50).
7. THE Aging_Bucket_Service SHALL list the Current configuration of every scope (FRS 5.4.7 query grid) and SHALL expose the scope mode to the UI.

### Requirement 4: Query configurations

**User Story:** As a Collections Supervisor, I want to see the current slabs and earlier versions.

#### Acceptance Criteria

1. WHEN an authorized user requests the Current configuration, THE Aging_Bucket_Service SHALL return it with day slabs ordered by `From Day` and value slabs ordered Low to Very High.
2. IF no configuration exists, THEN THE Aging_Bucket_Service SHALL return HTTP 404 with code `ERR-AGB-404`.
3. WHEN an authorized user lists versions, THE Aging_Bucket_Service SHALL return them newest first with number, current flag, creator, time, remarks, and day slab count.
4. WHEN an authorized user requests a version by number, THE Aging_Bucket_Service SHALL return that version, or HTTP 404 with code `ERR-AGB-404`.

### Requirement 5: Immutable history

#### Acceptance Criteria

1. THE Aging_Bucket_Service SHALL NOT modify or delete a saved version, except to clear its Current flag when a newer version is published.
2. THE database SHALL allow at most one Current version, enforced by a unique filtered index.

### Requirement 6: Read-only classification contract

**User Story:** As the debt collector assignment engine, I want to classify an account without knowing table details.

#### Acceptance Criteria

0. THE Aging_Bucket_Service SHALL expose a pure `AgingBucketResolver` that picks the Current snapshot for an account's LOB and Branch (exact, Branch only, LOB only, Company).
1. THE Aging_Bucket_Service SHALL expose a pure `AgingBucketSnapshot` that classifies `(overdueDays, overdueAmount)` into `DaySlabCode`, `Category`, `Severity`, and the configuration `Version`.
2. WHEN `overdueDays` is greater than the last `To Day`, THE snapshot SHALL classify into the last day slab (Assumption A4).
3. IF `overdueDays` is negative, THEN THE snapshot SHALL return no classification.
4. THE snapshot SHALL floor `overdueAmount` to whole rupees and treat negative amounts as 0 before matching a value slab.

### Requirement 7: Authorization and security

#### Acceptance Criteria

1. THE Aging_Bucket_Service SHALL require an authenticated caller on every endpoint.
2. THE Aging_Bucket_Service SHALL require program access `AgingBucketMaster` / `Query` for reads and `Modify` for publish.
3. THE Aging_Bucket_Service SHALL take the actor id from the validated JWT principal only.

### Requirement 8: Error handling

#### Acceptance Criteria

1. THE Aging_Bucket_Service SHALL return RFC 7807 problem details with `code` and `correlationId`.
2. Validation failures SHALL return HTTP 400 with `ERR-AGB-400`, listing every failed rule.
3. An unexpected error SHALL return HTTP 500 with `ERR-AGB-500` and no internal detail.

### Requirement 9: Admin UI (Finnova-UI)

#### Acceptance Criteria

1. THE Aging_Bucket_Admin_UI SHALL show an editable Days grid (Code, From Day, To Day, Category) and a Value grid (Severity, From Value, To Value).
2. WHEN the Value grid has four rows, THE Aging_Bucket_Admin_UI SHALL disable the add-row action.
3. THE Aging_Bucket_Admin_UI SHALL run the same overlap, gap, and value rules before it calls the API and SHALL show the same messages.
4. WHEN the API returns 409, THE Aging_Bucket_Admin_UI SHALL tell the user to reload and SHALL keep their edits visible.
5. THE Aging_Bucket_Admin_UI SHALL show the Category with its full name (for example `Dlinq - Delinquent`).
6. THE Aging_Bucket_Admin_UI SHALL show the version history list.

### Requirement 10: Tests

#### Acceptance Criteria

1. Backend tests SHALL cover each validation rule, the version switch, the concurrency conflict, and the classification snapshot, including one FsCheck property (min 100 iterations): any contiguous slab set validates and classifies every day from 0 to 999.
2. Frontend tests (Vitest + React Testing Library) SHALL cover the client validation, the mock service, and the page add-row limit.
