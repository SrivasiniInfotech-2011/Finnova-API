# Requirements Document

## Introduction

Jira FINNOVA-69 introduces **Manual Bucket Classification & Dues Reassignment** for Debt Collection. The feature allows an authorized Collections Supervisor to review the most recent eligible monthly Demand run for a selected Line of Business (LOB), Branch/Location, and Debt Collector, then manually reassign selected contract dues to another Debt Collector or reclassify selected dues to another canonical category.

The feature supports two separate operation modes:

- **Debt Collector Reassigned**: changes the effective Debt Collector assignment for selected demand dues while preserving the category.
- **Category Reassigned**: changes the effective delinquency category for selected demand dues while preserving the Debt Collector assignment.

The supervisor can apply an operation to all dues for a contract or to selected `Due Sl No` rows. Each committed change is an immutable operational overlay linked to the authoritative Demand Processing output. The feature does not create duplicate Demand rows, Account rows, Customer rows, LOB rows, Branch/Location rows, Debt Collector rows, or category master rows, and it does not mutate a published Demand Snapshot. Effective reads combine the retained Demand row with the latest valid manual classification or assignment decision for that row.

The supplied screenshot is authoritative for the screen shape. The page title is `MANUAL BUCKET CLASSIFICATION - VIEW`. The screen displays Debt Collector Information fields for `Line of Business`, `Location`, and `Debt Collector`; Transfer Dues Informations radio options `Debt Collector Reassigned` and `Category Reassigned`; a grid with `Prime Account Number`, `Sub Account Number`, `Demand Month`, `Due Amount`, `From Category`, `To Category`, `Current Category`, and `Transfer Date`; and `Save`, `Clear`, and `Cancel` actions. Screenshot examples such as `HP - Hire Purchase`, `CHENNAI`, `SYSADM - System Admin`, `Repossession`, `Others`, and `Delinquent` are English display examples only. The implementation must resolve display values from canonical sources and must not seed these examples unless authoritative records already exist.

The backend scope is `e:\Finnova\Finnova-API`. The frontend scope is `E:\Finnova\Finnova-UI\Finnova-UI`. The backend follows ASP.NET Core, MediatR CQRS, FluentValidation, EF Core, SQL Server, ProblemDetails, JWT Bearer, and YARP conventions. The frontend follows React 18, TypeScript, Vite, Material UI, the shared axios instance, service interface/real/mock/toggle modules, and React hooks. Redux and RxJS are out of scope.

## Glossary

- **Manual Bucket Classification & Dues Reassignment**: The FINNOVA-69 operational capability for applying authorized manual Debt Collector or category changes to selected dues from an eligible monthly Demand run.
- **Manual_Bucket_Service**: The backend application service and API that loads eligible Demand rows, validates manual operations, persists effective overlays, and returns audit-safe results.
- **Manual_Bucket_UI**: The React and Material UI screen titled `MANUAL BUCKET CLASSIFICATION - VIEW`.
- **Collections Supervisor**: An authenticated actor authorized by the configured Collections Supervisor policy or the configured administrator override to view and submit manual operations.
- **Demand Processing**: The authoritative capability that creates the monthly Demand run, Demand Snapshot, Demand Row, and Demand Batch. FINNOVA-69 reads Demand output and does not change Demand Processing ownership.
- **Eligible Monthly Demand Run**: The latest Demand run for the selected LOB, Location scope, and Debt Collector that has a published successful Demand Snapshot, a monthly Frequency, a valid retained period, and rows visible within the supervisor's authorization scope.
- **Demand Row**: The authoritative account-level row from a published Demand Snapshot, including contract/account identifiers, due identity, Demand Month, Due Amount, current collector/category references, and branch/location dimensions.
- **Due Sl No**: The authoritative serial identifier for one due within a contract. The exact source field name is a compatibility gate; FINNOVA-69 stores the canonical identifier and does not generate a replacement serial.
- **Contract**: The business grouping identified by the authoritative Prime Account Number and Sub Account Number relationship. A contract may contain multiple Due Sl No rows.
- **Prime Account Number**: The canonical identifier for the primary account or contract grouping displayed by the screen.
- **Sub Account Number**: The canonical identifier for the sub-account or contract component displayed by the screen.
- **Debt Collector**: The canonical collector reference assigned to a Demand Row. FINNOVA-69 stores a `DebtCollectorId` or canonical Lookup Value identifier and does not create a collector master.
- **Location**: The authoritative Branch/Location reference used by Demand Processing and scope authorization. FINNOVA-69 stores a `LocationId` and does not create a duplicate Branch or Location table.
- **Classification Category**: The canonical delinquency category associated with a Demand Row and selected by the Category Reassigned operation.
- **Delinquent Provision Master**: The authoritative Delinquent Provision Rate & Parameter Master described by FINNOVA-15. FINNOVA-69 consumes its canonical category references and does not change its ownership or configuration.
- **Operation Mode**: The selected manual action, either `DebtCollectorReassigned` or `CategoryReassigned`.
- **Due Granularity**: The selection level of a manual operation: `AllContractDues` for every eligible due under a contract, or `SelectedDueSlNo` for explicitly selected Due Sl No rows.
- **Manual Overlay**: A FINNOVA-69 record that changes the effective collector or category for one Demand Row without changing the immutable Demand Snapshot.
- **Effective Transfer Date**: The India business date on which the selected manual collector or category decision becomes effective.
- **India Business Date**: A calendar date interpreted in the approved India business timezone, `Asia/Kolkata`, without a time-of-day component.
- **Supervisor Remarks**: Required English operational text supplied by the supervisor to explain the manual decision.
- **Source Fingerprint**: A stable identity composed from the selected Demand Snapshot/period, operation mode, due granularity, source rows, target reference, effective date, and normalized remarks.
- **Idempotency Key**: A caller-supplied key that makes a retried submission return the original result when the normalized request fingerprint is identical and rejects conflicting reuse.
- **Optimistic Concurrency Token**: The row-version or equivalent token returned with the source rows and required for Save so a stale screen cannot overwrite a newer manual decision.
- **Already Processed Row**: A Demand Row that already has a committed manual overlay for the same effective classification/assignment decision or is locked by a completed operational process.
- **Locked Row**: A Demand Row that the authoritative Demand or downstream collection process marks unavailable for manual change.
- **Scope**: The normalized combination of LOB, Location, source Debt Collector, and the selected eligible monthly Demand period.
- **Transfer Audit Entry**: An immutable record of a committed manual operation, including previous and new references, effective date, remarks, actor, source period, selected due identity, and UTC audit timestamp.
- **Trusted JWT Actor**: The actor identifier and claims extracted by the API from a validated JWT; request-body actor values are not trusted.
- **ProblemDetails**: The platform's RFC 7807 error response containing an HTTP status, stable machine-readable code, English detail, correlation identifier, and field-level validation details where applicable.
- **Manual_Bucket_Operation**: A persisted operation containing one mode, one due granularity, one target reference, one effective date, normalized remarks, and its selected Demand Row identities.
- **EARS**: Easy Approach to Requirements Syntax using Ubiquitous, Event-driven, State-driven, Unwanted-event, Optional-feature, and Complex patterns.

