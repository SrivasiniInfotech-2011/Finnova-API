# Requirements Document

## Introduction

Collections Reporting (Epic: FINNOVA-29 Debt Collection; Jira FINNOVA-73 "Collections Reporting - Overdue (OD), NPA Movement Reports and Automated Scheduler") gives Credit Risk and Collections Analysts a reporting suite for portfolio health, plus an automated scheduler that e-mails the reports as Excel, PDF, or CSV files.

Jira scope (authoritative):

- **OD Status Report**: contract-level overdue register with ageing buckets, asset description, ROP filing status, TCSMP metrics.
- **Consolidated OD Summary**: overdue amounts across ageing slabs, grouped by Line of Business, for a From/To range, with Print.
- **Cheque Return Reports**: daily first-time returns, and Debt Collector-wise return registers.
- **NPA Movement Summary**: Opening Gross NPA, Additions, Exits/Recoveries, Closing Net NPA.
- **ROP and Commercial Court Register** (deferred to a separate story, see the decisions below): legal complaint status (Summons 1 and 2, Public Prosecutor transfer, rulings).
- **Automated Report Scheduler**: frequencies Daily, Weekly, Fortnightly, Monthly, Quarterly, Annually; formats Excel (.xlsx), PDF, CSV; recipient e-mail lists. Example: "Daily DC Wise Cheque Return Report", Daily 08:00 AM, Excel, one recipient, the batch generates and e-mails the file.

The product owner added one report: **Days Past Due (DPD)**. It buckets dues by the preset days of the Aging Bucket Master, using `AgingBucketResolver` and `OverdueAgeCalculator`, so its buckets equal the buckets used by debt collector assignment.

How it works, in short: a **nightly batch** (starts on the day after the monthly Demand Run Date, not before 01:00 Asia/Kolkata) writes an **Overdue Snapshot** for each Line of Business, one row per overdue account, holding the date the account became overdue (computed by the existing `OverdueAgeCalculator`). Every overdue report reads that table with set-based queries and classifies each row with the current Aging Bucket Master in memory. Cheque returns are recorded as events. A **scheduler worker** builds the reports on their schedule and e-mails the files. The feature is hosted in `Finnova.SystemAdminService` behind `Finnova.ApiGateway`; the UI is in Finnova-UI. India-only, English-only, no RTL.

### What exists today and what does not (researched in code, 2026-12-06)

| Need | Status in code | Decision in this spec |
|---|---|---|
| Overdue amount per account | `DemandRow.Arrears` (Demand Processing, monthly) | Reuse through `IOverdueAccountSource` (existing) |
| Overdue days and buckets | `OverdueAgeCalculator`, `AgingBucketResolver`, Aging Bucket Master (FINNOVA-68, implemented) | Reuse |
| Debt Collector of an account | `debt_collector_assignments` (Status Active), `DebtCollectorMaster` | Reuse (read only) |
| Cheque receipt data | `Receipt`, `ReceiptLine`, `ReceiptChequeDetail` (instrument no, date, drawee bank) | Reuse |
| Cheque **return event** (date, reason) | Only `Receipt.IsBounced` (a flag, never written by any code) | **New entity** `ChequeReturnEvent` + record endpoint; also sets `IsBounced` |
| NPA classification history | None | **Derived** from the Overdue Snapshot (NPA = days past due above a threshold, default 90) |
| Provision (Net NPA) | Spec `delinquent-provision-parameter-master` exists, **no code** | **Deferred** behind `IProvisionAmountSource` (default: provision 0) |
| Asset description of a contract | `Asset` master exists, but no link from account to asset | **Deferred** behind `IOdSupplementSource` (blank column) |
| ROP filing status, TCSMP | No entity, no definition of "TCSMP" anywhere | **Deferred** behind `IOdSupplementSource` (blank columns) |
| ROP and Commercial Court cases | Only the `Court` master (names, no cases) | **Deferred** behind `ILegalCaseSource` (empty register, ready to fill) |
| Excel writer | None (csproj has QuestPDF only) | **Add ClosedXML 0.105.1** (MIT) |
| PDF writer | QuestPDF 2024.12.3 in `Finnova.Service` (Community licence) | Reuse the package |
| E-mail sender | None (no SMTP, no `IEmail*` anywhere) | New port `IReportMailer`; SMTP through the built-in `System.Net.Mail`; not configured means the run fails with a clear reason |

### Product-owner decisions (2026-12-06, CONFIRMED; they supersede any conflicting text below)

