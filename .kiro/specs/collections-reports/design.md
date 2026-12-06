# Design Document: Collections Reports (FINNOVA-73)

> **Amendment (2026-12-06, product-owner decisions, see requirements.md):** six reports (the ROP and Commercial Court Register, `ILegalCaseSource` and `IOdSupplementSource` are out of scope); no SMTP, no recipients (`IReportMailer` stays as an unused port with a "not configured" default); the scheduler stores generated files in `report_schedule_run_files` and exposes a download endpoint instead of mailing. Where the text below mentions the register, the supplement columns, SMTP or recipients, this note wins.

## Overview

Seven reports and a scheduler share one pipeline:

```mermaid
flowchart LR
  D[Monthly Demand run completed] --> W1[Snapshot_Worker<br/>day D+1, from 01:00 IST]
  M[POST /snapshots/build] --> B
  W1 --> B[OdSnapshotBuilder]
  SRC[IOverdueAccountSource<br/>OverdueAgeCalculator] --> B
  B --> T[(collections_od_snapshots<br/>collections_od_snapshot_rows)]
  T --> R[Report definitions x7]
  AG[AgingBucketResolver<br/>Aging Bucket Master] --> R
  CR[(cheque_return_events)] --> R
  PORTS[Ports: legal cases, supplement, provision] --> R
  R --> TBL[ReportTable]
  TBL --> API[GET /reports/key<br/>GET /reports/key/export]
  TBL --> EXP[Exporters: xlsx, pdf, csv]
  W2[Scheduler_Worker<br/>poll 60 s] --> RUN[ReportScheduleRunner]
  RUN --> R
  EXP --> RUN
  RUN --> MAIL[IReportMailer SMTP]
```

Every report returns the same `ReportTable` (typed columns, rows, totals, notes). One set of exporters and one UI table component serve all seven reports and the scheduler, so a new report is one class.

## Reused vs New

| Reused | New |
|---|---|
| `IOverdueAccountSource`, `OverdueAgeCalculator`, `DemandPeriodRef` (assignment spec) | `OdSnapshot`, `OdSnapshotRow` tables and `OdSnapshotBuilder`, `OdSnapshotWorker` |
| `AgingBucketResolver`, `IAgingBucketRepository.GetAllCurrentAsync` | `OdReportData` (load, classify), `OdMatrix` (slab columns) |
| `debt_collector_assignments`, `DebtCollectorMaster` (read only) | `ChequeReturnEvent` + record command (also sets `Receipt.IsBounced`) |
| `Receipt`, `ReceiptLine`, `ReceiptChequeDetail` | 7 `IReportDefinition` classes, `ReportGenerator` |
| `IClock`, `BackgroundService` pattern of the assignment worker | `ReportSchedule`, `ReportScheduleRun`, `ReportScheduleRunner`, `ReportSchedulerWorker` |
| QuestPDF (already referenced) | `XlsxReportExporter` (ClosedXML), `PdfReportExporter`, `CsvReportExporter` |
| ProgramAccess policies, middleware arms, gateway alias, UI service pattern | `IReportMailer` + `SmtpReportMailer`; ports `IOdSupplementSource`, `ILegalCaseSource`, `IProvisionAmountSource` |
| `ReferenceOption`, `CollectorOption`, `PaginatedResponse` | Controller, handlers, 2 UI screens, UI service |

No change to Demand Processing, Receipt Processing (beyond writing the existing `IsBounced` flag), the Aging Bucket Master, or debt collector assignment.

## Report data sources (decision per report)

| Report | Data source | Status |
|---|---|---|
| OD Status (`od-status`) | Overdue Snapshot + Aging Bucket Master + active assignments | Existing data, new snapshot table |
| Consolidated OD Summary (`od-summary`) | Same | Existing data, new snapshot table |
| Days Past Due (`days-past-due`) | Same | Existing data, new snapshot table |
| Asset description, ROP filing status, TCSMP columns | `IOdSupplementSource` | **Deferred**: blank until a source exists (Assumption A18) |
| Cheque Return Daily and DC Wise | `ChequeReturnEvent` | **New entity** (Assumptions A9 to A11) |
| NPA Movement (`npa-movement`) | Snapshots, threshold 90 days; provision from `IProvisionAmountSource` | Existing data; provision **deferred** (A15) |
| ROP and Commercial Court Register | `ILegalCaseSource` | **Deferred**: empty register (A17) |
| Scheduler | `ReportSchedule`, `ReportScheduleRun` | **New entities** |

