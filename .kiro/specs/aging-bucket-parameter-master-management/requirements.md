# Requirements Document

## Introduction

The Aging Bucket Parameter Master Management feature (Jira: FINNOVA-68, Module: SystemAdmin, Master: Aging Bucket Parameter) provides a centralized capability for defining delinquency classification slabs used by reporting, provisioning, and automated debt collector allocation.

A Collections Operations Head can maintain an aging bucket parameter set for a Line of Business. The parameter set contains an Active flag, selected classification categories, configurable Days slabs, and exactly four Value severity slabs: Low, Medium, High, and Very High. Days slabs classify overdue accounts by inclusive day ranges from 0 through 999. Value slabs classify accounts by integer value thresholds. The service validates the slab structure before saving so overlapping, gapped, malformed, or excess rows cannot be used by downstream consumers.

The feature spans both repositories. The backend is implemented in `e:\Finnova\Finnova-API` using the established ASP.NET Core, MediatR, FluentValidation, EF Core, SQL Server, repository, controller, middleware, and API gateway conventions. The frontend is implemented in `E:\Finnova\Finnova-UI\Finnova-UI` using React 18, TypeScript, Vite, Material UI, React hooks, the shared axios instance, and the established service interface/mock/real/toggle pattern.

Line of Business and classification/category references are canonical references. The feature does not create a duplicate Line of Business master or duplicate category master. The feature stores identifiers or existing Lookup Value references and resolves display labels from the authoritative source. When an authoritative classification master is unavailable, the existing Lookup Value table is the assumed canonical source pending confirmation.

All labels, category values, validation messages, sample data, and test data are English-only for the India market. The feature does not add bilingual fields, translation scaffolding, Arabic or other non-English values, RTL direction handling, or bidirectional layout behavior.

### Dependencies and Assumptions