- **Assumption A12/A13/A15 confirmed:** NPA means more than 90 days past due. Gross NPA is the overdue arrears of NPA accounts (no outstanding ledger). Net NPA equals Gross NPA until the provision master (FINNOVA-15) is built (`IProvisionAmountSource` stays, default provision 0).
- **Assumption A5 confirmed:** Report slabs come from the Aging Bucket Master. The owner publishes 0-30, 31-60, 61-90, 91-180, 181-365 and above 365 there. This build seeds nothing.
- **Assumption A16 confirmed (backfill):** NPA history starts at the first snapshot. A backfill is needed before go-live. `POST /api/collections-reports/snapshots/build` takes an optional period (`periodYear`, `periodMonth`) per Line of Business, so an admin builds each past Demand period with it. Nothing more is built.
- **Assumption A17 superseded (ROP and Commercial Court Register):** OUT OF SCOPE, deferred to a separate story. The report key `rop-court-register`, `ILegalCaseSource` and Requirement 9 are not built. The catalogue has six reports.
- **Assumption A18 superseded (ROP filing status, TCSMP, asset description):** OUT OF SCOPE, separate story. The OD Status Report has no ROP Filing Status, TCSMP or Asset Description columns (no blank columns), and `IOdSupplementSource` is not built. Asset description has no real source (no account-to-asset link), so it is removed too. Requirement 3.2 lists the remaining columns; Requirement 3.6 does not apply.
- **Assumption A24 superseded (E-mail delivery):** DEFERRED to a separate story. No SMTP code, no SMTP or recipient-domain settings, no recipients on a schedule. `IReportMailer` stays as a port with `NotConfiguredReportMailer` (throws "E-mail delivery is not configured") and nothing calls it. Requirements 11.1/11.2 (recipients), 12.3 (mail), 12.7/12.8 (attachment size, mail not configured), 12.10 (subject and body), 13.4 (SMTP password) and 15.5 (recipient validation) do not apply.
- **Scheduler output (replaces mail):** For each due occurrence the runner builds the report, exports the chosen formats (CSV, XLSX, PDF) and **stores each file** in table `report_schedule_run_files` (run id, format, file name, content type, size, bytes). Users download a file from the run history: `GET /api/collections-reports/schedules/{id}/runs/{runId}/files/{format}` (policy `CollectionsReportSchedule` Query). A file above `MaxFileMegabytes` (20) fails the run. The run response lists its files. **Retention:** files are kept until a cleanup story defines a policy (deferred).
- **Reference docs:** R1.1 catalogue is `od-status`, `od-summary`, `days-past-due`, `cheque-return-daily`, `cheque-return-dc-wise`, `npa-movement`.

### Dependencies and Cross-Cutting Assumptions