## Requirements Coverage

| Requirement | Where |
|---|---|
| R1 catalogue, generic API | `IReportDefinition`, `ReportGenerator`, `GetReportCatalogQuery`, `GetReportQuery`, `ExportReportQuery`, `GetReportReferencesQuery`, controller |
| R2 snapshot | `OdSnapshotBuilder`, `OdSnapshotWorker`, `BuildSnapshotCommand`, `ReplaceSnapshotAsync` |
| R3 OD Status | `OdStatusReport` |
| R4 Summary | `OdSummaryReport` |
| R5 DPD | `DaysPastDueReport` |
| R6 record return | `RecordChequeReturnCommand` handler, `ChequeReturnReasons` |
| R7 cheque reports | `ChequeReturnDailyReport`, `ChequeReturnDcWiseReport` |
| R8 NPA | `NpaMovementReport`, `NpaMovementCalculator` |
| R9 court register | `RopCourtRegisterReport`, `ILegalCaseSource` |
| R10 export | `XlsxReportExporter`, `PdfReportExporter`, `CsvReportExporter`, `ReportExportService`, `ReportText` |
| R11 schedules | `Create/Update/SetActive` schedule commands, `ReportScheduleRequestValidator`, `ReportScheduleCalculator` |
| R12 execution | `ReportScheduleRunner`, `ReportSchedulerWorker`, `IReportMailer`, `SmtpReportMailer` |
| R13 security | policies, actor from JWT, `ReportText.Safe`, allow-list, no secrets in tracked files |
| R14 errors | `CollectionsReport*Exception`, middleware arms `ERR-CRP-*` |
| R15 UI | `CollectionsReports.tsx`, `ReportScheduler.tsx`, service layer |
| R16 non-functional | set-based reads, in-memory classification, batch writes |
| R17 tests | unit, property, handler (EF InMemory), integration, Vitest |

## Data Model

```
collections_od_snapshots                       (one header per LOB + monthly Demand period)
  Id PK, LineOfBusinessId, PeriodYear, PeriodMonth, DemandSourceKey nvarchar(64), RunDate date, AsOfDate date,
  IsComplete bit, AccountCount int, TotalOverdue decimal(19,2), BuiltAtUtc, BuiltBy nvarchar(100)
  UNIQUE (LineOfBusinessId, PeriodYear, PeriodMonth)      INDEX (LineOfBusinessId, AsOfDate)

collections_od_snapshot_rows                   (one row per overdue account)
  Id PK, SnapshotId FK (cascade), AccountId, CustomerId, BranchId, LineOfBusinessId,
  AccountNumber nvarchar(200), CustomerName nvarchar(200), OverdueSinceDate date,
  CurrentDue, OverdueAmount, Odi, OtherCharges decimal(19,2)
  INDEX (SnapshotId, BranchId)   INDEX (AccountId)

cheque_return_events
  Id PK, ReceiptId FK (restrict), ReceiptDocNo nvarchar(100), AccountId, AccountNumber nvarchar(100), CustomerId, CustomerCode nvarchar(20),
  CustomerName nvarchar(300), LineOfBusinessId, BranchId, InstrumentNo nvarchar(20), InstrumentDate date,
  DraweeBankId, DraweeBankName nvarchar(200), Amount decimal(19,2), ReturnDate date, ReasonCode nvarchar(30),
  Remarks nvarchar(300) null, ReturnSequence int, DebtCollectorId null, RecordedBy nvarchar(100), RecordedAtUtc
  UNIQUE (ReceiptId, ReturnDate)   INDEX (ReturnDate, LineOfBusinessId, BranchId)   INDEX (AccountId, InstrumentNo, DraweeBankId)

report_schedules
  Id PK, Name nvarchar(100) UNIQUE, ReportKey nvarchar(40), FiltersJson nvarchar(1000), DatePreset, Frequency (strings),
  StartDate date, TimeOfDay time, Formats int (flags), Recipients nvarchar(2000) (';' separated), IsActive,
  NextRunUtc null, LastRunUtc null, LastStatus null, CreatedAtUtc, UpdatedAtUtc, CreatedBy, UpdatedBy
  INDEX (IsActive, NextRunUtc)

report_schedule_runs
  Id PK, ScheduleId FK (restrict), ScheduledForUtc, Trigger, Status (strings), StartedAtUtc, CompletedAtUtc null,
  RowCount int, Formats nvarchar(40), RecipientCount int, FailureReason nvarchar(300) null, Actor nvarchar(100)
  UNIQUE (ScheduleId, ScheduledForUtc)   INDEX (ScheduleId, StartedAtUtc)
```