## Dependencies and Assumptions

- **Assumption A1, backend host and gateway route:** FINNOVA-69 is initially hosted in the existing `Finnova.AccountsService` because Demand Processing output is owned and exposed there. The canonical API route is assumed to be under the Accounts gateway route, and the UI may use the existing UI-composed gateway alias convention. The exact canonical and alias paths must be confirmed against the current YARP configuration before implementation. No new backend host is created.
- **Assumption A2, Demand source contract:** Demand Processing remains the authoritative source for published monthly Demand Snapshots and Demand Rows. FINNOVA-69 reads the latest eligible monthly snapshot for the requested scope, retains its snapshot/version/period identity, and stores overlays against Demand Row identities. FINNOVA-69 does not recalculate demand, create duplicate demand, or update the Demand Snapshot.
- **Assumption A3, latest-period selection:** A scope query resolves the latest eligible monthly Demand Run by business period descending and then deterministic run/revision ordering. A published successful Demand Snapshot is required. If no eligible monthly run exists, the service returns a stable `NO_ELIGIBLE_DEMAND_RUN` response and does not create an operation. Whether the UI later exposes an explicit historical Demand Month selector is a design decision; the initial screen is assumed to display the resolved latest period.
- **Assumption A4, authoritative LOB and Location:** LOB and Location are resolved through existing authoritative masters and canonical identifiers. Location is the authoritative Branch/Location source. FINNOVA-69 does not create or duplicate either master.
- **Assumption A5, authoritative Debt Collector source:** The compatibility gate must identify the existing Debt Collector source and its active-state contract. If no authoritative Debt Collector source exists, FINNOVA-69 uses existing Lookup Value entries as the canonical source after confirmation, stores the Lookup Value identifier, and does not create a Debt Collector master. Free-text collector names are never persisted as references.
- **Assumption A6, authoritative category source:** Category identifiers are resolved from the Delinquent Provision Rate & Parameter Master or its approved read-only category/resolver contract. If that master does not expose the required category source, the compatibility gate uses existing Lookup Value entries as the canonical category source after confirmation. FINNOVA-69 does not create a category table or alter FINNOVA-15 configuration. Free-text category names are never persisted as references.
- **Assumption A7, source row dimensions:** Each Demand Row has canonical LOB, Location, Debt Collector, category, Prime Account Number, Sub Account Number, Demand Month, Due Amount, Due Sl No, and an optimistic concurrency token or equivalent source version. Missing source dimensions are data-quality failures and cannot be manually changed.
- **Assumption A8, operation mode separation:** `DebtCollectorReassigned` requires a new active Debt Collector and preserves category. `CategoryReassigned` requires a new valid category and preserves Debt Collector. One submission contains exactly one operation mode and cannot change both references.
- **Assumption A9, due granularity:** The initial UI supports an explicit choice between all eligible dues for a selected contract and selected Due Sl No rows. A contract-level operation expands to all eligible due rows for the selected Prime Account Number/Sub Account Number within the resolved Demand Snapshot. A Due Sl No operation changes only the explicitly selected rows.
- **Assumption A10, target equality:** A collector operation whose target Debt Collector equals the current effective Debt Collector and a category operation whose target category equals the current effective category are rejected as `NO_EFFECTIVE_CHANGE`; a successful no-op does not create an overlay or audit entry.
- **Assumption A11, effective date:** Effective Transfer Date is required, stored as an India Business Date in `Asia/Kolkata`, and returned without a time component. The initial release permits a valid past, current, or future business date; whether future dates require a separate approval workflow is deferred. Technical created/updated/audit timestamps are UTC.
- **Assumption A12, remarks:** Supervisor Remarks are required, trimmed, English-only operational text, and have a proposed maximum of 1,000 characters. The exact maximum is a compatibility gate; empty or whitespace-only remarks are invalid.
- **Assumption A13, already processed and locked rows:** A row with a prior committed overlay for the same operation target/effective decision is already processed and cannot be duplicated. A row locked by Demand Processing or an approved downstream collection process is not eligible. A mixed selection containing any already processed or locked row fails atomically rather than partially applying the remaining rows. A separate reversal/undo workflow is out of scope unless approved.
- **Assumption A14, overlay precedence:** For a Demand Row with multiple historical manual overlays, the effective collector/category is the latest committed overlay by effective business date, with commit sequence as the deterministic tie-breaker. Historical overlays remain immutable. A new operation must use the current effective values and cannot overwrite prior history.
- **Assumption A15, duplicate submission:** Save requires an Idempotency-Key. Reuse with the same normalized fingerprint returns the original committed result without new overlays or audit entries. Reuse with a different fingerprint returns HTTP 409 and changes no data.
- **Assumption A16, atomicity:** All selected rows in one Manual_Bucket_Operation, including contract expansion, overlay rows, and audit entries, commit in one database transaction. Any validation, reference, concurrency, uniqueness, or audit failure rolls back the entire operation.
- **Assumption A17, concurrency:** Save requires the source row version/concurrency token read by the supervisor. A stale token, changed current effective value, or concurrent overlay causes HTTP 409 with no partial writes. Database uniqueness and transaction isolation protect against concurrent duplicate operations.
- **Assumption A18, authorization and scope:** All reads and writes require JWT authentication. The configured Collections Supervisor policy protects the feature, with a configured SystemAdmin/admin override. A missing or invalid JWT returns 401; an authenticated caller without the configured policy returns 403. The actor's LOB, Location, and Debt Collector scope is enforced server-side, and request display labels cannot grant access.
- **Assumption A19, audit:** Every committed overlay writes one immutable Transfer Audit Entry in the same transaction. Rejected, unauthorized, stale, duplicate-conflict, and no-effect requests write no audit entry. Audit entries have no update or delete API.
- **Assumption A20, retention:** Manual overlays and audit history are retained according to the platform's configured retention and legal policy. FINNOVA-69 does not hard-code a purge duration or expose a purge operation.
- **Assumption A21, API response security:** Client requests cannot supply authoritative actor identity, current collector/category, Demand totals, Demand Snapshot identity, or audit timestamps. The API derives those values from trusted claims and authoritative persisted sources.
- **Assumption A22, UI service toggle:** The frontend adds interface, real axios, mock, and toggle service modules selected by `VITE_USE_MOCK_API`. Mock data uses canonical-shaped identifiers and English display values but does not introduce seed records or bypass validation semantics.
- **Assumption A23, localization:** Finnova is India-only and English-only. All labels, statuses, validation messages, categories, examples, test data, and mock values are English. No bilingual fields, translation scaffolding, Arabic/non-English values, RTL support, or `dir="rtl"` behavior is introduced.
- **Assumption A24, dependency ownership:** Demand Processing owns Demand runs, snapshots, rows, due amounts, and demand calculation. The Delinquent Provision Parameter Master owns provision configuration and category policy. FINNOVA-69 consumes both dependencies through read-only contracts and owns only manual operations, effective overlays, and immutable transfer audit records.