- **Assumption A1, backend host and route:** Aging Bucket Parameter Master is hosted in the existing `Finnova.SystemAdminService` and is reached through the existing `Finnova.ApiGateway` SystemAdmin route. The frontend may use the established UI-prefix alias convention used by other SystemAdmin masters. The exact endpoint and alias paths are confirmed during design.
- **Assumption A2, authoritative Line of Business master:** An authoritative Line of Business master and service/repository already exist. The feature stores a `LineOfBusinessId` reference, validates that the referenced record exists and is selectable, and never creates or duplicates Line of Business records. If the authoritative master is unavailable, the implementation uses an existing Lookup Value entry as the canonical reference after confirmation; a new duplicate LOB table is not permitted without explicit approval.
- **Assumption A3, authoritative classification source:** The system values `Dlinq`, `Legal`, `Repos`, `Wrtoff`, and `Oth` are canonical category codes. The feature stores references to the existing canonical category source rather than free-text category identifiers. If no dedicated category master exists, the existing Lookup Value table is used with the mappings `Dlinq` → `Delinquent`, `Legal` → `Legal Action / Court Cases`, `Repos` → `Repossession`, `Wrtoff` → `Written Off`, and `Oth` → `Others`.
- **Assumption A4, Cheque Bounce screenshot item:** The screenshot displays `Cheque Bounce`, while the Jira category rule lists only five canonical category codes and does not list a Cheque Bounce code. The final design must confirm whether `Cheque Bounce` is an additional canonical Lookup Value/category, a display-only legacy item, or outside FINNOVA-68. No free-text `Cheque Bounce` identifier may be persisted until the canonical source is confirmed.
- **Assumption A5, configuration scope:** One Aging Bucket Parameter Set belongs to exactly one Line of Business and contains one active state, one selected category set, one Days slab collection, and one Value slab collection. Whether multiple effective-dated or versioned parameter sets may coexist for one Line of Business is not specified and must be confirmed during design.
- **Assumption A6, Days coverage:** Every Days slab endpoint is an integer from 0 through 999 inclusive. The first active Days slab is assumed to start at 0 and the final active Days slab is assumed to end at 999 so every supported overdue day is classified. This full-coverage assumption requires confirmation; the no-gap/no-overlap rule applies regardless.
- **Assumption A7, Days boundaries:** Days ranges are inclusive. A range ending at 30 is followed by a valid next range beginning at 31. A range beginning at 25 after an existing range ending at 30 is invalid and returns the exact overlap message defined in Requirement 3.
- **Assumption A8, Value boundaries:** Value ranges are inclusive integer thresholds. Each of Low, Medium, High, and Very High appears exactly once. Whether value ranges must cover a defined lower and upper bound, be contiguous, or allow an open-ended Very High upper limit is not stated in Jira and must be confirmed during design. Until confirmed, every row requires integer From and To values with From less than or equal to To.
- **Assumption A9, severity order:** Value slabs are ordered Low, Medium, High, Very High for display and persistence. The service does not infer severity from arbitrary user-entered descriptions.
- **Assumption A10, description limits:** Days and Value row descriptions are required English display values. A proposed maximum of 200 characters per description is used for validation and requires confirmation.
- **Assumption A11, create/update lifecycle:** Save creates a new parameter set when no identifier is present and updates an existing parameter set when an identifier is present. Clear resets the form without persistence. Cancel leaves persisted data unchanged. Hard delete is not part of the Jira scope; deactivation through Active is the assumed retirement mechanism unless design review confirms a delete operation.
- **Assumption A12, authorization:** The existing `SystemAdmin` authorization policy is reused for the feature unless the compatibility review confirms a dedicated Collections Operations Head policy. Token issuance remains outside FINNOVA-68.
- **Assumption A13, pagination:** Administrative list results use the existing `PaginatedResponse<T>` contract with page number 1 and page size 20 defaults and a maximum page size of 100, mirroring current master-data conventions. The exact list filters are confirmed during design.
- **Assumption A14, audit and concurrency:** Jira does not require an audit trail, version history, idempotency key, or optimistic concurrency token. The design must confirm whether existing platform master-data infrastructure requires any of these controls before implementation. Slab-set persistence remains atomic even if those controls are not added.
- **Assumption A15, persistence provider:** EF Core uses the platform's SQL Server provider and existing `FinnovaDbContext`; PostgreSQL and a new persistence provider are out of scope.
- **Assumption A16, localization:** The feature uses one English display field for each description and category label. No `ValueEn`/`ValueAr` or equivalent bilingual fields are introduced.

## Glossary