Why this snapshot shape: Overdue days change every day but are a function of one date. Storing `OverdueSinceDate` means one write per Demand period, not per day, and any report date gets exact days and exact NPA flips.

## Snapshot build

1. Worker (every 300 s): for each LOB's latest completed monthly period (`ListLatestCompletedPerLobAsync`) with `RunDate < today` and local time at least 01:00, call `OdSnapshotBuilder.BuildAsync`.
2. Builder: skip when a header exists with the same `SourceKey`. Else `ReadAsync(period, null, RunDate + 1)`, `ReadDemandExtrasAsync(revisionIds)` (one grouped query), build rows, `ReplaceSnapshotAsync` (one transaction: delete old rows and header with `ExecuteDeleteAsync` on SQL Server, insert header, insert rows in batches of 1,000).
3. `OverdueSinceDate = asOf - OverdueDays`. Because `asOf = RunDate + 1`, every overdue account has at least 1 day, so the value is exact (no clamp).

Shortcut: rows are inserted with EF batches (about 50,000 rows in tens of seconds). When volume grows past about 500,000 accounts, switch to `SqlBulkCopy`.

## Report pipeline (OdReportData)

1. `LoadAgingAsync`: `GetAllCurrentAsync` gives configs. `AgingBucketResolver.From(configs)`. Empty means ERR-CRP-409. The slab list for columns is the union of day slabs across scopes, one per code (lowest `FromDay`), ordered by `FromDay`, then code.
2. `LoadAsync(asOn, filters)`: `GetSnapshotsInEffectAsync(asOn, lob)` (latest header per LOB with `AsOfDate <= asOn`), `ReadRowsAsync(snapshotIds, branch)`, active collector map. Rows are classified: `days = max(0, asOn - OverdueSince)`, `resolver.Classify(lob, branch, days, arrears)`. The collector filter is applied after the join to the collector map. More than `MaxReportRows` rows throws a validation error.
3. Report definitions turn classified rows into a `ReportTable`.

Four queries per report whatever the account count (headers, rows, names, collector map). Memory for 200,000 rows is about 60 MB; this is the cap.

## Contracts

- `ReportFilters(From, To, AsOn, LineOfBusinessId, BranchId, DebtCollectorId, GroupBy)`.
- `ReportTable(ReportKey, Title, Parameters, Columns, Rows, Totals, Notes, TotalRows, Truncated)`; row cells are `object?` (string, int, decimal, DateOnly, null). Column types: `text`, `integer`, `count` (summed in totals), `amount` (summed), `date`.
- Schedule, run, cheque return, and snapshot contracts: see `CollectionsReportContracts.cs` in the tasks file. Enums travel as strings; formats as a string list (`Excel`, `Pdf`, `Csv`).

## API

Route prefix `api/collections-reports`, gateway alias `/api/ua/api/collections-reports/**`.

| Method | Path | Policy |
|---|---|---|
| GET | `/references`, `/catalog` | report Query |
| GET | `/reports/{key}` (query: from, to, asOn, lineOfBusinessId, branchId, debtCollectorId, groupBy) | report Query |
| GET | `/reports/{key}/export?format=xlsx|pdf|csv` (same filters) | report Query |
| POST | `/cheque-returns` | cheque return Add |
| POST | `/snapshots/build` | schedule Add |
| GET | `/schedules`, `/schedules/{id}`, `/schedules/{id}/runs` | schedule Query |
| POST | `/schedules` | schedule Add |
| PUT | `/schedules/{id}`; POST `/schedules/{id}/activate`, `/deactivate`, `/run-now` | schedule Modify |

## Scheduler

`ReportScheduleCalculator.NextRunUtc(frequency, startDate, timeOfDay, afterUtc)` finds the smallest k with `Occurrence(k)` at the given Asia/Kolkata time after `afterUtc`. `Occurrence(k)` adds `k x step` days or months to the start date from the original start date each time, so month-end clamping never drifts (31 Jan, 28 Feb, 31 Mar).

