# Requirements Document — FINNOVA-65

## Introduction

FINNOVA-65 provides a SystemAdmin master for routing cheque instruments to a Deposit Bank by Line of Business, level-five Location/Branch, and one Deposit Bank Code. The form edits one rule set at a time and owns Drawee Bank rows, lifecycle, version, audit, and idempotency. Runtime consumers use an internal resolver and receive an immutable routing snapshot before JVE submission.

## Glossary

- **Rule Set:** One LOB + level-five Branch/Location + Deposit Bank Code aggregate.
- **Drawee Bank row:** A normalized concrete bank key or the reserved `OTHERS` fallback.
- **Account No:** Server-resolved read-only account snapshot.
- **Active set:** A rule set and active row eligible for the evaluation date.
- **Routing snapshot:** Immutable rule-set, account, match, and timestamp facts consumed by Receipt Processing/JVE.

## Dependencies and Assumptions

- Existing LOB, Location, Drawee Bank, F&A bank-account, JWT, EF Core, SystemAdmin policy, and YARP conventions remain authoritative.
- The existing F&A bank-account entity has no separate bank-code field. The delivered reference adapter maps Deposit Bank Code through the existing bank-name value and returns the account snapshot.
- `Location` means an active level-five `Branch` internally represented by `BranchId`.
- FINNOVA-16 `ChallanRule` remains separate and is not modified by FINNOVA-65.
- All labels, fixtures, validation messages, and tests are English and India-specific. No Arabic, bilingual fields, RTL, Redux, or RxJS is introduced.

## Requirements

### Requirement 1 — Form and service

1. THE UI SHALL display `Challan Rule Creation`, required `Line of Business`, `Location`, and `Deposit Bank Codes`, read-only `Account No`, `Active`, a `Sl.No. / Drawee Bank / Actions` grid, and `Save`, `Clear`, and `Cancel`.
2. WHEN LOB changes, THE UI SHALL clear Location, Deposit Bank Code, Account No, and pending rows.
3. WHEN Location changes, THE UI SHALL clear Deposit Bank Code, Account No, and pending rows.
4. THE service layer SHALL provide typed real and mock implementations using the shared axios instance and feature-owned lookup paths.

### Requirement 2 — Validation and uniqueness

1. WHEN a bank code is selected, THE backend SHALL resolve exactly one active F&A account and SHALL return Account No as server data.
2. WHEN a save contains duplicate normalized rows, more than one `OTHERS`, an inactive master, or an ambiguous account, THE backend SHALL reject the complete mutation.
3. IF an active set already uses the same LOB + Location + Deposit Bank Code, THEN creation or activation SHALL return a conflict.
4. IF a concrete Drawee Bank or `OTHERS` is active in another set for the same LOB + Location, THEN the complete save SHALL return the specified English conflict.
5. THE backend SHALL trim and uppercase keys invariantly before validation, persistence, and resolution.

### Requirement 3 — Persistence and lifecycle

1. WHEN a valid create or full-replacement update is received, THE backend SHALL persist one aggregate, active row state, account snapshot, version, audit event, and idempotency record atomically.
2. WHEN a mutation repeats an idempotency key with the same fingerprint, THE backend SHALL return the original result without another version increment; a changed fingerprint SHALL conflict.
3. WHEN activation or inactivation is requested with a stale version, THE backend SHALL return a concurrency error and preserve the stored aggregate.
4. Inactive sets SHALL remain visible to administrators and SHALL be excluded from runtime resolution.

### Requirement 4 — Runtime resolution

1. WHEN a pre-posting consumer supplies LOB, Branch, Drawee Bank, evaluation date, and correlation ID, THE resolver SHALL select one active applicable set and active row.
2. THE resolver SHALL prefer an exact normalized concrete key over `OTHERS`.
3. IF no active or unique set/row applies, THEN resolution SHALL fail closed with an English configuration error.
4. THE consumer SHALL persist the returned snapshot before authorization/JVE submission and SHALL not resolve again after posting.

### Requirement 5 — Security and verification

1. Missing or invalid JWT SHALL return 401. A non-SystemAdmin authenticated user SHALL return 403.
2. Actor and timestamp SHALL come from trusted server context; account credentials and bearer tokens SHALL not be exposed.
3. Focused rule-set unit, property, API, and frontend tests SHALL pass. Full backend test limitations are recorded in the FINNOVA-66 verification section because the same test project is shared.
