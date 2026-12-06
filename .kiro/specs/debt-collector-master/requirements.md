# Requirements Document

## Introduction

The Debt Collector Master (source: FRS Collections, section 7; Epic FINNOVA-29 Debt Collection; no Jira story yet) keeps the **collection staff** to whom overdue accounts are assigned. Each record is one **collector** (a person). Every collector is tied to a **Debt Collector in Entity Master** (FINNOVA-11, `EntityType.DebtCollector`), which is the collecting party the person works for: the company's own collections unit or an outside agency.

The FRS gives these rules, which this spec follows:

- A collector is either an **Employee** (picked from the employee list) or **Third party** (name and address typed in).
- A collector is defined for one scope: **company** (LOB and Branch blank), **LOB**, **Branch**, or **LOB and Branch**. One scope logic is used for all collectors (FRS 7.4.3).
- Optional **Next level** and **Super level** escalation contacts, employees only.
- A grid of **monthly targets** with commission % and special commission %, with one consistent period format (FRS 7.4.5, 7.4.6).
- Changes keep the user id and date.

The Automated Debt Collector Assignment (spec `debt-collector-auto-assignment`) assigns accounts to the collectors in this master. It reads the collector's LOB and Branch to decide which accounts the collector may receive.

The feature is hosted in `Finnova.SystemAdminService` behind `Finnova.ApiGateway`. The UI is in Finnova-UI. India-only, English-only, no RTL.

### Dependencies and Cross-Cutting Assumptions

- **Dependency D1 (Entity Master):** `EntityMaster` rows of type `DebtCollector` exist and are active.
- **Dependency D2 (Employees):** The platform has no separate employee master. The **User Management** users (`UserAccount`) are the Employee Master. **Confirmed by the product owner.**
- **Dependency D3:** LOB and Branch masters (existing reference ports).
- **Assumption A1 (Entity link):** Every collector, employee or third party, must link to an active Debt Collector in Entity Master. An employee collector links to the Entity Master Debt Collector that represents the in-house collections unit.
- **Assumption A2 (Scope mode):** One scope mode applies to the whole company. It is a setting, default **LobBranch** (branch-wise). Values: `Company`, `Lob`, `Branch`, `LobBranch`. Changing the mode needs a rework of existing collectors first: the service rejects a new or changed collector that does not match the mode, as FRS 7.4.3 asks.
- **Assumption A3 (Monthly targets):** Targets are monthly only, period `YYYYMM`. This follows the monthly Demand cycle.
- **Assumption A4 (Employee once):** An employee can be one collector only (unique per user).
- **Assumption A5 (Soft delete, confirmed):** A collector is deactivated (soft deleted), never removed, so assignment history stays valid. **Confirmed by the product owner.**
- **Assumption A6 (Commission rates):** Commission % and Special Commission % are 0 to 100 with up to 2 decimals. FRS shows a 2-character size, which would stop values like 2.5. **Decimal values confirmed by the product owner.**
- **Assumption A7 (Region):** Region is a node of the Location Master tree (no separate Region master). The collector scope here stays LOB and Branch; Region is a criterion of the allocation rules in `debt-collector-auto-assignment` (task 14). A Branch is a Location at level 5, so its Region is found from the tree.
- **Assumption A8 (Permissions):** New program `DebtCollectorMaster` (module `Collections`) with Query, Add, Modify.
- **Note (Localization):** India-only, English-only. Amounts are INR.

## Glossary

- **Debt Collector Master**: The catalog of collectors.
- **Collector**: One person who collects dues. Has a unique **DC Code**.
- **Collector Type**: `Employee` or `ThirdParty`.
- **Entity Debt Collector**: The `EntityMaster` row (type `DebtCollector`) that the collector belongs to.
- **Scope**: The LOB and Branch the collector serves. A blank LOB or Branch means all.
- **Scope Mode**: The company-wide scope style (A2).
- **Next Level / Super Level**: Escalation employees above a collector.
- **Target Row**: Period, target amount, commission %, special commission %, optional LOB.
- **Collector_Master_Service**: The backend slice.
- **Collector_Master_UI**: The React screen.

## Requirements

### Requirement 1: Create a collector

**User Story:** As a Collections Operations Head, I want to register each collector, so that accounts can be assigned to the right person.

#### Acceptance Criteria

1. WHEN an authorized user submits a valid collector, THE Collector_Master_Service SHALL save it with IsActive true and return it with the Entity Debt Collector's code and name.
2. THE Collector_Master_Service SHALL require a DC Code of 1 to 10 characters from A-Z, 0-9, hyphen, underscore, store it trimmed and upper case, and keep it unique (FRS 7.6).
3. THE Collector_Master_Service SHALL require the Entity Debt Collector to exist, be of type `DebtCollector`, and be active.
4. WHERE Type is `Employee`, THE Collector_Master_Service SHALL require an active user, SHALL copy the user's name into Name, and SHALL reject a user that is already a collector (A4).
5. WHERE Type is `ThirdParty`, THE Collector_Master_Service SHALL require Name (max 100) and Address (max 200) and SHALL not accept a user id.
6. THE Collector_Master_Service SHALL apply the Scope rules in Requirement 2.
7. WHERE Next Level or Super Level is supplied, THE Collector_Master_Service SHALL require an active user, SHALL reject the collector's own user, and SHALL reject the same user in both fields (FRS 7.4.4).
8. THE Collector_Master_Service SHALL take the actor from the validated JWT principal and write one audit entry.