## Requirements

### Requirement 1: Resolve the eligible monthly Demand population

**User Story:** As a Collections Supervisor, I want to filter the latest monthly Demand population by LOB, Location, and Debt Collector, so that manual changes apply only to the intended collection portfolio.

#### Acceptance Criteria

1. WHEN an authorized supervisor requests the manual-bucket population, THE Manual_Bucket_Service SHALL validate the canonical LOB, Location, and Debt Collector identifiers before reading Demand rows.
2. WHEN the scope identifiers are valid, THE Manual_Bucket_Service SHALL resolve the latest eligible monthly Demand Run for the selected LOB, Location, and Debt Collector.
3. WHEN an eligible monthly Demand Run is resolved, THE Manual_Bucket_Service SHALL return the Demand Snapshot identifier, snapshot version, Demand Month, LOB, Location, and current Debt Collector scope.
4. WHEN the eligible Demand Snapshot contains rows, THE Manual_Bucket_Service SHALL return rows whose effective source scope matches the selected LOB, Location, and Debt Collector.
5. WHEN a Demand Row has a committed manual overlay, THE Manual_Bucket_Service SHALL return the row's effective collector and category together with the authoritative original Demand values and overlay history indicator.
6. WHEN no eligible monthly Demand Run exists for the normalized scope, THE Manual_Bucket_Service SHALL return `NO_ELIGIBLE_DEMAND_RUN` without creating a Manual_Bucket_Operation.
7. IF a supplied LOB, Location, or Debt Collector identifier does not resolve to an active authorized canonical reference, THEN THE Manual_Bucket_Service SHALL return a field-specific validation ProblemDetails response without reading or exposing Demand rows.
8. IF a Demand Row lacks a required canonical identifier or source version, THEN THE Manual_Bucket_Service SHALL exclude the row from manual selection and retain a data-quality diagnostic.

### Requirement 2: Render the screenshot-aligned Manual Bucket Classification screen

**User Story:** As a Collections Supervisor, I want a screen that matches the approved manual bucket classification layout, so that I can review and submit collection changes consistently.

#### Acceptance Criteria

1. WHEN an authorized supervisor opens the feature, THE Manual_Bucket_UI SHALL display the title `MANUAL BUCKET CLASSIFICATION - VIEW`.
2. WHEN the screen is displayed, THE Manual_Bucket_UI SHALL display Debt Collector Information fields labeled `Line of Business`, `Location`, and `Debt Collector`.
3. WHEN the screen is displayed, THE Manual_Bucket_UI SHALL display Transfer Dues Informations radio options labeled `Debt Collector Reassigned` and `Category Reassigned`.
4. WHEN the population is loaded, THE Manual_Bucket_UI SHALL display grid columns `Prime Account Number`, `Sub Account Number`, `Demand Month`, `Due Amount`, `From Category`, `To Category`, `Current Category`, and `Transfer Date`.
5. WHEN the screen is displayed, THE Manual_Bucket_UI SHALL display `Save`, `Clear`, and `Cancel` actions.
6. WHEN the supervisor selects `Clear`, THE Manual_Bucket_UI SHALL clear unsaved scope, mode, due selection, target selection, effective date, and remarks without calling the Save endpoint.
7. WHEN the supervisor selects `Cancel`, THE Manual_Bucket_UI SHALL discard unsaved changes and navigate to the configured collection navigation destination without changing persisted data.
8. WHEN the supervisor changes Operation Mode to `Debt Collector Reassigned`, THE Manual_Bucket_UI SHALL present an active target Debt Collector selector and SHALL preserve the current category as the unchanged source value.
9. WHEN the supervisor changes Operation Mode to `Category Reassigned`, THE Manual_Bucket_UI SHALL present an active target category selector and SHALL preserve the current Debt Collector as the unchanged source value.
10. WHEN the population is loading or Save is processing, THE Manual_Bucket_UI SHALL disable conflicting scope, row-selection, and Save actions until the current request completes or fails.
11. WHERE the real service toggle is disabled, THE Manual_Bucket_UI SHALL use the mock service through the same interface and SHALL preserve the same loading, validation, success, and error states.