- **Dependency D1:** specs `aging-bucket-parameter-master` (FINNOVA-68), `debt-collector-master`, `debt-collector-auto-assignment` are implemented on branch `feature/FINNOVA-29-debt-collection` (migration `AddDebtCollectionFeatures`). This spec reads their tables and classes and changes none of them.
- **Dependency D2:** Demand Processing (`DemandRun`, `DemandRunRevision`, `DemandRow`), Receipt Processing (`Receipt`, `ReceiptLine`, `ReceiptChequeDetail`), Location Master (branches are `Location` rows), Line of Business master.
- **Dependency D3:** FINNOVA-70 (DC Diary) is built in parallel. Nothing here depends on its files. The Diary shows "cheque returns" from `Receipt.IsBounced`, so recording a return in this spec makes the Diary list correct as well.
- **Assumption A1 (Overdue value):** Overdue amount = `Arrears` of the Demand row, the same value debt collector assignment uses (assignment Assumption A1). The OD Status Report also shows ODI, other charges, and current due as separate columns and a "Total Overdue" = Arrears + ODI + Other Charges. Buckets, summaries, DPD, and NPA use **Arrears only**. Confirm.
- **Assumption A2 (Overdue days, confirmed by the product owner):** Days Past Due = days from the Demand Run Date of the oldest period in the unbroken chain of monthly arrears, produced by `OverdueAgeCalculator` through `IOverdueAccountSource.ReadAsync`. Monthly Demand only. The reports never re-implement the rule.
- **Assumption A3 (Snapshot, performance):** A snapshot is one header per (Line of Business, Demand period) plus one row per overdue account. It is a pure function of the Demand data, so a rebuild gives the same numbers. Its **as-of date is the Demand Run Date + 1 day** ("valid from"). The row stores `OverdueSinceDate = asOf - overdueDays`, so days past due on any later date is `date - OverdueSinceDate`. This keeps the table small (about 600,000 rows a year for 50,000 overdue accounts) and still gives exact daily ageing and daily NPA flips without a daily rewrite. Reports use the latest snapshot with `AsOfDate <= report date`.
- **Assumption A4 (Central batch, next-day SLA, confirmed):** One worker builds snapshots centrally for all branches. It builds a period on a business day after the Demand Run Date and not before 01:00 Asia/Kolkata (option `SnapshotStartAfterLocalTime`), so reports are ready on the afternoon of the day after the Demand Run Date. Target: 50,000 overdue accounts in under 5 minutes. A re-run for the same Demand revisions is a no-op. A revised Demand run (new revision ids) **replaces** the snapshot of that period (derived data, not an audit record).
- **Assumption A5 (Ageing slabs):** Slabs come from the **Current** Aging Bucket Master via `AgingBucketResolver` (exact LOB+Branch, Branch, LOB, Company). The Jira slabs 0-30, 31-60, 61-90, 91-180, 181-365, >365 days are an **example**, not seeded by this spec. The product owner publishes them in the Aging Bucket Master (screen "Aging Bucket Master"). Report columns follow the configured slabs. An account beyond the last slab goes to the last slab (FINNOVA-68 Assumption A4). Manual Category moves of FINNOVA-69 do not change report buckets, because buckets are defined by days.
- **Assumption A6 (Consolidated OD Summary range):** From and To select the **monthly Demand periods whose Demand Run Date lies in the range**. The report shows one block per period and Line of Business, with every account aged as of that period's snapshot date (Run Date + 1). It shows the overdue accounts and balances per ageing slab. The totals row appears only when the range covers one period, because adding positions of different dates would double count. Gherkin: From 2026-01-01, To 2026-10-31 gives the periods 2026-01 to 2026-10 (Print = PDF export).
- **Assumption A7 (Days Past Due report):** Position **as on** a date (default today), grouped by Line of Business (default), Branch, or Debt Collector, with accounts and overdue amount per configured slab, total, and average DPD. The OD Status Report is the contract-level list; the DPD report is the bucket matrix.
- **Assumption A8 (Debt Collector shown):** The Debt Collector in overdue reports is the **current active assignment** (table `debt_collector_assignments`, Status Active). Reports of past dates show today's collector, not the collector of that date. Accounts without one show "Unassigned".
- **Assumption A9 (Cheque return event):** Returns are recorded through `POST /api/collections-reports/cheque-returns` (receipt, return date, reason). The command also sets the existing `Receipt.IsBounced` flag (nothing writes it today; Challan Processing already excludes bounced receipts and the DC Diary lists them). It does **not** post a journal or a cheque return charge (appropriation component `ChequeReturnCharges` exists, but posting belongs to a later bank reconciliation story). A data-entry screen is **not** part of this spec (API only); the bank reconciliation or receipt story will call it. Confirm.
- **Assumption A10 (First-time return):** A return is first-time when no earlier return event exists for the same cheque (same account, instrument number, and drawee bank) or the same receipt. Repeat returns of a re-presented cheque get `ReturnSequence` 2, 3, and so on. The event stores the account of the first receipt line, the whole cheque amount (`Receipt.DocAmount`), and the Debt Collector active on the recording date (snapshot).
- **Assumption A11 (Return reasons):** Fixed list of English reasons: FUNDS_INSUFFICIENT, ACCOUNT_CLOSED, PAYMENT_STOPPED, SIGNATURE_MISMATCH, ACCOUNT_BLOCKED, EXCEEDS_ARRANGEMENT, STALE_OR_POST_DATED, OTHER. No master table.
- **Assumption A12 (NPA definition):** An account is NPA on a date when its days past due on that date is **greater than 90** (Reserve Bank of India 90-day norm). The threshold is the option `NpaThresholdDays` (default 90). One threshold for all Lines of Business. Confirm. Sub-classification (Sub-standard, Doubtful, Loss) is not reported here.
- **Assumption A13 (NPA amount):** No outstanding-principal ledger exists in the code, so **Gross NPA = overdue amount (Arrears) of the NPA accounts**, not total outstanding. This understates Gross NPA compared with the regulatory figure. Upgrade path: add an outstanding column to the snapshot when the loan ledger exists. Confirm with Credit Risk before external use.
- **Assumption A14 (NPA movement):** Opening is the position at the end of the day before From; Closing is the position at To (clamped to today). Per account: not NPA to NPA = **Addition** (full closing amount); NPA to not NPA or gone = **Exit** (full opening amount); NPA both times with a higher amount = **Increase in existing NPA**; lower amount = **Recoveries (part)**. Identity: Opening + Additions + Increase - Recoveries - Exits = Closing. Jira's "Exits/Recoveries" is shown as the two columns Recoveries (Part) and Exits (Upgrade/Closure).
- **Assumption A15 (Net NPA and provision):** Closing Net NPA = Closing Gross NPA - Provision. The provision master (FINNOVA-15) is a spec only. `IProvisionAmountSource` has a default that returns no provision, so **Net equals Gross** and the report states this in its notes until the provision story is implemented.
- **Assumption A16 (NPA history starts at the first snapshot):** Before the first snapshot exists, opening positions are zero and everything shows as an Addition. Backfill: run `POST /api/collections-reports/snapshots/build` for each past period (the build is historical-safe because it uses the Demand Run Date of the period). Recommended before go-live.
- **Assumption A17 (ROP and Commercial Court register, deferred):** No legal case data exists. The register ships as a working screen, export, and schedule target, reading `ILegalCaseSource`. The default source is empty, so the register shows no rows and a note says so. A later "Legal Case Management" story supplies the source. "ROP" is used as in the Jira text; its expansion is not defined in any Finnova document. Confirm.
- **Assumption A18 (Asset description, ROP filing status, TCSMP, deferred):** The OD Status Report has these three columns. Their values come from `IOdSupplementSource` (default: blank). "TCSMP" is not defined anywhere, so no metric is invented. The product owner must define it (suggest a story). The report notes list the columns as unavailable.
- **Assumption A19 (Partly failed Demand):** A period whose Demand run is `PartiallyFailed` is snapshotted with `IsComplete = false`. Reports add a warning note. Accounts missing from such a snapshot show as NPA exits, so the note matters.
- **Assumption A20 (Report size limits):** A report may hold at most 200,000 rows (option `MaxReportRows`); more fails with a request to narrow the filters. The on-screen preview shows the first 1,000 rows. PDF holds the first 5,000 rows and says so. Excel and CSV hold all rows. A mail attachment set above 20 MB fails the run.
- **Assumption A21 (Scheduler cadence):** A schedule has a Start Date, a time of day (HH:mm, Asia/Kolkata), and a frequency. Occurrences are `StartDate + k x step` (Daily 1 day, Weekly 7 days, Fortnightly 14 days, Monthly 1 month, Quarterly 3 months, Annually 1 year; month and year steps clamp to the month end, so a start on the 31st runs on the last day of short months). Missed occurrences (server down) are **not** caught up: after downtime the schedule runs once, then continues. A failed run is not retried before the next occurrence; **Run now** exists.
- **Assumption A22 (Date presets):** The scheduler cannot store fixed dates, so each schedule stores a preset resolved at run time in Asia/Kolkata: Today, Yesterday, Month to date, Previous month, Financial year to date (financial year starts 1 April). From = start, To = end, As on = To. The cheque return schedule in the Jira example uses Yesterday.
- **Assumption A23 (Snapshot wait):** A scheduled report that reads snapshots waits (checks again at the next poll) until the latest completed Demand period older than today has its snapshot, for at most `MaxSnapshotWaitHours` (default 6) after its due time; then it runs with the data available and says so in the run history.
- **Assumption A24 (E-mail):** Mail goes through `IReportMailer`. The default `SmtpReportMailer` uses `System.Net.Mail.SmtpClient` (no new package, no MailKit, so no extra dependency to patch). Settings `CollectionsReports:Smtp:*`; the password comes from an environment variable or user secrets, never from `appsettings.json`. When `Host` is empty the run is recorded as Failed with "E-mail is not configured". Recipients are validated e-mail addresses (at most 50). `AllowedRecipientDomains` (empty = any) limits recipients to company domains. The mail body carries no customer data; the attachments do. Confirm the SMTP relay and the domain list.
- **Assumption A25 (Excel library):** ClosedXML 0.105.1 (MIT) is added to `Finnova.Service`. Plain OpenXML SDK is the alternative (more code, no benefit here). QuestPDF stays for PDF.
- **Assumption A26 (Permissions):** New programs, module `Collections`: `CollectionsReport` (Query: view and export reports), `ChequeReturnEntry` (Add: record a return), `CollectionsReportSchedule` (Query, Add, Modify; Add also covers manual snapshot build, Modify covers Run now). Admin role has them by the existing mechanism; Role Center mapping for non-admin users is a data task.
- **Assumption A27 (Scope, data privacy):** Reports cover all branches (no branch isolation, like assignment Assumption A13). Reports and e-mails contain customer names and account numbers, so access follows the program policies above and the recipient allow-list. No other personal data (phone, address, PAN) is read.
- **Assumption A28 (Hosting, audit):** The API and both workers run in `Finnova.SystemAdminService` (gateway alias `/api/ua/api/collections-reports/**`). A schedule keeps `CreatedBy` and `UpdatedBy`; every run is stored in `report_schedule_runs`. There is no separate schedule change audit table. Confirm if one is needed.
- **Assumption A29 (No Jira sub-stories, no sample data):** Slab codes, collectors, and amounts in examples are illustrative. Tests build their own data.
- **Note (Localization):** India-only, English-only. Amounts are INR `decimal(19,2)`, shown with Indian digit grouping. Dates are Asia/Kolkata business dates. The next free `ScreenProgram` seed number and the latest migration must be re-checked at implementation time (FINNOVA-70 is changing both).

