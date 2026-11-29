# Requirements Document — FINNOVA-66

## Introduction

FINNOVA-66 provides an India-only, English-only Cashier workflow for listing eligible receipts, selecting and excluding instruments, generating one Bank Deposit Challan, and printing the resulting pay-in-slip. The browser supplies filters and server-issued receipt IDs. The backend calculates totals, persists challan membership and routing snapshots, locks receipts, and submits the approved JVE request. The feature does not write canonical journal tables.

## Glossary

- **Receipt:** The FINNOVA-61 receipt aggregate.
- **Eligible receipt:** Active, non-cancelled, non-bounced, non-challaned receipt in the requested LOB and Branch scope.
- **Challan:** Immutable feature record containing selected receipt snapshots and the server-issued challan number.
- **Routing snapshot:** Immutable FINNOVA-65 result copied into challan membership before JVE submission.
- **Pay-in-slip:** Server-rendered English HTML containing the challan and selected instrument data.
- **JVE:** Existing JV Posting Engine submission boundary and canonical journal owner.

## Dependencies and Assumptions

- Existing Receipt, JVE inbox, LOB, Branch, F&A bank, Drawee Bank, JWT, EF Core, and YARP infrastructure remain authoritative.
- Receipt compatibility fields `IsCancelled`, `IsBounced`, `IsChallaned`, and `ChallanId` are part of the delivered Receipt extension. Existing receipt-mode values are mapped to the English UI contract: Cash, Cheque, and PDC.
- Deposit-bank account lookup uses the existing F&A bank account table. The current adapter matches the selected bank code against the account bank name because the existing F&A entity has no separate bank-code field.
- The delivered print representation is escaped `text/html; charset=utf-8`.
- The two generated migrations include the current model snapshot, including pre-existing uncommitted receipt changes. They must be reviewed against the deployment database before application.
- All display data and fixtures are India-specific English values. No Arabic, bilingual fields, RTL, Redux, or RxJS is introduced.

## Requirements

### Requirement 1 — Screen and contracts

1. WHEN a Cashier opens the create route, THE UI SHALL display `Home > Collections > Challan Generation`, `Challan Generation - Create`, the required filters, `Past Receipts`, the five actions, and the instrument grid.
2. WHEN a Cashier opens `/collections/challan-generation/view/:challanId`, THE UI SHALL display `Challan Generation - View`, the server challan number, and the current posting status.
3. THE UI SHALL use server receipt IDs for selection and shall display `Sl.No`, `Instrument Date`, `Receipt No`, `Entity/Customer Code`, `Entity/Customer Name`, `Drawee Bank`, `Location`, `Amount`, and `Exclude`.
4. THE service layer SHALL provide shared-axios real and deterministic India-only mock implementations selected by `VITE_USE_MOCK_API`.

### Requirement 2 — Listing and dependent filters

1. WHEN LOB changes, THE UI SHALL reload Branch options and clear Branch, Deposit Bank, rows, selection, exclusions, and totals.
2. WHEN Branch changes, THE UI SHALL reload Deposit Bank options and clear Deposit Bank, rows, selection, exclusions, and totals.
3. WHEN a valid listing request is received, THE backend SHALL validate required IDs and date, query the authoritative Receipt table, apply eligibility/type/date predicates, order deterministically, and return page metadata.
4. IF required listing data is missing, THEN THE backend SHALL return an English validation error without changing receipt state.

### Requirement 3 — Selection and generation

1. WHEN a row is selected, THE UI SHALL retain its server ID and amount across page changes.
2. WHEN a row is excluded, THE UI SHALL remove it from selection and displayed totals; restoring it SHALL require a current eligible listing.
3. WHEN generation is requested, THE backend SHALL re-query every submitted ID, recheck scope and eligibility, calculate the two-decimal INR total, allocate a server challan number, resolve FINNOVA-65 once per receipt, persist immutable snapshots, mark receipts challaned, and commit one challan transaction.
4. IF any submitted receipt is missing, changed, already challaned, or out of scope, THEN THE backend SHALL roll back the feature transaction and return a conflict.
5. IF an idempotency key is repeated with equivalent input, THEN THE backend SHALL return the original challan; a changed fingerprint SHALL return a conflict.

### Requirement 4 — JVE and printing

1. WHEN the challan transaction commits, THE backend SHALL submit one `Collections.ChallanPayInSlip` JVE request after commit.
2. IF JVE submission fails, THEN THE backend SHALL retain the challan, receipt locks, snapshots, and request identity and SHALL return a dependency error.
3. WHEN an approved challan is printed, THE backend SHALL return escaped HTML with challan number, date, LOB, Branch, Deposit Bank, every selected row, INR total, challan status, and posting status.
4. THE UI SHALL call print with `challanId`, not the display challan number.

### Requirement 5 — Rule-set administration

1. THE SystemAdmin UI SHALL provide `/system-admin/challan-rule-sets`, create, and edit routes and SHALL display one LOB + Location + Deposit Bank Code scope with read-only Account No and local Add/Edit/Delete row editing.
2. WHEN a valid rule set is saved, THE backend SHALL normalize Drawee Bank keys, validate active masters and the deposit account, persist the complete row list, write audit data, and return the committed version.
3. IF an active set, concrete Drawee Bank, or `OTHERS` mapping conflicts within the LOB + Location scope, THEN THE backend SHALL reject the complete mutation.
4. WHEN an administrator lists, details, or audits rule sets, THE backend SHALL return typed responses. Runtime resolution SHALL prefer a concrete active row over `OTHERS` and SHALL fail closed when no unique active candidate exists.
5. THE SystemAdmin routes SHALL require the existing SystemAdmin policy. The challan routes SHALL require the CashierChallan policy and JWT authentication.

### Requirement 6 — Verification and limitations

1. The focused backend challan tests and frontend challan tests SHALL pass.
2. The frontend full suite SHALL pass.
3. The full backend suite SHALL report only environment-dependent SQL sample failures when `FINNOVA_SAMPLE_SQL_CONNECTION` is absent; unrelated failures SHALL be treated as blockers.
4. Runtime smoke checks SHALL verify both hosts, gateway aliases, health endpoints, and unauthenticated responses.