### Requirement 3: Select operation mode and due granularity

**User Story:** As a Collections Supervisor, I want to distinguish collector reassignment from category reassignment and choose contract-level or Due Sl No-level scope, so that the operation affects exactly the intended dues.

#### Acceptance Criteria

1. WHEN a supervisor selects `Debt Collector Reassigned`, THE Manual_Bucket_Service SHALL require exactly one active target Debt Collector identifier and SHALL preserve each selected row's effective category.
2. WHEN a supervisor selects `Category Reassigned`, THE Manual_Bucket_Service SHALL require exactly one valid target category identifier and SHALL preserve each selected row's effective Debt Collector.
3. WHEN a supervisor selects `AllContractDues`, THE Manual_Bucket_Service SHALL expand the selected contract to every eligible Due Sl No row within the resolved Demand Snapshot.
4. WHEN a supervisor selects `SelectedDueSlNo`, THE Manual_Bucket_Service SHALL apply the operation only to the submitted Due Sl No identifiers.
5. IF a request supplies both a target Debt Collector and a target category for one operation, THEN THE Manual_Bucket_Service SHALL reject the request with `OPERATION_TARGET_MISMATCH` and SHALL persist no overlay.
6. IF a request supplies neither a target Debt Collector nor a target category, THEN THE Manual_Bucket_Service SHALL reject the request with `OPERATION_TARGET_REQUIRED` and SHALL persist no overlay.
7. IF a request supplies a Due Sl No that is not part of the resolved Demand Snapshot or selected contract, THEN THE Manual_Bucket_Service SHALL reject the request with `DUE_NOT_IN_SCOPE` and SHALL persist no overlay.
8. WHERE a contract contains multiple Due Sl No rows, THE Manual_Bucket_UI SHALL show the affected row count before Save.
9. WHERE the operation applies to all contract dues, THE Manual_Bucket_UI SHALL show the contract identifiers and resolved affected Due Sl No rows before Save.

### Requirement 4: Apply Debt Collector reassignment

**User Story:** As a Collections Supervisor, I want to move selected delinquent dues from one Debt Collector to another, so that portfolios remain balanced when staff resign or accounts escalate.

#### Acceptance Criteria

1. WHEN a valid `DebtCollectorReassigned` operation is submitted, THE Manual_Bucket_Service SHALL create one Manual Overlay per selected Demand Row with the previous effective DebtCollectorId and the new target DebtCollectorId.
2. WHEN a valid `DebtCollectorReassigned` operation is submitted, THE Manual_Bucket_Service SHALL preserve the Demand Row's effective category and category source identifier.
3. WHEN a valid `DebtCollectorReassigned` operation is committed, THE Manual_Bucket_Service SHALL return the new effective Debt Collector for every selected Demand Row.
4. WHEN a supervisor submits all eligible dues for a contract, THE Manual_Bucket_Service SHALL apply the new Debt Collector to every selected contract Due Sl No and SHALL not apply the change to dues outside the contract.
5. WHEN the target Debt Collector is inactive or outside the supervisor's authorized scope, THE Manual_Bucket_Service SHALL reject the operation with `TARGET_DEBT_COLLECTOR_INVALID` and SHALL persist no overlay.
6. IF the target Debt Collector equals the current effective Debt Collector for every selected row, THEN THE Manual_Bucket_Service SHALL reject the operation with `NO_EFFECTIVE_CHANGE` and SHALL write no audit entry.
7. IF selected rows contain mixed current Debt Collector values, THEN THE Manual_Bucket_Service SHALL record the previous collector separately for each Demand Row and SHALL apply one target collector to the selected rows.

### Requirement 5: Apply category reassignment

**User Story:** As a Collections Supervisor, I want to reclassify selected dues into another canonical category, so that escalated or otherwise changed accounts appear in the correct collection bucket.

#### Acceptance Criteria

1. WHEN a valid `CategoryReassigned` operation is submitted, THE Manual_Bucket_Service SHALL create one Manual Overlay per selected Demand Row with the previous effective category identifier and the new target category identifier.
2. WHEN a valid `CategoryReassigned` operation is submitted, THE Manual_Bucket_Service SHALL preserve the Demand Row's effective DebtCollectorId.
3. WHEN a valid `CategoryReassigned` operation is committed, THE Manual_Bucket_Service SHALL return the new effective category for every selected Demand Row.
4. WHEN the target category is inactive, unresolved, or outside the categories permitted by the Delinquent Provision Master contract, THE Manual_Bucket_Service SHALL reject the operation with `TARGET_CATEGORY_INVALID` and SHALL persist no overlay.
5. IF the target category equals the current effective category for every selected row, THEN THE Manual_Bucket_Service SHALL reject the operation with `NO_EFFECTIVE_CHANGE` and SHALL write no audit entry.
6. IF selected rows contain mixed current category values, THEN THE Manual_Bucket_Service SHALL record the previous category separately for each Demand Row and SHALL apply one target category to the selected rows.
7. THE Manual_Bucket_Service SHALL not change a Delinquent Provision Parameter Set or any other category master record when a CategoryReassigned operation commits.

### Requirement 6: Enforce row eligibility and scope

**User Story:** As a Collections Supervisor, I want invalid, locked, or already processed dues excluded from Save, so that manual operations do not overwrite a newer collection decision.

#### Acceptance Criteria