## Glossary

- **Overdue Snapshot**: One header per (LOB, monthly Demand period) and one row per overdue account, built by the nightly batch.
- **Overdue Since Date**: The Demand Run Date of the oldest period in the account's unbroken chain of arrears.
- **Days Past Due (DPD)**: Report date minus Overdue Since Date.
- **Ageing Slab**: A day slab of the Current Aging Bucket Master (code, description, from day, to day, category).
- **NPA**: An account whose DPD is above the NPA threshold (default 90 days).
- **Gross NPA**: Sum of overdue amounts (Arrears) of NPA accounts (Assumption A13). **Net NPA**: Gross NPA minus provision.
- **Cheque Return Event**: A recorded return of a cheque receipt (date, reason, sequence).
- **First-time Return**: A return event with sequence 1.
- **Report Table**: The generic result of every report: title, parameter lines, typed columns, rows, optional totals row, notes. Screens and the three export formats all render it.
- **Report Schedule**: A saved report, filters, date preset, frequency, time, formats, and recipients.
- **Report Schedule Run**: One execution of a schedule occurrence, with status and reason.
- **Reports_Service**: The backend slice for reports, snapshots, cheque returns, and schedules.
- **Snapshot_Worker**: The hosted service that builds snapshots.
- **Scheduler_Worker**: The hosted service that runs due schedules.
- **Reports_UI**: The React screens in Finnova-UI.