- **Aging Bucket Parameter Master**: The administrative catalog of Line of Business-specific delinquency slabs used for categorization, reporting, provisioning, and automated debt collector allocation.
- **Aging Bucket Parameter Set**: One saved configuration containing a canonical Line of Business reference, Active state, selected classification categories, Days slabs, and exactly four Value severity slabs.
- **Line of Business / LOB**: The authoritative business-line master record referenced by `LineOfBusinessId`; an Aging Bucket Parameter Set cannot create or duplicate an LOB.
- **Classification Category**: A canonical system category assigned to an Aging Bucket Parameter Set. Supported category codes are `Dlinq`, `Legal`, `Repos`, `Wrtoff`, and `Oth`, subject to the canonical reference source.
- **Dlinq**: The canonical category code whose English display label is `Delinquent`.
- **Legal**: The canonical category code whose English display label is `Legal Action / Court Cases`.
- **Repos**: The canonical category code whose English display label is `Repossession`.
- **Wrtoff**: The canonical category code whose English display label is `Written Off`.
- **Oth**: The canonical category code whose English display label is `Others`.
- **Cheque Bounce**: A category label shown in the supplied screenshot but not included in the Jira canonical category list. The final canonical status is an explicit design assumption requiring confirmation.
- **Days Slab**: An ordered inclusive row containing an integer From Day, integer To Day, English Description, and Credit Weightage for overdue-day classification.
- **From Day**: The inclusive lower boundary of a Days Slab, constrained to 0 through 999.
- **To Day**: The inclusive upper boundary of a Days Slab, constrained to 0 through 999.
- **Credit Weightage**: The numeric weighting associated with a Days Slab. The Jira ticket names the field but does not define its precision or range.
- **Value Slab**: An ordered inclusive row containing integer From and To thresholds, an English Description, and one of the four required severity classifications.
- **Severity**: One of the four fixed Value Slab classifications: `Low`, `Medium`, `High`, or `Very High`.
- **Active**: A boolean state indicating that a parameter set is available to approved downstream consumers.
- **Canonical Reference**: An identifier resolved against an authoritative master or the existing Lookup Value table, rather than a duplicated free-text identifier.
- **ProblemDetails**: The platform's RFC 7807 error response containing a stable HTTP status, English message, and machine-readable error code or validation details.
- **Aging_Bucket_Parameter_Service**: The backend API and service-layer capability that validates, persists, and retrieves Aging Bucket Parameter Sets and their slabs.
- **Aging_Bucket_Parameter_UI**: The React and Material UI screen used by an authorized administrator to create and edit Aging Bucket Parameter Sets.
- **System Administrator**: An authenticated user authorized by the SystemAdmin policy to manage SystemAdmin master data.
- **Collections Operations Head**: The business role described by the Jira user story. Authorization mapping to the existing SystemAdmin policy or a dedicated role is a confirmation item.
- **Consuming Module**: An approved reporting, provisioning, or debt-collector allocation component that reads active parameter data.
- **EARS**: Easy Approach to Requirements Syntax, using Ubiquitous, Event-driven, State-driven, Unwanted-event, Optional-feature, and Complex requirement patterns.

## Requirements

### Requirement 1: Maintain the Aging Bucket Parameter Set and canonical references

**User Story:** As a Collections Operations Head, I want an Aging Bucket Parameter Set scoped to a Line of Business and selected classification categories, so that downstream processing applies the intended delinquency configuration.

#### Acceptance Criteria

1. THE Aging_Bucket_Parameter_Service SHALL persist each Aging Bucket Parameter Set with a system-generated identifier, one canonical `LineOfBusinessId`, an Active flag, selected canonical classification references, Days Slabs, and Value Slabs.
2. WHEN an authorized administrator submits a valid parameter set with a canonical Line of Business reference, THE Aging_Bucket_Parameter_Service SHALL persist the reference and SHALL return the resolved Line of Business identifier and English display label.
3. IF a create or update request contains a Line of Business identifier that does not resolve to an active authoritative LOB record or approved canonical Lookup Value, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation ProblemDetails response and SHALL persist no parameter-set or slab change.
4. THE Aging_Bucket_Parameter_Service SHALL store classification/category references using canonical identifiers or existing Lookup Value identifiers and SHALL not persist duplicated free-text category identifiers.
5. IF a create or update request contains a classification reference outside the approved canonical category set, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation ProblemDetails response identifying the invalid category and SHALL persist no change.
6. WHERE Active is absent from a create request, THE Aging_Bucket_Parameter_Service SHALL default Active to true.
7. WHEN a valid create or update request succeeds, THE Aging_Bucket_Parameter_Service SHALL return the parameter set and its ordered Days Slabs, Value Slabs, Active state, canonical references, and normalized values.

### Requirement 2: Configure classification categories and lifecycle state

**User Story:** As a Collections Operations Head, I want to select delinquency classification categories and activate or deactivate a parameter set, so that the same slab configuration can be applied to the intended account classifications.

#### Acceptance Criteria