1. WHEN a Demand Row is evaluated for Save, THE Manual_Bucket_Service SHALL require the row to belong to the resolved Demand Snapshot, LOB, Location, and authorized source Debt Collector scope.
2. WHEN a Demand Row is evaluated for Save, THE Manual_Bucket_Service SHALL require the row to have a valid Due Sl No, contract identifiers, Demand Month, Due Amount, effective collector/category references, and current concurrency token.
3. WHILE a Demand Row is locked by Demand Processing or an approved downstream collection process, THE Manual_Bucket_Service SHALL mark the row ineligible and SHALL return `ROW_LOCKED` when the row is submitted.
4. WHILE a Demand Row already has the same committed effective manual decision, THE Manual_Bucket_Service SHALL mark the row already processed and SHALL return `ROW_ALREADY_PROCESSED` when the row is submitted with a different idempotency request.
5. IF any selected Demand Row is ineligible, locked, already processed, missing a required source value, or outside the authorized scope, THEN THE Manual_Bucket_Service SHALL reject the complete operation and SHALL persist no selected-row overlay.
6. IF a supervisor submits a row using a display label rather than its canonical identifier, THEN THE Manual_Bucket_Service SHALL reject the request with a canonical-reference validation error.
7. WHEN a Demand Row is displayed, THE Manual_Bucket_UI SHALL distinguish eligible, locked, and already processed rows and SHALL prevent selection of rows that the API identifies as unavailable.
8. WHEN the selected scope changes, THE Manual_Bucket_UI SHALL discard prior row selections and target values before loading the new population.

### Requirement 7: Validate dates, remarks, amounts, and identifiers

**User Story:** As a Collections Supervisor, I want Save validation to identify the exact invalid field, so that the manual decision is complete and operationally traceable.

#### Acceptance Criteria

1. WHEN a Save request is received, THE Manual_Bucket_Service SHALL require a valid LOB identifier, Location identifier, source Debt Collector identifier, Demand Snapshot identity, Operation Mode, Due Granularity, selected row or contract identities, target reference, Effective Transfer Date, Supervisor Remarks, Idempotency-Key, and concurrency tokens.
2. WHEN Effective Transfer Date is supplied, THE Manual_Bucket_Service SHALL interpret the date in `Asia/Kolkata` business-date semantics and SHALL store technical timestamps in UTC.
3. IF Effective Transfer Date is missing, malformed, or not representable as a valid India Business Date, THEN THE Manual_Bucket_Service SHALL return `EFFECTIVE_DATE_INVALID` with field-level details and SHALL persist no overlay.
4. IF Supervisor Remarks are empty or whitespace-only after trimming, THEN THE Manual_Bucket_Service SHALL return `SUPERVISOR_REMARKS_REQUIRED` and SHALL persist no overlay.
5. IF Supervisor Remarks exceed the configured maximum length after trimming, THEN THE Manual_Bucket_Service SHALL return `SUPERVISOR_REMARKS_TOO_LONG` and SHALL persist no overlay.
6. IF a submitted Demand Month, Due Amount, or source identifier differs from the authoritative Demand Row, THEN THE Manual_Bucket_Service SHALL ignore the client value for calculation and SHALL reject the operation with `SOURCE_ROW_MISMATCH` when the mismatch affects row identity or scope.
7. THE Manual_Bucket_Service SHALL copy Due Amount and Demand Month from the authoritative Demand Row and SHALL not recalculate, round, or replace the amount during reassignment.
8. WHEN the operation is valid, THE Manual_Bucket_Service SHALL trim Supervisor Remarks before persistence and SHALL preserve the approved English text.

### Requirement 8: Persist manual operations atomically and idempotently

**User Story:** As a Collections Supervisor, I want Save to commit all selected changes together and handle browser retries safely, so that a contract is never partially reassigned.

#### Acceptance Criteria

1. WHEN all selected rows, references, targets, date, remarks, scope, and concurrency tokens are valid, THE Manual_Bucket_Service SHALL persist one Manual_Bucket_Operation and all selected Manual Overlays in one database transaction.
2. WHEN a Manual_Bucket_Operation commits, THE Manual_Bucket_Service SHALL make all selected overlays visible together and SHALL return the operation identifier, affected row count, source Demand Snapshot identity, and effective values.
3. IF validation, reference lookup, concurrency validation, uniqueness validation, overlay persistence, or audit persistence fails, THEN THE Manual_Bucket_Service SHALL roll back the complete operation and SHALL leave all selected Demand Rows' effective overlays unchanged.
4. WHEN a Save request includes an Idempotency-Key and a fingerprint identical to a completed operation, THE Manual_Bucket_Service SHALL return the original operation result without creating another operation, overlay, or audit entry.
5. IF an Idempotency-Key is reused with a different normalized fingerprint, THEN THE Manual_Bucket_Service SHALL return HTTP 409 with `IDEMPOTENCY_KEY_CONFLICT` and SHALL persist no change.
6. IF a Save request omits Idempotency-Key, THEN THE Manual_Bucket_Service SHALL return `IDEMPOTENCY_KEY_REQUIRED` before persistence.
7. WHEN multiple rows are selected, THE Manual_Bucket_Service SHALL ensure one overlay identity per operation and Demand Row so an equivalent retry cannot create duplicate effective decisions.
8. WHEN the same contract is submitted concurrently by two authorized supervisors, THE Manual_Bucket_Service SHALL commit at most one conflicting operation and SHALL return a concurrency or already-processed conflict for the other operation.

### Requirement 9: Enforce optimistic concurrency

**User Story:** As a Collections Supervisor, I want stale screens rejected, so that a newer manual classification is not overwritten by an older screen.

#### Acceptance Criteria

1. WHEN a population query returns Demand Rows, THE Manual_Bucket_Service SHALL return the source row concurrency token or equivalent version for every selectable row.
2. WHEN Save is submitted, THE Manual_Bucket_Service SHALL compare each submitted token and current effective collector/category with the authoritative stored values.
3. IF any submitted token is stale, THEN THE Manual_Bucket_Service SHALL return HTTP 409 with `CONCURRENCY_CONFLICT` and SHALL persist no overlay or audit entry.
4. IF any current effective collector/category differs from the submitted source state, THEN THE Manual_Bucket_Service SHALL return HTTP 409 with `SOURCE_STATE_CHANGED` and SHALL persist no overlay or audit entry.
5. WHEN a concurrency conflict occurs, THE Manual_Bucket_UI SHALL retain the unsaved remarks and target choice, display the conflict response, and offer a reload path without silently resubmitting.
6. THE Manual_Bucket_Service SHALL use database concurrency and uniqueness controls in addition to request validation so concurrent Save requests cannot create duplicate conflicting overlays.