## Requirements

### Requirement 1: Report catalogue and generic report API

**User Story:** As an analyst, I want one place to run and export all collections reports.

#### Acceptance Criteria

1. THE Reports_Service SHALL expose the catalogue: `od-status`, `od-summary`, `days-past-due`, `cheque-return-daily`, `cheque-return-dc-wise`, `npa-movement`, `rop-court-register`, each with name, description, and the filters it accepts.
2. WHEN an authorized user runs a report with filters, THE Reports_Service SHALL return a Report Table with typed columns (`text`, `integer`, `count`, `amount`, `date`), rows, an optional totals row, notes, the total row count, and a truncation flag.
3. THE preview SHALL return at most `PreviewRows` (default 1,000) rows; exports SHALL contain all rows up to `MaxReportRows`.
4. IF the report key is unknown, THEN THE Reports_Service SHALL return HTTP 404 with code `ERR-CRP-404`.
5. IF a report would exceed `MaxReportRows`, THEN THE Reports_Service SHALL return HTTP 400 with code `ERR-CRP-400` and ask the user to narrow the filters.
6. THE Reports_Service SHALL expose reference lists for the UI: active Lines of Business, active Branches, active Debt Collectors, cheque return reasons, frequencies, date presets, formats, and the DPD group-by options.
7. THE Reports_Service SHALL read dates as Asia/Kolkata business dates and SHALL reject a range where From is after To, or longer than 400 days for range reports (`cheque-return-*`, `npa-movement`, `rop-court-register`, `od-summary`).

### Requirement 2: Overdue Snapshot (nightly batch)

**User Story:** As the business, I want overdue reports to be ready by the afternoon of the day after the Demand Run Date, and to stay fast.

#### Acceptance Criteria

