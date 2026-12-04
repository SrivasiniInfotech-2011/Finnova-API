# Requirements Document

## Introduction

The Debt Collector Master provides authorized Finnova administrators with a way to define who collects overdue amounts and where the assignment applies. A collector may be an employee of the company or a third-party entity. The assignment scope may be the whole company, a Line of Business (LOB), a branch, or a LOB within a branch. Collector details contain the collector identity, optional employee escalation hierarchy, and LOB-period targets and commissions.

The feature is a cross-layer vertical slice. The backend is implemented in `e:\Finnova\Finnova-API` and exposed by `Finnova.SystemAdminService` through the existing YARP gateway. The frontend is implemented in `E:\Finnova\Finnova-UI\Finnova-UI` with React 18, TypeScript, Material UI, React Router, and the existing service abstraction. This document specifies the behavior and the contracts; it does not authorize implementation in this specification phase.

The ticket mentions branch of the customer, product code, value, period, and bucket category as collection-allocation inputs. The detailed screen data items describe collector scope, LOB, branch, period, target amount, and commissions. The unresolved relationship between those two descriptions is recorded as an assumption below rather than silently adding fields.

## Dependencies and Assumptions

### Dependencies

- An active LOB master exists and supplies LOB identifiers and English display values.
- Branch Master exists. Unless confirmed otherwise, active level-5 `Location` records are the branch source.
- The UTPA/employee master exists and supplies active employee codes, names, and escalation candidates.
- The authenticated request has a company context and acting-user identity. The client cannot supply either value as authoritative data.
- The existing SystemAdmin host, MediatR/FluentValidation pipeline, exception middleware, EF Core context, repository DI, JWT authentication, gateway, shared frontend Axios client, permission hook, and Vitest/React Testing Library setup remain available.
- SQL Server remains the persistence provider for the backend.

### Assumptions for confirmation

The following decisions are deliberately visible and must be confirmed by the product and data owners before implementation is finalized.

1. **Product, value, bucket, and category scope.** The introduction mentions product code, value, period, and bucket category, but the detailed data items do not define them. This specification treats those values as consumer-side allocation inputs and does not persist them in the Debt Collector Master key. If this is incorrect, add canonical product/bucket/category reference IDs to the aggregate, contracts, uniqueness key, and UI before implementation.
2. **LOB identifier and display code.** The current model exposes `LineOfBusiness.Id` and `LOB_Name`, but not a confirmed `LOB_Code`. This specification uses the existing ID as the persisted identifier and returns the existing English name. Add a code field only if the LOB master confirms one.
3. **Branch source and filtering.** This specification treats active level-5 `Location` records as branches. It assumes the branch list is filtered by the selected LOB only if the existing Branch Master contract provides that relationship; otherwise active branches are globally selectable.
4. **Employee/UTPA source and address.** The inspected `UserAccount` model exposes `UserCode`, `Name`, and active status but not a confirmed address. The reference port may read a separate employee/UTPA source or a future address projection. Employee name and address remain read-only and must not be typed into the Debt Collector form.
5. **Select-all representation.** A blank nullable LOB or branch scope value represents all values for that dimension. The UI may offer a Select all option, but it must submit the same null representation and must not use a magic string such as `ALL`. The product owner must confirm this representation before migration.
6. **Company context.** The authoritative company code comes from the authenticated user's company/global parameter context. It is hidden in the UI, excluded from create and modify request bodies, and rejected if a client tries to send it.
7. **Collector-code uniqueness scope.** `CollectorCode` is assumed unique within a company, case-insensitively, across active and historical records. The database must enforce the normalized company/code uniqueness rule; a confirmed narrower scope would change the index and validator.
8. **Period encoding.** This specification supports monthly `YYYYMM`, financial-year `YYYY`, and quarterly `YYYYQn` forms as an explicit enum-backed grammar. The product owner must confirm the exact financial-year and quarter representation, including whether a six-character-only input rule supersedes the `YYYY` example.
9. **Period consistency boundary.** Period granularity is assumed fixed for the company plus normalized LOB/branch scope, not per collector. A first persisted detail for that scope establishes the granularity. The owner must confirm whether the boundary should instead be per collector or per detail set.
10. **Modify/delete audit model.** Current-row audit fields (`CreatedBy`, `CreatedAt`, `ModifiedBy`, `TransactionDate`, and deletion metadata) are assumed sufficient. An immutable history table is not added unless audit policy requires it.
11. **Delete behavior.** Delete is provisionally a soft delete that records the acting user and transaction date and excludes the record from normal queries. If physical deletion or an inactive status is required, update the command, constraints, and acceptance tests before implementation.
12. **Query mode routing.** Query mode is a read-only `/view/:id` frontend route backed by the same detail endpoint. Save is disabled and no mutation service method is called. A separate backend mode parameter is not required.
13. **Commission precision and limits.** Target amount is a non-negative decimal with four fractional places. Commission and special commission are percentages from 0 through 100 with two fractional places. The owner must confirm whether special commission may exceed the normal commission percentage.
14. **Detail LOB semantics.** A detail row's nullable LOB follows the same Select all representation as the header. The implementation must reject a detail LOB outside the header's applicable scope unless the confirmed business rule explicitly allows cross-scope rows.