### Requirement 10: Record immutable transfer audit history

**User Story:** As a Collections Supervisor, I want every manual change recorded with its previous and new values, so that portfolio decisions remain accountable.

#### Acceptance Criteria

1. WHEN a Manual_Bucket_Operation commits, THE Manual_Bucket_Service SHALL record one immutable Transfer Audit Entry for each affected Demand Row in the same transaction.
2. WHEN a collector reassignment is audited, THE Manual_Bucket_Service SHALL record the previous collector identifier, new collector identifier, unchanged previous and new category identifiers, effective transfer date, Demand Month, contract identifiers, Due Sl No, Due Amount, supervisor remarks, and operation mode.
3. WHEN a category reassignment is audited, THE Manual_Bucket_Service SHALL record the previous category identifier, new category identifier, unchanged previous and new collector identifiers, effective transfer date, Demand Month, contract identifiers, Due Sl No, Due Amount, supervisor remarks, and operation mode.
4. WHEN a Transfer Audit Entry is written, THE Manual_Bucket_Service SHALL record the trusted JWT actor identifier, correlation identifier, Idempotency-Key, source Demand Snapshot identity/version, and UTC audit timestamp.
5. IF a manual operation is rejected, THEN THE Manual_Bucket_Service SHALL write no Transfer Audit Entry for the rejected operation.
6. THE Manual_Bucket_Service SHALL expose audit entries as append-only records and SHALL provide no update or delete operation for a Transfer Audit Entry.
7. WHEN an authorized supervisor queries the history of a Demand Row or Manual_Bucket_Operation, THE Manual_Bucket_Service SHALL return immutable entries ordered by UTC audit timestamp descending and deterministic audit identifier descending.
8. IF audit persistence fails during a manual operation, THEN THE Manual_Bucket_Service SHALL roll back the operation and overlays and SHALL return `AUDIT_PERSISTENCE_FAILED`.

### Requirement 11: Provide backend API contracts

**User Story:** As the Manual_Bucket_UI, I want stable API contracts for population, Save, and audit history, so that the screen can use canonical data and show committed outcomes.

#### Acceptance Criteria

1. THE Manual_Bucket_Service SHALL expose an authenticated population query that accepts canonical `lineOfBusinessId`, `locationId`, and `debtCollectorId` and returns the resolved latest eligible monthly Demand Snapshot and paginated Demand Rows.
2. THE Manual_Bucket_Service SHALL expose an authenticated Save command that accepts one Operation Mode, one Due Granularity, canonical scope identifiers, selected Demand Snapshot identity, selected row or contract identities, one target identifier, Effective Transfer Date, Supervisor Remarks, Idempotency-Key, and source concurrency tokens.
3. WHEN a Save command succeeds, THE Manual_Bucket_Service SHALL return the Manual_Bucket_Operation identifier, operation mode, due granularity, source period/snapshot, affected row count, effective row values, and commit UTC timestamp.
4. THE Manual_Bucket_Service SHALL expose an authenticated audit query by operation identifier and Demand Row identity without exposing credentials, bearer tokens, or unnecessary personal data.
5. THE Manual_Bucket_Service SHALL support deterministic pagination and filtering for population and audit queries using the platform's existing pagination contract and configured bounds.
6. THE Manual_Bucket_Service SHALL derive current collector/category, Due Amount, Demand Month, actor, snapshot version, and audit timestamp from trusted server-side sources rather than accepting authoritative values from the client.
7. THE Manual_Bucket_Service SHALL return canonical identifiers and English display values for LOB, Location, Debt Collector, and category references needed by the UI.
8. THE Manual_Bucket_Service SHALL preserve the source Demand Row identity and shall expose the effective overlay state separately from immutable Demand source values.

### Requirement 12: Enforce authentication, authorization, scope, and gateway routing

**User Story:** As a security stakeholder, I want manual portfolio changes restricted to authorized supervisors, so that collection ownership and classification cannot be changed by unauthorized callers.

#### Acceptance Criteria

1. IF a population, Save, or audit request contains a missing, malformed, expired, or invalid JWT Bearer token, THEN THE Manual_Bucket_Service SHALL return HTTP 401 and SHALL disclose no Demand rows, overlays, or audit data.
2. IF an authenticated caller lacks the configured Collections Supervisor policy and configured administrator override, THEN THE Manual_Bucket_Service SHALL return HTTP 403 and SHALL disclose no protected feature data or mutate overlays.
3. WHEN authentication and authorization succeed, THE Manual_Bucket_Service SHALL derive the actor identity from trusted JWT claims and SHALL ignore any actor identity supplied in the request body.
4. IF a caller requests a LOB, Location, Debt Collector, Demand Row, or audit record outside the caller's configured scope, THEN THE Manual_Bucket_Service SHALL return HTTP 403 or the configured scope-denial code without disclosing whether an inaccessible row exists.
5. WHEN a caller is authorized for a broader administrator override, THE Manual_Bucket_Service SHALL still validate canonical references and apply all operation, row, concurrency, and audit rules.
6. WHEN the UI calls the real service, THE Manual_Bucket_UI SHALL send requests through the shared axios instance so JWT propagation and centralized 401, 403, 409, timeout, and ProblemDetails handling remain active.
7. THE Finnova.ApiGateway SHALL route the canonical FINNOVA-69 API path to the selected backend host and SHALL preserve the Authorization header and correlation information.
8. IF the gateway route or backend host is unavailable, THEN THE Manual_Bucket_UI SHALL display the shared English service-unavailable error and SHALL preserve unsaved form state.
9. **Assumption:** The exact Collections Supervisor policy name, administrator override claim, gateway alias path, and existing service host registration are compatibility gates and must be confirmed before implementation. No hard-coded role name is introduced in requirements beyond the configured policy concept.

### Requirement 13: Return stable validation and error contracts

**User Story:** As a Collections Supervisor, I want stable errors for invalid selections and failed Save attempts, so that the screen can identify the correction without exposing internal details.

#### Acceptance Criteria