1. WHEN the classification selection is submitted, THE Aging_Bucket_Parameter_Service SHALL accept only the canonical category codes `Dlinq`, `Legal`, `Repos`, `Wrtoff`, and `Oth`, mapped respectively to `Delinquent`, `Legal Action / Court Cases`, `Repossession`, `Written Off`, and `Others`.
2. WHEN an administrator submits a parameter set with one or more canonical classification categories, THE Aging_Bucket_Parameter_Service SHALL persist each selected canonical reference once and SHALL preserve the selected category set on retrieval.
3. IF a request submits a duplicate category reference, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation error identifying the duplicate category and SHALL persist no change.
4. IF a request submits no classification category, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request unless design review explicitly confirms that an empty category set has a supported meaning.
   - **Assumption:** At least one category is required because the screen exposes category selection as the scope of the configuration.
5. WHEN Active changes from true to false, THE Aging_Bucket_Parameter_Service SHALL persist the parameter set as inactive and SHALL exclude the set from active consumer resolution while retaining the set for authorized administrative retrieval.
6. WHEN Active changes from false to true, THE Aging_Bucket_Parameter_Service SHALL validate the complete parameter set before activation and SHALL expose the set to approved consumers only after the atomic save succeeds.
7. IF a lifecycle change fails validation, THEN THE Aging_Bucket_Parameter_Service SHALL preserve the prior Active value and all prior slab and category data.

### Requirement 3: Validate Days slabs for bounds, continuity, and overlap

**User Story:** As a Collections Operations Head, I want overdue-day slabs to be complete and contiguous, so that each supported overdue day maps to one unambiguous Days Slab.

#### Acceptance Criteria

1. THE Aging_Bucket_Parameter_Service SHALL validate every Days Slab From Day and To Day as an integer in the inclusive range 0 through 999.
2. IF a Days Slab has a From Day greater than its To Day, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a field-level validation error and SHALL persist no parameter-set or slab change.
3. WHEN two or more Days Slabs are submitted, THE Aging_Bucket_Parameter_Service SHALL order the rows by From Day ascending for structural validation and SHALL require each next row's From Day to equal the prior row's To Day plus 1.
4. IF a next Days Slab begins before the prior Days Slab ends, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with the exact English message `Day range overlaps with existing slab (0-30)` when the existing conflicting slab is 0-30, and SHALL identify the actual existing conflicting range for other overlaps.
5. IF a next Days Slab begins after the prior Days Slab's To Day plus 1, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation error identifying the missing day gap.
6. WHEN an active complete Days configuration is submitted, THE Aging_Bucket_Parameter_Service SHALL require the first Days Slab to begin at 0 and the final Days Slab to end at 999.
   - **Assumption:** Active configurations must classify every supported overdue day from 0 through 999; confirmation is required if partial coverage is intended.
7. IF a Days Slab contains a non-integer boundary, a boundary outside 0 through 999, or a duplicate row range, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a field-level validation error and SHALL persist no change.
8. WHEN a valid Days configuration is returned, THE Aging_Bucket_Parameter_Service SHALL preserve the administrator's English Description and Credit Weightage for each ordered row.

### Requirement 4: Validate Days Slab descriptions and Credit Weightage

**User Story:** As a Collections Operations Head, I want each Days Slab to carry a valid description and credit weighting, so that categorized accounts have usable reporting and allocation metadata.

#### Acceptance Criteria

1. WHEN a Days Slab is submitted, THE Aging_Bucket_Parameter_Service SHALL require a non-empty, non-whitespace English Description.
2. IF a Days Slab Description exceeds 200 characters after trimming, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation error identifying the Description field and SHALL persist no change.
3. WHEN a Days Slab contains Credit Weightage, THE Aging_Bucket_Parameter_Service SHALL validate the value using the precision and range approved for the feature.
4. IF a Credit Weightage value is malformed or outside the approved range, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation error identifying the affected Days Slab and Credit Weightage field.
5. **Assumption:** Credit Weightage is a non-negative decimal percentage from 0 through 100 with at most two decimal places. The Jira ticket names the field but does not define the range or precision; design review must confirm these bounds.
6. **Assumption:** Credit Weightage is required for every Days Slab. Design review must confirm whether null weightage is supported for a slab.