1. THE Snapshot_Worker SHALL poll at `SnapshotPollIntervalSeconds` (default 300), SHALL build a period's snapshot only on a business day after its Demand Run Date and not before `SnapshotStartAfterLocalTime` (default 01:00 Asia/Kolkata), SHALL do nothing when `SnapshotWorkerEnabled` is false, and SHALL use the actor `system:od-snapshot`.
2. THE snapshot builder SHALL read overdue accounts through `IOverdueAccountSource.ReadAsync(period, null, runDate + 1 day)` (Assumption A2) and the Demand row display values (account number, customer name, current due, ODI, other charges) in one grouped query, with no per-account queries.
3. THE snapshot SHALL store one row per overdue account with `OverdueSinceDate = asOf - overdueDays`, Branch, LOB, amounts, and display values; and a header with the period, the Demand source key, Run Date, as-of date, completeness flag, account count, and total overdue.
4. WHEN a snapshot with the same Demand source key exists, THE builder SHALL do nothing. WHEN the key differs, THE builder SHALL replace the header and rows of that period in one transaction.
5. THE builder SHALL write rows in batches of `SnapshotBatchSize` (default 1,000) inside one transaction.
6. WHEN an authorized user starts a manual build for an LOB (optional period), THE Reports_Service SHALL build it with the same code and return the outcome (`Created`, `Rebuilt`, `Unchanged`). IF no completed monthly Demand run exists, THEN it SHALL return HTTP 404 `ERR-CRP-404`.
7. A header SHALL be unique per (LOB, year, month).

### Requirement 3: OD Status Report

**User Story:** As an analyst, I want a contract-level overdue register.

#### Acceptance Criteria

1. THE report SHALL accept As on (default today), LOB, Branch, Debt Collector, and SHALL use for each LOB the latest snapshot with `AsOfDate <= As on`.
2. THE report SHALL list per account: account number, customer, LOB, Branch, Debt Collector, Overdue Since, DPD, ageing slab code, category, severity, current due, overdue (Arrears), ODI, other charges, total overdue, asset description, ROP filing status, TCSMP.
3. THE slab, category, and severity SHALL come from `AgingBucketResolver.Classify(lob, branch, dpd, arrears)` over the Current Aging Bucket Master.
4. THE report SHALL sort by DPD descending, then account number, and add a totals row.
5. THE report SHALL show the snapshot period and Demand Run Date per LOB in the notes, and a warning for an incomplete snapshot (Assumption A19).
6. WHILE no source is connected for asset description, ROP filing status, or TCSMP, THE columns SHALL be blank and a note SHALL say they are unavailable (Assumption A18).
7. IF no Aging Bucket configuration exists, THEN THE Reports_Service SHALL return HTTP 409 `ERR-CRP-409` with the message that aging buckets are not configured.

### Requirement 4: Consolidated OD Summary

#### Acceptance Criteria

1. THE report SHALL require From and To and SHALL include each snapshot whose Demand Run Date is inside the range (Assumption A6), for the chosen LOB or all LOBs, and optional Branch.
2. THE report SHALL show, per period and LOB, the account count and overdue amount in each Current ageing slab (two columns per slab), plus total accounts and total overdue, ageing each account as of the snapshot's as-of date.
3. THE report SHALL add a totals row only when the range holds one period.
4. WHEN the user prints (PDF export) the report, THE PDF SHALL show the same table.

### Requirement 5: Days Past Due report

#### Acceptance Criteria

1. THE report SHALL accept As on (default today), Group by (`LineOfBusiness` default, `Branch`, `DebtCollector`), and optional LOB, Branch, Debt Collector filters.
2. THE report SHALL show per group the accounts and overdue amount per Current ageing slab, total accounts, total overdue, and average DPD (whole days, rounded), with a totals row.
3. THE report SHALL use the same classification code path as R3 and the same `OverdueAgeCalculator` result stored in the snapshot, so an account's bucket here equals its bucket in debt collector assignment on the same day.
4. IF an account cannot be placed in any slab (no applicable scope), THEN THE report SHALL count it in an `Unclassified` column.

### Requirement 6: Record a cheque return

**User Story:** As a back-office user (or the bank reconciliation process), I record that a deposited cheque bounced.

#### Acceptance Criteria

1. WHEN an authorized caller posts a receipt id, return date, reason code, and optional remarks, THE Reports_Service SHALL create a `ChequeReturnEvent` and SHALL set `Receipt.IsBounced = true` in the same transaction.
2. THE Reports_Service SHALL reject a receipt that is not a cheque receipt or is cancelled (400), a return date in the future or before the receipt date (400), an unknown reason code (400), and an unknown receipt (404).
3. IF an event for the same receipt and return date exists, THEN THE Reports_Service SHALL return HTTP 409 `ERR-CRP-409`.
4. THE event SHALL store the receipt number, the account of the first receipt line, instrument number and date, drawee bank, customer, LOB, Branch, amount, reason, sequence (Assumption A10), the Debt Collector active on that date, actor, and UTC time.
5. THE Reports_Service SHALL NOT post a journal or a charge (Assumption A9).