## Glossary

| Term | Meaning |
| --- | --- |
| Company context | The company code resolved from authenticated user/global parameters. It is hidden from the UI request model. |
| Collector | The employee or third-party entity assigned to collect overdue amounts. |
| Collector code | The employee code selected from the employee master or the user-entered third-party code. |
| Debt Collector Master | This feature and its persisted collector header and detail records. |
| Detail | A row containing an applicable LOB, period, target amount, commission percentage, and optional Special Commission percentage. |
| Employee | A current active employee/UTPA reference resolved from the employee master. |
| Financial-year period | A period represented by the confirmed `YYYY` grammar. |
| Granularity | The period frequency: Month, Quarter, or FinancialYear. |
| LOB | Line of Business. |
| Normalized scope | The company plus nullable LOB and nullable branch values used for matching and period rules. |
| Query mode | A read-only UI mode. Existing records are displayed and Save is disabled. |
| Select all | UI convenience for the null dimension representation defined by assumption 5. |
| Third Party | A collector not resolved from the employee master. Its code and name/address are entered by the user. |
| UTPA | The employee/UTPA master referenced by the ticket. |

## Requirements

### Ubiquitous requirements

#### REQ-DC-001: India and English presentation

The Debt Collector Master SHALL operate for the India market only. All labels, lookup values, validation messages, seed values, and API display values SHALL be English. The feature SHALL NOT add bilingual fields, Arabic or other non-English values, RTL handling, or bidirectional layout behavior.

#### REQ-DC-002: Authenticated company and user context

The backend SHALL derive company code and acting user identity from authenticated/global context for every request. The frontend SHALL not display an editable company-code field. The API SHALL ignore or reject client-supplied company, created-user, modified-user, or transaction-date values.

#### REQ-DC-003: Authorization and audit

Every Debt Collector Master endpoint SHALL require authenticated SystemAdmin access. Mutation operations SHALL require the corresponding create/modify/delete permission. The system SHALL store the creating user and creation date, and SHALL store the modifying user and transaction date for modifications and deletes.

#### REQ-DC-004: Reference data integrity

LOB, branch, and employee choices SHALL resolve to active records from their masters. The feature SHALL not duplicate master display values as authoritative reference data.

#### REQ-DC-005: Collector field limits

The system SHALL enforce a collector code maximum of 10 characters, name/address maximum of 100 characters, period input limits defined by the confirmed grammar, target amount precision of 10 integer and 4 fractional characters, commission percentage precision of 2 fractional characters, and special commission percentage precision of 2 fractional characters. Exact maximum numeric range remains subject to assumption 13.

### Event-driven requirements

#### REQ-DC-101: Create a collector

WHEN an authorized user submits a valid create request, THE system SHALL validate the company context, collector identity, scope, escalation references, detail rows, period rules, and uniqueness before persisting one collector aggregate atomically. On success it SHALL return the persisted collector with server-generated identifiers and audit values.

#### REQ-DC-102: Modify a collector

WHEN an authorized user submits a valid modify request for an existing collector, THE system SHALL replace the permitted current values atomically, preserve the immutable creation audit values, set `ModifiedBy` and `TransactionDate` from server context, and return the normalized aggregate. It SHALL reject a missing, deleted, or cross-company collector.