### Requirement 5: Maintain exactly four Value severity slabs

**User Story:** As a Collections Operations Head, I want account value thresholds split into Low, Medium, High, and Very High, so that account values are classified consistently for reporting and allocation.

#### Acceptance Criteria

1. THE Aging_Bucket_Parameter_Service SHALL support exactly four Value Slab rows for every complete parameter set: one `Low`, one `Medium`, one `High`, and one `Very High` row.
2. WHEN an administrator submits Value Slabs, THE Aging_Bucket_Parameter_Service SHALL preserve the severity order `Low`, `Medium`, `High`, `Very High` regardless of the order received in the request.
3. IF a Value Slab collection contains fewer than four rows, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation error identifying the missing severity row.
4. IF a Value Slab collection contains more than four rows, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation error indicating that only four severity rows are permitted and SHALL prevent a fifth row from being added or persisted.
5. IF a Value Slab collection contains duplicate severity values or an unsupported severity value, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation error identifying the duplicate or unsupported severity.
6. WHEN an administrator creates the four required rows, THE Aging_Bucket_Parameter_UI SHALL provide row actions that support adding, editing, and deleting rows while preventing the saved collection from exceeding four rows or omitting a required severity.
7. **Assumption:** Low, Medium, High, and Very High are fixed system classifications rather than user-created category records. Their display labels remain English-only and are not stored as arbitrary free text.

### Requirement 6: Validate Value Slab integer thresholds

**User Story:** As a Collections Operations Head, I want Value Slab thresholds to use integer values, so that value classification is deterministic and compatible with the business rule.

#### Acceptance Criteria

1. THE Aging_Bucket_Parameter_Service SHALL validate every Value Slab From and To threshold as an integer value.
2. IF a Value Slab From or To threshold contains a decimal, non-numeric value, or unsupported numeric format, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a field-level validation error identifying the affected Value Slab field.
3. IF a Value Slab From threshold is greater than its To threshold, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation error identifying the affected severity row.
4. WHEN a Value Slab is valid, THE Aging_Bucket_Parameter_Service SHALL persist and return the integer From and To thresholds without decimal coercion or floating-point rounding.
5. **Assumption:** Value thresholds are non-negative integers because the feature classifies account values. Whether negative values, open-ended upper bounds, or a required maximum value are allowed requires confirmation.
6. **Assumption:** Value Slabs are expected to be non-overlapping and ordered by severity, but Jira explicitly defines only integer values and exactly four rows. The final overlap, continuity, and coverage rules require confirmation before design.

### Requirement 7: Persist and update the complete configuration atomically

**User Story:** As a Collections Operations Head, I want Save to persist the parameter set and all slab rows as one operation, so that downstream consumers never read a partially saved configuration.

#### Acceptance Criteria

1. WHEN a valid create request is submitted, THE Aging_Bucket_Parameter_Service SHALL persist the parameter set, canonical Line of Business reference, selected category references, all Days Slabs, and all four Value Slabs in one transaction.
2. WHEN a valid update request is submitted, THE Aging_Bucket_Parameter_Service SHALL replace or update the complete parameter-set configuration and its slab rows in one transaction.
3. IF validation, canonical-reference resolution, or persistence fails during create or update, THEN THE Aging_Bucket_Parameter_Service SHALL roll back the complete operation and SHALL leave the previously persisted parameter set unchanged.
4. WHEN a create or update transaction commits successfully, THE Aging_Bucket_Parameter_Service SHALL make the complete configuration available to the next authorized administrative query and approved active consumer query without requiring a service restart.
5. IF an update targets an unknown parameter-set identifier, THEN THE Aging_Bucket_Parameter_Service SHALL return a not-found ProblemDetails response and SHALL persist no new or modified slab rows.
6. IF two parameter sets would violate the confirmed uniqueness scope for Line of Business and lifecycle/effective state, THEN THE Aging_Bucket_Parameter_Service SHALL reject the mutation with a conflict response and SHALL preserve existing parameter sets.
   - **Assumption:** The uniqueness scope for multiple sets per LOB and any effective dating rule are not defined in Jira and require confirmation.