### Requirement 7: Cheque Return reports

#### Acceptance Criteria

1. `cheque-return-daily` SHALL list the events with sequence 1 and a return date in From..To (default today), with filters LOB, Branch, Debt Collector, sorted by return date, Branch, receipt number, with a totals row (amount).
2. `cheque-return-dc-wise` SHALL list all events in From..To (first-time and repeat) sorted by Debt Collector name (unassigned last), return date, receipt number, with a Return # and First-time column, a totals row, and one note line per collector (count and amount, at most 50 lines).
3. Both reports SHALL show the reason text, not only the code.

### Requirement 8: NPA Movement Summary

#### Acceptance Criteria

1. THE report SHALL require From and To (To clamped to today) and optional LOB and Branch.
2. THE report SHALL compute Opening (end of From - 1 day) and Closing (To) NPA positions from the snapshots in effect on those dates, flag an account NPA when its DPD on that date is above `NpaThresholdDays` and its Arrears is above zero (Assumptions A12, A13), and SHALL compute the movement with the pure `NpaMovementCalculator` (Assumption A14).
3. THE report SHALL show per LOB and in total: Opening Gross NPA, Additions, Increase in Existing NPA, Recoveries (Part), Exits (Upgrade/Closure), Closing Gross NPA, Provision, Closing Net NPA.
4. FOR every row, Opening + Additions + Increase - Recoveries - Exits SHALL equal Closing Gross NPA.
5. WHILE `IProvisionAmountSource` has no source, Provision SHALL be 0 and a note SHALL say Net equals Gross (Assumption A15).
6. THE notes SHALL state the NPA threshold and the amount basis.

### Requirement 9: ROP and Commercial Court Register

#### Acceptance Criteria

1. THE report SHALL list cases from `ILegalCaseSource` filed in From..To with filters LOB and Branch, with columns: account number, customer, case number, court, filing status, filed on, Summons 1, Summons 2, transfer to Public Prosecutor, ruling, ruling date.
2. WHILE the source is the default empty one, THE report SHALL return no rows and a note SHALL say that legal case records are not maintained yet (Assumption A17).

### Requirement 10: Export and print

#### Acceptance Criteria

1. THE Reports_Service SHALL export any report as `.xlsx`, PDF, or CSV from the same Report Table.
2. THE Excel file SHALL have a bold title, parameter lines, a frozen header row, typed cells (numbers, dates), a bold totals row, and notes.
3. THE PDF SHALL be A4 landscape with title, parameter lines, a repeating header row, page numbers, the first `MaxPdfRows` (5,000) rows, and a note when it is cut.
4. THE CSV SHALL be UTF-8 with BOM, one header row, ISO dates, amounts with two decimals and a dot, RFC 4180 quoting, and no totals row.
5. THE exporters SHALL neutralize spreadsheet formula injection: text starting with `=`, `+`, `-`, `@`, tab, or carriage return gets a leading apostrophe.
6. File names SHALL be `{reportKey}-{yyyyMMdd}.{ext}`.

### Requirement 11: Report schedules

#### Acceptance Criteria

1. WHEN an authorized user creates a schedule with Name, Report, filters, Date preset, Frequency, Start date, Time (HH:mm), Formats (Excel, Pdf, Csv, at least one), Recipients (1 to 50), and Active flag, THE Reports_Service SHALL persist it and compute `NextRunUtc` (Assumption A21).
2. THE Reports_Service SHALL require Name unique (case-insensitive, trimmed, max 100), the report key to exist, valid e-mail addresses, and recipients inside `AllowedRecipientDomains` when that list is not empty.
3. IF the name exists, THEN THE Reports_Service SHALL return HTTP 409 `ERR-CRP-409`.
4. WHEN an authorized user updates a schedule, THE Reports_Service SHALL apply the same checks and recompute `NextRunUtc`.
5. THE Reports_Service SHALL support activate (recomputes `NextRunUtc` from now) and deactivate (clears it). There is no delete.
6. THE Reports_Service SHALL list schedules (paging 1 to 100) with next run, last run, and last status, and the runs of a schedule newest first.

### Requirement 12: Scheduler execution and e-mail

#### Acceptance Criteria