#### REQ-DC-103: Delete a collector

WHEN an authorized user confirms deletion, THE system SHALL apply the confirmed delete behavior. Under the provisional assumption, it SHALL soft-delete the collector, set deletion and modification audit values from server context, prevent future normal selection, and retain the record for audit. It SHALL return a successful empty response only after the transaction commits.

#### REQ-DC-104: Query collectors

WHEN an authorized user opens query mode, THE system SHALL return existing non-deleted collectors for the user's company in a deterministic grid-ready list. Each row SHALL include collector code, type, resolved name, scope, detail count, last transaction date, and a query action identifier.

#### REQ-DC-105: Retrieve collector details

WHEN an authorized user selects the query action or opens modify mode, THE system SHALL return the selected collector header, resolved references, detail rows, and audit metadata. It SHALL not expose another company's record.

#### REQ-DC-106: Resolve reference LOVs

WHEN the UI requests references, THE system SHALL return active LOBs, active branches, and active employees/UTPA entries in English, with stable identifiers and display values. Employee reference data SHALL include name/address only if the employee source authorizes those fields.

### State-driven requirements

#### REQ-DC-201: Employee collector state

WHILE collector type is `Employee`, THE UI SHALL expose employee code as an employee-master LOV, display employee name and address as read-only values, and expose optional Next Level and Super Level employee LOVs. The backend SHALL require the selected employee to be active and SHALL reject third-party free-text identity fields for that state.

#### REQ-DC-202: Third-party collector state

WHILE collector type is `ThirdParty`, THE UI SHALL allow a user-entered collector code, name, and address, and SHALL not require an employee-master identity. The backend SHALL require the third-party name/address and SHALL reject inactive or unknown employee-only references as the collector identity.

#### REQ-DC-203: Escalation state

WHILE a Next Level or Super Level value is present, THE value SHALL resolve to an active employee. These fields SHALL remain optional and SHALL be unavailable for third-party identity data except as explicitly confirmed by the product owner.

#### REQ-DC-204: Query mode state

WHILE the form is in query mode, THE UI SHALL render persisted values read-only, SHALL disable Save and delete controls, and SHALL not invoke create, modify, or delete service methods. Navigation back to the list SHALL remain available.

#### REQ-DC-205: Scope state

WHILE LOB and branch values are selected or blank, THE system SHALL normalize the four permitted scope combinations as follows: both blank means company; LOB selected and branch blank means LOB; LOB blank and branch selected means branch; both selected means LOB-plus-branch. No other scope state is valid.

#### REQ-DC-206: Period-granularity state

WHILE a normalized company/LOB/branch scope has persisted details, THE system SHALL use the granularity established by the first detail for that scope. Every subsequent create or modify detail for that scope SHALL use the same granularity until the business-approved replacement or discontinuation process is applied.

### Unwanted-event requirements

#### REQ-DC-301: Duplicate collector code

IF a create or modify request would duplicate a normalized collector code within the company, THEN the system SHALL reject the request with a stable conflict error and SHALL not change persisted data.

#### REQ-DC-302: Invalid reference

IF a submitted LOB, branch, collector employee, Next Level, or Super Level identifier is missing, inactive, outside the company, or unavailable in its master, THEN the system SHALL reject the request with a stable validation error and SHALL identify the invalid field.

#### REQ-DC-303: Invalid scope

IF a request contains an unsupported scope combination, a detail outside the selected header scope, or a branch/LOB relationship that violates the confirmed master rule, THEN the system SHALL reject the request before persistence.

#### REQ-DC-304: Inconsistent period granularity

IF a new detail uses a different granularity from the first persisted detail for its normalized scope, THEN the system SHALL reject the request with an English period-granularity error. For example, a monthly `200904` scope SHALL reject a yearly `2009` detail when the monthly rule is already established.

#### REQ-DC-305: Overlapping periods

IF a detail period overlaps another detail period for the same normalized scope, including another row in the submitted request, THEN the system SHALL reject the request before persistence. Adjacent periods at the same granularity SHALL be allowed when they do not overlap.

#### REQ-DC-306: Invalid period syntax