7. **Assumption:** Successful create/update operations do not write an audit record unless existing platform master-data conventions or design review add a required audit trail. Any future audit write must occur in the same transaction as the configuration mutation.

### Requirement 8: Provide administrative retrieval and consumer resolution

**User Story:** As an approved administrator or consuming module, I want to retrieve aging bucket parameters by canonical scope, so that the correct configuration is available for review and delinquency processing.

#### Acceptance Criteria

1. WHEN an authorized administrator requests Aging Bucket Parameter Sets, THE Aging_Bucket_Parameter_Service SHALL support filtering by canonical Line of Business identifier and Active state.
2. WHEN an authorized administrator requests a specific parameter-set identifier, THE Aging_Bucket_Parameter_Service SHALL return the canonical references, Active state, category labels, ordered Days Slabs, and ordered Value Slabs.
3. WHEN a consuming module requests a parameter set for a canonical Line of Business, THE Aging_Bucket_Parameter_Service SHALL return an active complete configuration only.
4. IF no active configuration exists for a requested canonical Line of Business, THEN THE Aging_Bucket_Parameter_Service SHALL return an empty result or a stable no-match response according to the consumer contract confirmed during design, without returning an inactive or incomplete configuration.
5. WHEN a paginated administrative list is returned, THE Aging_Bucket_Parameter_Service SHALL use the platform `PaginatedResponse<T>` contract with total count, current page number, page size, and deterministic ordering.
6. IF an administrative list request contains a page number less than 1 or a page size less than 1 or greater than 100, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with a validation ProblemDetails response and SHALL return no list items.
7. **Assumption:** Active consumer resolution is authenticated and uses canonical Line of Business identifiers; whether consuming-module reads are restricted to authenticated users or a service-to-service policy is confirmed during design.

### Requirement 9: Expose validation and error behavior consistently

**User Story:** As an administrator, I want precise validation messages when a configuration is invalid, so that the administrator can correct the exact row or field before saving.

#### Acceptance Criteria

1. WHEN a create or update request fails FluentValidation or domain validation, THE Aging_Bucket_Parameter_Service SHALL return an RFC 7807 ProblemDetails response with HTTP 400, an English summary/detail, a stable error code where the platform convention provides one, and field-level validation details where applicable.
2. IF a Days range overlaps an existing range, THEN THE Aging_Bucket_Parameter_Service SHALL return the exact English overlap message required by Requirement 3 and SHALL identify the conflicting range.
3. IF a fifth Value Slab is requested, THEN THE Aging_Bucket_Parameter_Service SHALL return an English validation message stating that only four severity rows are permitted and SHALL preserve the existing configuration.
4. IF a canonical Line of Business or classification reference cannot be resolved, THEN THE Aging_Bucket_Parameter_Service SHALL return a validation error identifying the unresolved reference and SHALL not fall back to a display-text match.
5. WHEN an unknown parameter-set identifier is requested, THE Aging_Bucket_Parameter_Service SHALL return HTTP 404 with a stable not-found ProblemDetails response.
6. IF a persistence conflict occurs after request validation, THEN THE Aging_Bucket_Parameter_Service SHALL return HTTP 409 with a stable conflict ProblemDetails response and SHALL not expose partial data as a successful save.
7. WHEN the Aging_Bucket_Parameter_Service handles an exception, THE Finnova.SystemAdminService SHALL use the existing exception-handling middleware convention to map the exception to the corresponding HTTP response.

### Requirement 10: Enforce authentication, authorization, and gateway routing