`ReportScheduleRunner.ExecuteAsync`:
1. Insert a run row (unique on schedule and scheduled time). A lost race returns without work.
2. Resolve the preset, build the table, export each format, check the size, send one mail.
3. Save status. Scheduler trigger moves `NextRunUtc` to the next occurrence after `max(scheduled, now)`.

`ReportSchedulerWorker` polls, takes up to 20 due schedules, and skips a snapshot-based report while snapshots are missing (up to `MaxSnapshotWaitHours`).

## Error Handling

| Case | HTTP | Code |
|---|---|---|
| Validation (FluentValidation, bad dates, unknown reason, bad e-mail, too many rows) | 400 | ERR-CRP-400 |
| Unknown report, receipt, schedule, or Demand period | 404 | ERR-CRP-404 |
| Duplicate schedule name, duplicate return, aging buckets not configured | 409 | ERR-CRP-409 |
| Unexpected | 500 | ERR-CRP-500 |

Run failures of the scheduler are not HTTP errors; they are stored in `report_schedule_runs.FailureReason` (safe text).

## Security

JWT required, ProgramAccess policies, actor from the principal. The three exporters neutralize formula injection. SMTP password only from environment or user secrets. `AllowedRecipientDomains` stops mailing data to outside domains. Mail bodies carry no customer data. The worker uses the fixed actors `system:od-snapshot` and `system:report-scheduler`. Reports contain customer names and account numbers (Assumption A27).

## Design Decisions

1. **One generic `ReportTable`, not seven response types.** Exports, the scheduler, and the UI table are written once. Cost: cell values are loosely typed (`object?`); column types guide the renderers.
2. **Snapshot of the overdue-since date, not of daily days.** One write per Demand period, exact for any date. Cost: a report for a past date uses today's Aging Bucket Master and today's collector (Assumptions A5, A8).
3. **Classify in memory with `AgingBucketResolver`, not in SQL.** The resolver picks a scope per LOB and Branch and is the same code assignment uses, so buckets cannot disagree. Cost: rows are loaded (cap 200,000).
4. **Cheque return as an event with a recording command.** The `IsBounced` flag has no date, reason, or sequence, so first-time and DC-wise reports are impossible from it. The command also sets the flag so the DC Diary and Challan Processing see the return.
5. **Defer what has no data.** ROP cases, TCSMP, asset link, and provision are not invented. Each is a port with an empty default, so the screens, exports, and schedules work now and fill in when a source arrives.
6. **BCL SMTP, not MailKit.** No new dependency to patch, and the port allows replacement. Cost: `SmtpClient` has fewer features (no OAuth).
7. **Workers in `SystemAdminService`, claim by unique key.** Same pattern as the assignment worker; two instances cannot send one occurrence twice.
8. **No catch-up of missed schedules.** A mail storm after downtime is worse than one late mail.

## Additional Changes Needed (not in this spec)

- Aging Bucket Master: publish the Jira slabs (0-30, 31-60, 61-90, 91-180, 181-365, 366-99999) if the business wants exactly those columns.
- A data-entry or bank reconciliation screen that calls `POST /cheque-returns`, and the journal for the return charge.
- Implement FINNOVA-15 (provision master) and a `IProvisionAmountSource` adapter; a Legal Case Management story for `ILegalCaseSource`; a definition of TCSMP; an account-to-asset link.
- Role Center mapping of the three new programs for non-admin users; SMTP relay settings per environment.

## Implementation-Ordered Task List

1. Enums, pure helpers (keys, schedule calculator, date presets, NPA calculator, return reasons)
2. Entities, contracts, exceptions
3. EF configurations, DbContext sets, program seeds, migration
4. Repository interfaces, implementations, DI
5. Service: options, ports, matrix and data loader
6. Report definitions (7), generator
7. Exporters (CSV, XLSX with the ClosedXML package, PDF), mailer
8. Snapshot builder and worker
9. Cheque return command, report and snapshot queries and commands
10. Schedule validator, commands, queries, runner, worker
11. Authorization, controller, middleware, gateway, options, hosts
12. Backend tests
13. Frontend model, service interface, real, mock, toggle, barrel
14. Frontend utils, pages, routes, menu
15. Frontend tests