1. THE Scheduler_Worker SHALL poll every `SchedulerPollSeconds` (default 60), SHALL do nothing when `SchedulerEnabled` is false, and SHALL run each active schedule whose `NextRunUtc` is due (at most 20 per poll).
2. FOR each due schedule, THE runner SHALL claim the occurrence by inserting a run row with a unique key (schedule id, scheduled time). WHEN another instance already holds it, THE runner SHALL skip it without error.
3. THE runner SHALL resolve the date preset in Asia/Kolkata, build the Report Table, export each chosen format, and send one e-mail with the files to all recipients through `IReportMailer`.
4. WHEN the report reads snapshots and the latest completed Demand period older than today has no matching snapshot, THE runner SHALL wait for the next poll, for at most `MaxSnapshotWaitHours` after the due time (Assumption A23).
5. THE runner SHALL record the run as `Succeeded` with the row count, or `Failed` with a safe reason (at most 300 characters; no stack trace, no addresses), and SHALL set the schedule's last run and last status.
6. THE runner SHALL set `NextRunUtc` to the next occurrence after the later of the scheduled time and now (Assumption A21).
7. IF the attachments exceed `MaxAttachmentMegabytes` (20), THEN THE run SHALL fail with a message to choose fewer formats or narrower filters.
8. IF e-mail is not configured, THEN THE run SHALL fail with "E-mail is not configured" and the schedule SHALL stay active.
9. WHEN an authorized user starts **Run now**, THE Reports_Service SHALL execute the schedule once with trigger `Manual` and SHALL NOT change `NextRunUtc`.
10. THE mail subject SHALL be "Finnova - {schedule name} - {dd-MMM-yyyy}" with control characters removed; the body SHALL hold the report title, parameters, row count, and generation time, and no customer data.

### Requirement 13: Authorization and security

#### Acceptance Criteria

1. THE Reports_Service SHALL require an authenticated caller on every endpoint and the program access of Assumption A26.
2. THE Reports_Service SHALL take the actor from the validated JWT principal only.
3. THE workers SHALL use fixed system actors and call the application layer in-process.
4. THE SMTP password SHALL NOT be stored in a tracked configuration file or logged. Recipient addresses SHALL NOT be logged in full.
5. THE exporters SHALL apply R10.5.

### Requirement 14: Error handling

#### Acceptance Criteria

1. THE Reports_Service SHALL return RFC 7807 problem details with `code` and `correlationId`.
2. Codes: `ERR-CRP-400` validation, `ERR-CRP-404` not found, `ERR-CRP-409` conflict (duplicate schedule name, duplicate return, aging buckets not configured), `ERR-CRP-500` unexpected.

### Requirement 15: Reports UI (Finnova-UI)

#### Acceptance Criteria

1. THE Reports_UI SHALL provide a **Collections Reports** screen (route `/collections/reports`): choose a report, enter the filters that report accepts, **Run**, see the table (with totals row and notes), and **Excel**, **PDF (Print)**, **CSV** buttons.
2. THE screen SHALL validate required dates and From <= To before calling the API, and SHALL keep the user's input when the API returns an error.
3. THE screen SHALL show "Showing the first N of M rows; export for all rows" when the preview is cut.
4. THE Reports_UI SHALL provide a **Report Scheduler** screen (route `/collections/report-scheduler`): list, create and edit dialog, activate and deactivate, **Run now**, and a run history.
5. THE scheduler dialog SHALL validate name, report, start date, time, formats, and recipient e-mail addresses with the same messages as the backend.
6. THE menu group **Collections** SHALL show both screens.

### Requirement 16: Non-functional

#### Acceptance Criteria

1. THE snapshot batch SHALL handle 50,000 overdue accounts in under 5 minutes; a build over 30 minutes logs a warning.
2. EVERY report SHALL do a fixed number of set-based queries (snapshot headers, rows, names, collector map) regardless of the account count, and SHALL classify in memory with no per-account round trips.
3. THE reports SHALL give the same figures in the morning and the afternoon for the same filters and date, because snapshots are immutable until a Demand revision replaces them.

### Requirement 17: Tests

#### Acceptance Criteria

1. Backend tests SHALL cover: schedule calculator (all frequencies, month-end clamp, leap day, India time), date presets, NPA movement (examples and FsCheck identity, min 100 iterations), ageing classification with the Jira slabs, snapshot builder (create, unchanged, replace), cheque return recording (sequence, rejection cases, `IsBounced`), report builders (OD status, DPD, summary, NPA, cheque, deferred sources), exporters (CSV, XLSX, PDF, formula guard), scheduler runner (success, failure, claim race, next run), and host wiring (401, 403, 404, 400 codes).
2. Frontend Vitest tests SHALL cover the mock service, the schedule validation, the Collections Reports screen (validation, table render, export), and the Report Scheduler screen (list, run now).