IF a period does not match an approved Month, Quarter, or FinancialYear grammar, THEN the system SHALL reject it with a stable validation error. The supported grammar SHALL be centralized in a pure period helper and SHALL not be duplicated in controllers.

#### REQ-DC-307: Invalid numeric values

IF target amount, commission percentage, or special commission percentage is missing, malformed, negative, outside the confirmed range, or exceeds the configured precision, THEN the system SHALL reject the request and SHALL not persist partial changes.

#### REQ-DC-308: Invalid escalation relationship

IF Next Level or Super Level is not an active employee, duplicates the collector employee when prohibited by the confirmed hierarchy rule, or violates an approved hierarchy relationship, THEN the system SHALL reject the request with a field-specific error.

#### REQ-DC-309: Missing precondition master

IF the required LOB, Branch, or UTPA/employee master has no usable active data, THEN the UI SHALL show an English precondition error and disable the affected create controls. The backend SHALL still validate references and SHALL not create an aggregate with unresolved data.

#### REQ-DC-310: Unauthorized or cross-company access

IF a request is unauthenticated, lacks the required permission, or addresses a collector owned by another company, THEN the API SHALL return the existing authentication/authorization or not-found policy response without disclosing protected data.

### Complex requirements

#### REQ-DC-401: Collector scope precedence

The system SHALL calculate scope from company context plus nullable LOB and branch values. It SHALL support exactly these meanings: Company level, LOB level, Branch level, and LOB-plus-Branch level.

| LOB | Branch | Meaning |
| --- | --- | --- |
| blank | blank | Company level |
| selected | blank | LOB level |
| blank | selected | Branch level |
| selected | selected | LOB-plus-Branch level |

The system SHALL persist the normalized scope used by uniqueness, detail applicability, query, and period validation. A Select all UI choice SHALL follow assumption 5 and SHALL not create a magic reference record.

#### REQ-DC-402: Period normalization and non-overlap

For each normalized company/LOB/branch scope, the system SHALL parse every period into a comparable start/end interval and granularity. It SHALL establish the first persisted granularity, compare every candidate period with that granularity, and reject any intersecting interval. The comparison SHALL include existing rows and all rows in the current command so a transaction cannot create an internal overlap.

#### REQ-DC-403: Atomic aggregate mutation

For create, modify, and delete, the system SHALL validate all header, reference, scope, detail, period, uniqueness, and authorization rules before committing. Header, detail, and audit changes SHALL commit as one transaction or not at all.

#### REQ-DC-404: Query grid and detail form

The query list SHALL display existing collectors in a grid with a query action. The query action SHALL open the read-only detail route. Create and modify routes SHALL use the same service contract with mode-specific controls. The UI SHALL preserve server validation errors alongside unsaved form state so a failed request is actionable.

#### REQ-DC-405: Layered verification

The implementation SHALL include backend pure property tests for period and scope logic, backend unit tests for validators and handlers with mocked or in-memory repositories, backend integration tests for authorization, gateway-compatible routes, and end-to-end mutation/query behavior, plus frontend Vitest/React Testing Library tests for service mapping, mode behavior, validation, reference loading, successful saves, and error paths.

## Acceptance Criteria

- An authorized user can create an Employee collector at each supported scope level and sees employee name/address from reference data.
- An authorized user can create a Third Party collector with code and name/address entered in English.
- Employee-only Next Level and Super Level fields accept only active employees and remain optional.
- Collector codes are unique within the company under the confirmed case-normalization rule.
- Header and detail LOB/branch scope behavior matches the four-scope table and the confirmed Select all representation.
- A first monthly `YYYYMM` detail fixes the scope to monthly entries; a yearly or quarterly entry for that scope is rejected with an English error.
- Same-granularity overlapping periods are rejected, including overlap among rows submitted in one request.
- Create, modify, delete, and query behaviors have server-side authorization and audit data.
- Query mode shows a grid and detail view with Save disabled and no mutation request.
- Company code never comes from the client payload and is not an editable UI field.
- LOB, branch, and employee preconditions are represented by active reference endpoints and tested failure states.
- The backend and frontend use the existing repository, host, gateway, Axios, MUI, React Router, and test conventions without adding Redux, RxJS, RTL, bilingual fields, or non-English seed values.