1. WHEN a request fails shape or business validation, THE Manual_Bucket_Service SHALL return HTTP 400 ProblemDetails with a stable English code, English detail, correlation identifier, and field-level errors where applicable.
2. WHEN a request references an unknown Demand Row, operation, LOB, Location, Debt Collector, or category identifier, THE Manual_Bucket_Service SHALL return a stable not-found or validation ProblemDetails response and SHALL persist no change.
3. WHEN no eligible monthly Demand Run exists, THE Manual_Bucket_Service SHALL return the stable code `NO_ELIGIBLE_DEMAND_RUN` without treating the condition as a server failure.
4. WHEN a target is missing or the mode and target do not agree, THE Manual_Bucket_Service SHALL return `OPERATION_TARGET_REQUIRED` or `OPERATION_TARGET_MISMATCH`.
5. WHEN a row is locked, already processed, outside scope, or no longer eligible, THE Manual_Bucket_Service SHALL return `ROW_LOCKED`, `ROW_ALREADY_PROCESSED`, `DUE_NOT_IN_SCOPE`, or the configured stable equivalent.
6. WHEN idempotency or optimistic concurrency fails, THE Manual_Bucket_Service SHALL return HTTP 409 with `IDEMPOTENCY_KEY_CONFLICT`, `CONCURRENCY_CONFLICT`, or `SOURCE_STATE_CHANGED`.
7. WHEN a target collector or category cannot be resolved as an active canonical reference, THE Manual_Bucket_Service SHALL return `TARGET_DEBT_COLLECTOR_INVALID` or `TARGET_CATEGORY_INVALID`.
8. WHEN an unhandled exception occurs, THE backend host SHALL use the existing ExceptionHandlingMiddleware convention to return a safe ProblemDetails response without stack traces, secrets, SQL text, or bearer tokens.
9. WHEN the shared axios layer receives HTTP 401, 403, 409, timeout, or ProblemDetails, THE Manual_Bucket_UI SHALL display the existing centralized English notification behavior and SHALL not report a successful Save.

### Requirement 14: Provide frontend state, service, and interaction behavior

**User Story:** As a Collections Supervisor, I want the screen to load canonical data and show the committed result, so that manual decisions are clear before and after Save.

#### Acceptance Criteria

1. WHEN the Manual_Bucket_UI loads, THE Manual_Bucket_UI SHALL load active LOB, Location, Debt Collector, and category options through the feature service boundary and SHALL display only canonical identifiers with English labels.
2. WHEN the supervisor selects LOB, Location, and Debt Collector, THE Manual_Bucket_UI SHALL request the latest eligible monthly Demand population and SHALL show the resolved Demand Month and source snapshot metadata.
3. WHEN the population query returns no rows but an eligible Demand Snapshot exists, THE Manual_Bucket_UI SHALL show an empty result state with the source period and SHALL enable no row Save action.
4. WHEN the supervisor selects one or more eligible rows or a contract-level selection, THE Manual_Bucket_UI SHALL calculate only the selected row count for display and SHALL leave Due Amount values sourced from the API.
5. WHEN the supervisor selects Save, THE Manual_Bucket_UI SHALL send canonical row identities, concurrency tokens, operation mode, due granularity, target identifier, effective date, remarks, and Idempotency-Key through the service interface.
6. WHEN Save succeeds, THE Manual_Bucket_UI SHALL show the operation result, affected row count, effective target, and committed transfer date and SHALL refresh the population so the new effective values are visible.
7. WHEN Save fails, THE Manual_Bucket_UI SHALL retain unsaved input unless the server reports that the population must be reloaded and SHALL display the returned stable error details.
8. THE Manual_Bucket_UI SHALL use React hooks and existing Context patterns for screen state and SHALL not introduce Redux, Redux Toolkit, RxJS, or a second HTTP client.
9. THE Manual_Bucket_UI SHALL provide interface, real axios, mock, toggle, and barrel modules following the established service convention.
10. THE Manual_Bucket_UI SHALL render the page and grid using Material UI components and shall keep the layout left-to-right without RTL handling.

### Requirement 15: Preserve ownership and effective read behavior

**User Story:** As a Demand Processing or collection consumer, I want effective collector and category values without changing authoritative demand, so that manual decisions remain traceable overlays.

#### Acceptance Criteria

1. THE Manual_Bucket_Service SHALL treat the published Demand Snapshot and Demand Row as immutable source records.
2. WHEN an effective Demand Row is read after a committed collector overlay, THE Manual_Bucket_Service SHALL return the original Demand Row values and the effective new Debt Collector separately.
3. WHEN an effective Demand Row is read after a committed category overlay, THE Manual_Bucket_Service SHALL return the original Demand Row values and the effective new category separately.
4. WHEN multiple committed overlays exist, THE Manual_Bucket_Service SHALL apply the deterministic precedence defined by the current effective business date and commit sequence.
5. THE Manual_Bucket_Service SHALL not create or alter Demand Run, Demand Snapshot, Demand Row, Demand Batch, Account, Customer, LOB, Location, Debt Collector, or category master records.
6. THE Manual_Bucket_Service SHALL not change Delinquent Provision Master configuration, provision rates, bucket definitions, or category ownership when a manual operation commits.
7. WHEN a downstream collection query requests effective assignment or category, THE Manual_Bucket_Service SHALL use the approved read contract for overlays and SHALL preserve the original Demand Snapshot reference.
8. **Assumption:** The initial release exposes effective values through FINNOVA-69 population and result contracts; changes to unrelated Demand Processing endpoints require a separate approved integration change.

### Requirement 16: Test the complete feature

**User Story:** As a delivery team, I want automated coverage for manual reassignment rules and host/UI wiring, so that portfolio changes remain safe and reproducible.

#### Acceptance Criteria