**User Story:** As a security stakeholder, I want Aging Bucket Parameter management restricted to authorized personnel, so that delinquency classification rules cannot be changed by unauthorized callers.

#### Acceptance Criteria

1. IF a request to create, update, list, or retrieve an Aging Bucket Parameter Set is received with a missing, expired, malformed, or signature-invalid JWT Bearer token, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with HTTP 401 and SHALL modify no stored parameter or slab data.
2. IF an authenticated user lacks the configured administrator role or policy, THEN THE Aging_Bucket_Parameter_Service SHALL reject the request with HTTP 403 and SHALL modify no stored parameter or slab data.
3. WHEN a request carries a valid JWT Bearer token satisfying the configured administrator policy, THE Aging_Bucket_Parameter_Service SHALL authorize the request and apply the validation and persistence rules in Requirements 1 through 9.
4. WHEN the host evaluates a request with both invalid authentication and missing administrator authorization, THE Aging_Bucket_Parameter_Service SHALL return HTTP 401 before evaluating the authorization failure as HTTP 403.
5. THE Finnova.ApiGateway SHALL route Aging Bucket Parameter API requests to the SystemAdmin cluster and SHALL forward the JWT Authorization header unchanged.
6. WHEN the Aging_Bucket_Parameter_UI uses the real service implementation, THE Aging_Bucket_Parameter_UI SHALL send requests through the shared axios instance so the configured JWT Bearer token and centralized 401, 403, 409, and timeout handling remain in effect.
7. **Assumption:** The existing `SystemAdmin` policy is the initial administrator policy. A dedicated Collections Operations Head policy may replace or supplement the policy only after explicit authorization review.

### Requirement 11: Render the Aging Bucket Parameter administrative UI

**User Story:** As a Collections Operations Head, I want the Bucket Parameter screen to show the approved scope and editable slab grids, so that I can maintain the configuration without editing raw data.

#### Acceptance Criteria

1. WHEN an authorized administrator opens the Aging_Bucket_Parameter_UI, THE Aging_Bucket_Parameter_UI SHALL display a Bucket Parameter screen with a Line of Business selection control and an Active flag control.
2. WHEN the form is displayed, THE Aging_Bucket_Parameter_UI SHALL load Line of Business options from the canonical master or approved Lookup Value service and SHALL submit the selected canonical identifier rather than a free-text LOB value.
3. WHEN the form is displayed, THE Aging_Bucket_Parameter_UI SHALL display classification category checkboxes for `Cheque Bounce`, `Delinquent`, `Legal`, `Others`, `Repossession`, and `Write off` as shown in the supplied screenshot, subject to the canonical-category confirmation in Assumption A4.
4. WHEN the form is displayed, THE Aging_Bucket_Parameter_UI SHALL display an editable Days slab grid with columns `From`, `To`, `Description`, and `Credit Weightage`.
5. WHEN the form is displayed, THE Aging_Bucket_Parameter_UI SHALL display an editable Value range grid with columns `From`, `To`, and `Description`, and SHALL expose Add, Edit, and Delete controls for Value rows.
6. WHEN the administrator edits a Days or Value row, THE Aging_Bucket_Parameter_UI SHALL retain the row values in local React state until Save succeeds or the administrator selects Clear or Cancel.
7. WHEN the administrator selects Save, THE Aging_Bucket_Parameter_UI SHALL submit the complete parameter-set payload, including the canonical Line of Business identifier, Active state, canonical classification references, all Days Slabs, and all Value Slabs.
8. WHEN Save succeeds, THE Aging_Bucket_Parameter_UI SHALL refresh the displayed configuration from the service and SHALL show the normalized persisted rows and canonical labels.
9. WHEN the administrator selects Clear, THE Aging_Bucket_Parameter_UI SHALL restore the documented create-form defaults without sending a service request.
10. WHEN the administrator selects Cancel, THE Aging_Bucket_Parameter_UI SHALL discard unsaved local changes, leave persisted data unchanged, and return to the configured master navigation destination.
11. **Assumption:** The final route, navigation label, initial default LOB, and whether the screen opens in create or edit mode follow existing SystemAdmin master-screen conventions and are confirmed during design.