### Requirement 2: Scope

#### Acceptance Criteria

1. THE Collector_Master_Service SHALL validate the LOB and Branch against the configured Scope Mode: `Company` needs both blank; `Lob` needs LOB set and Branch blank; `Branch` needs Branch set and LOB blank; `LobBranch` needs both set.
2. IF the scope does not match the mode, THEN THE Collector_Master_Service SHALL reject the request with a message that names the mode and the fields required.
3. WHERE LOB or Branch is supplied, THE Collector_Master_Service SHALL require it to exist and be active.
4. THE Collector_Master_Service SHALL expose a pure `Covers(collectorLob, collectorBranch, accountLob, accountBranch)` rule: a blank collector value covers every account value.

### Requirement 3: Targets and commission

#### Acceptance Criteria

1. THE Collector_Master_Service SHALL accept zero or more target rows. Each has Period, Target Amount, Commission %, optional Special Commission %, optional LOB.
2. THE Collector_Master_Service SHALL require Period as `YYYYMM` (six digits, year 2000 to 2100, month 01 to 12) (A3).
3. IF a period is not in the monthly format, THEN THE Collector_Master_Service SHALL reject it with the message `Period must be in YYYYMM format (monthly). Yearly or quarterly entry is not allowed.`
4. THE Collector_Master_Service SHALL reject two rows with the same Period and LOB.
5. THE Collector_Master_Service SHALL require Target Amount of 0 or more (INR, 2 decimals) and Commission % and Special Commission % from 0 to 100.
6. WHERE the collector has an LOB, a row LOB SHALL be blank or equal to it. Rows are stored ordered by Period.

### Requirement 4: Modify, activate, deactivate

#### Acceptance Criteria

1. WHEN an authorized user updates a collector, THE Collector_Master_Service SHALL apply the same checks as create. Code and Type SHALL NOT change.
2. THE Collector_Master_Service SHALL replace the target rows with the submitted list in the same transaction.
3. THE Collector_Master_Service SHALL support activate and deactivate. A deactivated collector SHALL stay readable and SHALL NOT receive new assignments.
4. THE Collector_Master_Service SHALL write one audit entry per create, update, activate, and deactivate with old and new values, actor, and UTC time (FRS 7.4.8).

### Requirement 5: Query

#### Acceptance Criteria

1. THE Collector_Master_Service SHALL list collectors with filters (search on code and name, type, Entity Debt Collector, LOB, Branch, active) and paging (page size 1 to 100), ordered by Name then Code.
2. THE Collector_Master_Service SHALL return one collector with its target rows, and its audit trail newest first.
3. THE Collector_Master_Service SHALL expose reference lists for the UI: active Entity Debt Collectors, active users, active LOBs, active Branches, and the current Scope Mode.

### Requirement 6: Authorization, errors

#### Acceptance Criteria

1. Every endpoint SHALL require an authenticated caller with program access `DebtCollectorMaster`: Query to read, Add to create, Modify to update and activate.
2. Errors SHALL be RFC 7807 problem details with `code` and `correlationId`: `ERR-DCM-400` validation, `ERR-DCM-404` not found, `ERR-DCM-409` duplicate code or duplicate employee, `ERR-DCM-500` unexpected.
3. THE Collector_Master_Service SHALL NOT return passwords, contact data of users, or other personal data beyond code, name, and address of the collector.

### Requirement 7: Integration with assignment

#### Acceptance Criteria

1. THE assignment engine SHALL assign only to active collectors whose Entity Debt Collector is also active.
2. THE assignment allocation rules SHALL reference the collector (this master), and SHALL take the collector's LOB and Branch as the rule's LOB and Branch when the rule leaves them blank.
3. IF a rule's own LOB or Branch conflicts with the collector's, THEN THE assignment SHALL ignore that rule at run time and the rule screen SHALL reject it when saved.

### Requirement 8: Collector_Master_UI (Finnova-UI)

#### Acceptance Criteria

1. THE Collector_Master_UI SHALL show a list with filters and a create and edit dialog with the collector fields and an editable target grid.
2. WHEN Type is `Employee`, THE Collector_Master_UI SHALL show a user picker and fill Name from it. WHEN Type is `ThirdParty`, it SHALL show Name and Address fields.
3. THE Collector_Master_UI SHALL show only the LOB and Branch fields the Scope Mode needs and SHALL run the same validation as the backend.
4. WHEN the API returns 409, THE Collector_Master_UI SHALL show the message and keep the user's input.

### Requirement 9: Tests

#### Acceptance Criteria

1. Backend tests SHALL cover code rules, type rules, every scope mode, escalation rules, period format and duplicates, commission range, employee uniqueness, and audit.
2. An FsCheck property (min 100 iterations) SHALL show: for any collector scope and account, `Covers` is true exactly when each non-blank collector field equals the account field.
3. Frontend Vitest tests SHALL cover the validation helper, the mock service, and the page type switch.