1. THE backend test suite SHALL cover latest eligible monthly Demand selection, LOB/Location/Debt Collector scope, operation-mode separation, contract and Due Sl No granularity, active target validation, locked and already processed rows, no-effect behavior, atomicity, idempotency, optimistic concurrency, effective overlay precedence, audit contents, authentication, authorization, gateway-compatible routing, and stable ProblemDetails responses.
2. THE backend property-based tests SHALL use FsCheck.Xunit with at least 100 iterations for pure scope normalization, contract-to-due expansion, overlay precedence, idempotency fingerprint, effective-date, and selected-row uniqueness properties.
3. THE backend example and edge-case tests SHALL verify the acceptance example where a supervisor selects the latest eligible October 2026 Demand population for a canonical LOB and Muscat Location, selects the source collector represented by `DC-01`, targets the canonical collector represented by `DC-08`, submits all eligible contract dues, and receives effective `DC-08` values with audit entries for each affected due. The example values are test fixtures only and are not seed requirements.
4. THE backend integration tests SHALL use `WebApplicationFactory<Program>` or the established host factory to verify JWT authentication, configured supervisor/admin authorization, scope enforcement, Demand source wiring, transaction rollback, idempotency, concurrency conflicts, audit immutability, and gateway-compatible routes.
5. THE frontend tests SHALL use Vitest and React Testing Library to cover screenshot-aligned labels, canonical lookup loading, latest-period population loading, mode switching, contract and Due Sl No selection, Save/Clear/Cancel, success refresh, validation errors, 401/403/409/timeout behavior, locked/already processed rows, and English-only display.
6. THE tests SHALL verify that FINNOVA-69 creates no duplicate Demand, Account, Customer, LOB, Location, Debt Collector, or category master records and does not mutate Demand Processing or Delinquent Provision master ownership.
7. THE tests SHALL use UTC for technical timestamps, Asia/Kolkata business dates for Effective Transfer Date, INR monetary values, and no Arabic, non-English, bilingual, or RTL test data.
8. THE test suite SHALL preserve canonical-reference behavior by using identifiers and authoritative source adapters rather than matching display labels as keys.

## Backend API Contract Summary

The following contract names and fields define the required behavior. Exact namespaces and route prefixes follow existing repository conventions and are confirmed during design.

### Population query

`GET` with canonical query fields:

- `lineOfBusinessId: Guid`
- `locationId: Guid`
- `debtCollectorId: Guid`
- `page: int`
- `pageSize: int`

The response contains:

- resolved eligible monthly Demand Run and Demand Snapshot identifiers/version;
- `demandMonth`, LOB, Location, and source Debt Collector identifiers and English display values;
- paginated rows containing Prime Account Number, Sub Account Number, Demand Month, Due Amount, Due Sl No, source/current effective collector and category identifiers/display values, Transfer Date, row status, and concurrency token;
- row eligibility diagnostics that do not disclose data outside caller scope.

### Save command

`POST` with a required `Idempotency-Key` header and a body containing:

- `lineOfBusinessId: Guid`;
- `locationId: Guid`;
- `sourceDebtCollectorId: Guid`;
- `demandSnapshotId: Guid` and snapshot version;
- `operationMode: DebtCollectorReassigned | CategoryReassigned`;
- `dueGranularity: AllContractDues | SelectedDueSlNo`;
- selected contract identifiers and/or selected Due Sl No row identities;
- `targetDebtCollectorId: Guid?` or `targetCategoryId: Guid?`, exactly as required by the mode;
- `effectiveTransferDate: yyyy-MM-dd` interpreted in Asia/Kolkata business-date semantics;
- `supervisorRemarks: string`;
- selected row concurrency tokens and source effective values.

The response contains the committed operation identifier, source Demand Snapshot/period, mode, due granularity, affected row count, effective rows, audit-safe references, and commit UTC timestamp. The response does not accept or return bearer tokens, client-supplied actor identity, or recalculated demand amounts.

### Audit query

`GET` by Manual_Bucket_Operation identifier and/or canonical Demand Row identity. The response returns immutable audit entries containing previous and new collector/category references, effective date, Demand Month, contract and Due Sl No identity, Due Amount copied from Demand, supervisor remarks, trusted actor identifier, correlation identifier, Idempotency-Key, source snapshot/version, and UTC audit timestamp.

## Validation and Error Code Summary

The implementation uses stable machine-readable codes and English ProblemDetails details. At minimum, the contract includes:

- `NO_ELIGIBLE_DEMAND_RUN`
- `CANONICAL_REFERENCE_INVALID`
- `OPERATION_TARGET_REQUIRED`
- `OPERATION_TARGET_MISMATCH`
- `TARGET_DEBT_COLLECTOR_INVALID`
- `TARGET_CATEGORY_INVALID`
- `DUE_NOT_IN_SCOPE`
- `ROW_LOCKED`
- `ROW_ALREADY_PROCESSED`
- `NO_EFFECTIVE_CHANGE`
- `EFFECTIVE_DATE_INVALID`
- `SUPERVISOR_REMARKS_REQUIRED`
- `SUPERVISOR_REMARKS_TOO_LONG`
- `SOURCE_ROW_MISMATCH`
- `IDEMPOTENCY_KEY_REQUIRED`
- `IDEMPOTENCY_KEY_CONFLICT`
- `CONCURRENCY_CONFLICT`
- `SOURCE_STATE_CHANGED`
- `AUDIT_PERSISTENCE_FAILED`

HTTP 401 is reserved for missing or invalid authentication. HTTP 403 is used for missing feature authorization or unauthorized LOB/Location/Debt Collector scope. HTTP 400 is used for malformed or invalid input. HTTP 404 is used for an unknown accessible resource. HTTP 409 is used for duplicate idempotency-key fingerprints, stale concurrency, already-processed conflicts, and conflicting effective operations. Internal failures use the existing middleware mapping without exposing implementation details.

## Cross-Cutting India and Localization Constraints

- All user-facing labels, categories, statuses, errors, examples, mock values, and tests are English-only.
- The feature uses India-specific business-date semantics in `Asia/Kolkata` and UTC technical/audit timestamps.
- Monetary values are INR values copied from Demand Processing with the authoritative stored precision; FINNOVA-69 does not recalculate demand.
- The feature adds no bilingual columns, language suffixes, translation framework, Arabic or other non-English values, `dir="rtl"`, or bidirectional layout behavior.
- Screenshot examples are display examples only and are not seed-data requirements.