### Requirement 12: Provide frontend validation, loading, and error feedback

**User Story:** As a Collections Operations Head, I want immediate feedback for invalid rows and failed saves, so that configuration errors are corrected without losing valid edits.

#### Acceptance Criteria

1. WHEN an administrator attempts to save a Days configuration with an invalid boundary, gap, or overlap, THE Aging_Bucket_Parameter_UI SHALL block the request and SHALL display a field- or row-level English validation message.
2. WHEN an administrator attempts to add a fifth Value row, THE Aging_Bucket_Parameter_UI SHALL block the Add action and SHALL display an English message stating that only four severity rows are permitted.
3. WHEN an administrator attempts to save without a required canonical Line of Business, category, description, or required slab field, THE Aging_Bucket_Parameter_UI SHALL block submission and SHALL display a field-level validation message.
4. IF a service request fails with HTTP 400, THE Aging_Bucket_Parameter_UI SHALL display the returned English validation details and SHALL preserve unsaved row values.
5. IF a service request fails with HTTP 401 or HTTP 403, THE Aging_Bucket_Parameter_UI SHALL rely on the shared axios error handling and SHALL not report the save as successful.
6. IF a service request fails with HTTP 409, THE Aging_Bucket_Parameter_UI SHALL display a conflict indication and SHALL preserve the administrator's unsaved edits.
7. IF a service request does not complete within 10 seconds, THEN THE Aging_Bucket_Parameter_UI SHALL stop waiting, restore an actionable state, and display a retryable English timeout indication without clearing unsaved edits.
8. WHEN the Aging_Bucket_Parameter_UI is loading canonical LOB or category options, THE Aging_Bucket_Parameter_UI SHALL display a loading state and SHALL prevent submission until required canonical references are available.
9. WHEN the Aging_Bucket_Parameter_UI renders, THE Aging_Bucket_Parameter_UI SHALL use Material UI and React hooks with the established service abstraction consisting of a TypeScript interface, mock implementation, real shared-axios implementation, and `VITE_USE_MOCK_API` toggle.
10. THE Aging_Bucket_Parameter_UI SHALL render English labels and left-to-right layout without RTL direction handling, bilingual fields, or non-English category values.

### Requirement 13: Validate the feature through backend and frontend tests

**User Story:** As a delivery stakeholder, I want the Aging Bucket Parameter feature covered by automated tests, so that slab rules, canonical-reference rules, authorization, and UI behavior remain stable.

#### Acceptance Criteria

1. THE Aging_Bucket_Parameter_Service SHALL have xUnit example and edge-case tests covering valid contiguous Days slabs, the 0-30 then 25 overlap scenario, gaps, out-of-range boundaries, malformed Credit Weightage, canonical-reference failures, and atomic rollback behavior.
2. THE Aging_Bucket_Parameter_Service SHALL have FsCheck.Xunit property-based tests with at least 100 iterations for pure Days slab validation properties, including that accepted ordered slabs have no gaps or overlaps and that a generated invalid boundary is rejected.
3. THE Aging_Bucket_Parameter_Service SHALL have integration tests using `WebApplicationFactory<Program>` covering authentication, administrator authorization, gateway/host wiring where applicable, canonical references, create/update validation, and successful retrieval.
4. THE Aging_Bucket_Parameter_UI SHALL have Vitest and React Testing Library tests covering canonical LOB selection, category checkbox behavior, Days and Value row editing, prevention of a fifth Value row, Save/Clear/Cancel behavior, validation errors, timeout handling, and preservation of unsaved edits after service failure.
5. WHEN the backend and frontend test suites execute, THE test suites SHALL use only English and India-market sample values and SHALL not introduce bilingual or RTL test fixtures.
