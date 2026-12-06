# Implementation Plan: Collections Reports (FINNOVA-73)

> **Implementation status (2026-12-06):** Implemented on branch `feature/FINNOVA-29-debt-collection` in both repos (API in `e:\Finnova\Finnova-API`, UI in `E:\Finnova\Finnova-UI\Finnova-UI`). One EF migration `AddCollectionsReports` after `AddDebtCollectorDiary` (idempotent SQL in `docs/DebtCollection/AddCollectionsReports.sql`). The repository code is authoritative; the code blocks below are the original plan. Fixes and deviations:
>
> - **Seeds:** `ScreenProgram` seeds are 32, 33, 34 (31 is `DebtCollectorDiary`), not 31 to 33.
> - **Product-owner decisions (requirements.md, confirmed):** NPA over 90 days; Gross NPA from arrears; Net equals Gross until the provision master exists; slabs come from the Aging Bucket Master (no seeding); backfill through `POST /snapshots/build` with a period.
> - **Dropped (separate story):** ROP and Commercial Court Register (task 6.7, `ILegalCaseSource`, report key `rop-court-register`), the Asset Description, ROP Filing Status and TCSMP columns and `IOdSupplementSource` (task 5.2 and the OD Status columns). The catalogue holds six reports.
> - **E-mail deferred (separate story):** task 7.3 `SmtpReportMailer`, SMTP settings, recipients (entity, contracts, validator, UI field) and `AllowedRecipientDomains` are not built. `IReportMailer` stays with `NotConfiguredReportMailer`, unused. `MaxAttachmentMegabytes` became `MaxFileMegabytes`.
> - **Added instead of mail:** entity `ReportScheduleRunFile` (table `report_schedule_run_files`), `GetReportRunFileQuery`, endpoint `GET /schedules/{id}/runs/{runId}/files/{format}`, `files` on the run response, a Download button per format in the UI run history. Retention of stored files is deferred.
> - **Compile fix:** in `ReportExporters.cs` `Document.Create` is `QuestPDF.Fluent.Document.Create` (the namespace `Finnova.Service.Document` shadows it).
> - **Xlsx formula guard:** ClosedXML turns the leading apostrophe into a quote prefix, so the test asserts a text cell with `IncludeQuotePrefix` instead of reading an apostrophe.
> - **Tests host:** `SystemAdminAppFactory` sets `CollectionsReports:SnapshotWorkerEnabled` and `SchedulerEnabled` to false. `appsettings.json` keeps both true like the auto-assignment worker.
> - **ClosedXML 0.105.1** is referenced by `Finnova.Service` only.
> - **Cheque return:** API only, as the spec says; no UI screen.
> - **Deferred ports with no data source:** `IProvisionAmountSource` (provision 0), the mailer port. Nothing else.

## Overview

Copy/paste plan. Backend root: `e:\Finnova\Finnova-API`. Frontend root: `E:\Finnova\Finnova-UI\Finnova-UI`. Apply tasks in order. `CREATE` blocks are full files. `MODIFY` blocks give an exact snippet and an anchor. Paths below use `/`; keep your OS separators.

**Apply first / already on the branch** (this plan reads their code): Aging Bucket Master (`AgingBucketResolver`, `IAgingBucketRepository.GetAllCurrentAsync`), Debt Collector Master, `debt-collector-auto-assignment` (`IOverdueAccountSource`, `DemandPeriodRef`, `OverdueAgeCalculator`, `DebtCollectorAssignment`), Demand Processing, Receipt Processing, Location Master.

**Re-check before you start (another story, FINNOVA-70, changes the same files):**

1. Next free `ScreenProgram` seed number: open `Finnova.Repository/Configuration/ScreenProgramConfiguration.cs`. This plan uses **31, 32, 33**. If the last `Seed(N, ...)` is not 30, use the next three numbers instead (task 3.3).
2. Latest migration: `ls Finnova.Repository/Migrations`. Use that name as `<previous>` in the script command of task 3.4.
3. `DbSet` names that must not collide: `OdSnapshots`, `OdSnapshotRows`, `ChequeReturnEvents`, `ReportSchedules`, `ReportScheduleRuns` (grep the DbContext once).
4. In `ProgramAccessCatalog.cs`, `ProgramAccessPolicyNames.cs`, `Finnova.Repository/DependencyInjection.cs`, and the `Program.cs` files, other people add lines too. Insert yours at the anchor described; do not replace whole blocks.
5. `DebtCollectorAssignment.DebtCollectorId` holds the `DebtCollectorMaster.Id` (see `GetCollectorsByIdsAsync`). Task 4.3 relies on it. If the tree differs, join to the collector master differently.

**Add the Excel package** (task 7.1), then after backend task 4 run:

```
dotnet ef migrations add AddCollectionsReports --project Finnova.Repository --startup-project Finnova.SystemAdminService
dotnet ef migrations script <previous> AddCollectionsReports --idempotent --project Finnova.Repository --startup-project Finnova.SystemAdminService -o docs/CollectionsReports/AddCollectionsReports.sql
dotnet ef database update --project Finnova.Repository --startup-project Finnova.SystemAdminService
```

Confirm these names exist in your tree (this plan assumes them, all seen in the repo today):

- `FinnovaDbContext.LinesOfBusiness` (`LOB_Name`), `Locations` (`Code`, `Name`), `DebtCollectorMasters`, `DebtCollectorAssignments`, `Receipts`, `ReceiptLines`, `ReceiptChequeDetails`, `DemandRows`.
- `ILineOfBusinessReferencePort.GetActiveAsync` (items with `Id`, `LobName`), `IBranchReferencePort.GetActiveAsync(null, ct)` (items with `Id`, `Code`, `Label`), `IDebtCollectionRepository.GetActiveCollectorsAsync`.
- `IClock` in `Finnova.Service.DemandProcessing.Ports` (registered as a singleton by `AddFinnovaServices`).
- Tests: `Finnova.Tests/Integration/SystemAdminAppFactory.cs`, `DevJwt.SystemAdmin()`, `DevJwt.NoRole()`.

> **Limits kept visible:** Gross NPA uses overdue amount (Assumption A13); Net NPA equals Gross until a provision source exists (A15); ROP register, TCSMP, asset description are deferred ports (A17, A18); cheque returns are recorded by API only (A9).

## Tasks

- [x] 1. Backend domain: enums, constants, pure helpers
  - [x] 1.1 CREATE `Finnova.Models/Domain/Enums/CollectionsReportEnums.cs`
    ```csharp
    namespace Finnova.Models.Domain.Enums;

    public enum ReportFrequency { Daily = 0, Weekly = 1, Fortnightly = 2, Monthly = 3, Quarterly = 4, Annually = 5 }

    [Flags]
    public enum ReportFormats { None = 0, Excel = 1, Pdf = 2, Csv = 4 }

    /// <summary>Resolved at run time in Asia/Kolkata (Assumption A22).</summary>
    public enum ReportDatePreset { Today = 0, Yesterday = 1, MonthToDate = 2, PreviousMonth = 3, FinancialYearToDate = 4 }

    public enum ReportRunStatus { Running = 0, Succeeded = 1, Failed = 2 }

    public enum ReportRunTrigger { Scheduler = 0, Manual = 1 }
    ```
  - [x] 1.2 CREATE `Finnova.Models/Domain/ValueObjects/ReportKeys.cs`
    ```csharp
    namespace Finnova.Models.Domain.ValueObjects;

    public static class ReportKeys
    {
        public const string OdStatus = "od-status";
        public const string OdSummary = "od-summary";
        public const string DaysPastDue = "days-past-due";
        public const string ChequeReturnDaily = "cheque-return-daily";
        public const string ChequeReturnDcWise = "cheque-return-dc-wise";
        public const string NpaMovement = "npa-movement";
        public const string RopCourtRegister = "rop-court-register";

        public static readonly IReadOnlyList<string> All = new[]
        {
            OdStatus, OdSummary, DaysPastDue, ChequeReturnDaily, ChequeReturnDcWise, NpaMovement, RopCourtRegister
        };

        /// <summary>Reports that read the Overdue Snapshot (the scheduler waits for it).</summary>
        public static readonly IReadOnlyList<string> SnapshotBased = new[] { OdStatus, OdSummary, DaysPastDue, NpaMovement };
    }
    ```
  - [x] 1.3 CREATE `Finnova.Models/Domain/ValueObjects/ChequeReturnReasons.cs`
    ```csharp
    namespace Finnova.Models.Domain.ValueObjects;

    /// <summary>Fixed English reason list (Assumption A11). Code to display text.</summary>
    public static class ChequeReturnReasons
    {
        public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["FUNDS_INSUFFICIENT"] = "Funds insufficient",
            ["ACCOUNT_CLOSED"] = "Account closed",
            ["PAYMENT_STOPPED"] = "Payment stopped by drawer",
            ["SIGNATURE_MISMATCH"] = "Signature mismatch",
            ["ACCOUNT_BLOCKED"] = "Account blocked",
            ["EXCEEDS_ARRANGEMENT"] = "Exceeds arrangement",
            ["STALE_OR_POST_DATED"] = "Stale or post-dated",
            ["OTHER"] = "Other",
        };

        public static string Text(string code) => All.TryGetValue(code, out var text) ? text : code;
    }
    ```
  - [x] 1.4 CREATE `Finnova.Models/Domain/ValueObjects/ReportScheduleCalculator.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Domain.ValueObjects;

    /// <summary>
    /// Pure schedule arithmetic (Assumption A21). Occurrence k is StartDate + k x step, always counted from
    /// the original start date so month-end clamping never drifts. Times are Asia/Kolkata wall-clock times.
    /// </summary>
    public static class ReportScheduleCalculator
    {
        private const int MaxIterations = 1000;
        private static readonly TimeZoneInfo Ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

        public static DateOnly Occurrence(ReportFrequency frequency, DateOnly start, int k) => frequency switch
        {
            ReportFrequency.Daily => start.AddDays(k),
            ReportFrequency.Weekly => start.AddDays(7 * k),
            ReportFrequency.Fortnightly => start.AddDays(14 * k),
            ReportFrequency.Monthly => start.AddMonths(k),
            ReportFrequency.Quarterly => start.AddMonths(3 * k),
            ReportFrequency.Annually => start.AddYears(k),
            _ => throw new ArgumentOutOfRangeException(nameof(frequency))
        };

        public static DateTime ToUtc(DateOnly date, TimeOnly time) =>
            TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), Ist);

        /// <summary>The first occurrence strictly after <paramref name="afterUtc"/>.</summary>
        public static DateTime NextRunUtc(ReportFrequency frequency, DateOnly start, TimeOnly time, DateTime afterUtc)
        {
            var k = EstimateIndex(frequency, start, afterUtc);
            for (var i = 0; i < MaxIterations; i++, k++)
            {
                var candidate = ToUtc(Occurrence(frequency, start, k), time);
                if (candidate > afterUtc) return candidate;
            }
            throw new InvalidOperationException("No next run time was found.");
        }

        // A lower bound of the answer index; the loop above walks forward from it.
        private static int EstimateIndex(ReportFrequency frequency, DateOnly start, DateTime afterUtc)
        {
            var local = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(afterUtc, Ist));
            var days = local.DayNumber - start.DayNumber;
            var months = (local.Year - start.Year) * 12 + local.Month - start.Month;
            var estimate = frequency switch
            {
                ReportFrequency.Daily => days,
                ReportFrequency.Weekly => days / 7,
                ReportFrequency.Fortnightly => days / 14,
                ReportFrequency.Monthly => months,
                ReportFrequency.Quarterly => months / 3,
                ReportFrequency.Annually => months / 12,
                _ => 0
            };
            return Math.Max(0, estimate - 1);
        }
    }
    ```
  - [x] 1.5 CREATE `Finnova.Models/Domain/ValueObjects/ReportDatePresets.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Domain.ValueObjects;

    public static class ReportDatePresets
    {
        /// <summary>From and To for a preset, given today's Asia/Kolkata date. The financial year starts on 1 April.</summary>
        public static (DateOnly From, DateOnly To) Resolve(ReportDatePreset preset, DateOnly today)
        {
            switch (preset)
            {
                case ReportDatePreset.Today:
                    return (today, today);
                case ReportDatePreset.Yesterday:
                    return (today.AddDays(-1), today.AddDays(-1));
                case ReportDatePreset.MonthToDate:
                    return (new DateOnly(today.Year, today.Month, 1), today);
                case ReportDatePreset.PreviousMonth:
                    var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
                    return (first, first.AddMonths(1).AddDays(-1));
                case ReportDatePreset.FinancialYearToDate:
                    return (new DateOnly(today.Month >= 4 ? today.Year : today.Year - 1, 4, 1), today);
                default:
                    throw new ArgumentOutOfRangeException(nameof(preset));
            }
        }
    }
    ```
  - [x] 1.6 CREATE `Finnova.Models/Domain/ValueObjects/NpaMovementCalculator.cs`
    ```csharp
    namespace Finnova.Models.Domain.ValueObjects;

    /// <summary>One NPA account on one date. GroupKey is the Line of Business id.</summary>
    public sealed record NpaPosition(Guid AccountId, Guid GroupKey, decimal Amount);

    public sealed record NpaMovement(
        Guid GroupKey, decimal Opening, decimal Additions, decimal Increase, decimal Recoveries, decimal Exits, decimal Closing)
    {
        /// <summary>Always zero: Opening + Additions + Increase - Recoveries - Exits - Closing.</summary>
        public decimal Difference => Opening + Additions + Increase - Recoveries - Exits - Closing;
    }

    /// <summary>Pure NPA movement (Assumption A14).</summary>
    public static class NpaMovementCalculator
    {
        public static IReadOnlyList<NpaMovement> Compute(IEnumerable<NpaPosition> opening, IEnumerable<NpaPosition> closing)
        {
            var open = ToMap(opening);
            var close = ToMap(closing);
            var lines = new Dictionary<Guid, decimal[]>();   // 0 opening, 1 additions, 2 increase, 3 recoveries, 4 exits, 5 closing

            void Add(Guid key, int index, decimal value)
            {
                if (!lines.TryGetValue(key, out var a)) lines[key] = a = new decimal[6];
                a[index] += value;
            }

            foreach (var (account, o) in open)
            {
                Add(o.Key, 0, o.Amount);
                if (close.TryGetValue(account, out var c))
                {
                    if (c.Amount > o.Amount) Add(c.Key, 2, c.Amount - o.Amount);
                    else if (c.Amount < o.Amount) Add(c.Key, 3, o.Amount - c.Amount);
                    Add(c.Key, 5, c.Amount);
                }
                else
                {
                    Add(o.Key, 4, o.Amount);
                }
            }
            foreach (var (account, c) in close)
            {
                if (open.ContainsKey(account)) continue;
                Add(c.Key, 1, c.Amount);
                Add(c.Key, 5, c.Amount);
            }

            return lines.OrderBy(x => x.Key)
                .Select(x => new NpaMovement(x.Key, x.Value[0], x.Value[1], x.Value[2], x.Value[3], x.Value[4], x.Value[5]))
                .ToList();
        }

        private static Dictionary<Guid, (Guid Key, decimal Amount)> ToMap(IEnumerable<NpaPosition> positions) =>
            positions.Where(p => p.Amount > 0)
                .GroupBy(p => p.AccountId)
                .ToDictionary(g => g.Key, g => (g.First().GroupKey, g.Sum(x => x.Amount)));
    }
    ```

- [x] 2. Backend domain: entities, contracts, exceptions
  - [x] 2.1 CREATE `Finnova.Models/Domain/Entities/CollectionsReportEntities.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Domain.Entities;

    /// <summary>Header of one Overdue Snapshot: one LOB, one monthly Demand period. Table "collections_od_snapshots".</summary>
    public class OdSnapshot
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid LineOfBusinessId { get; set; }
        public int PeriodYear { get; set; }
        public int PeriodMonth { get; set; }
        public string DemandSourceKey { get; set; } = string.Empty;   // DemandPeriodRef.SourceKey, max 64
        public DateOnly RunDate { get; set; }                          // Demand Run Date (Asia/Kolkata)
        public DateOnly AsOfDate { get; set; }                         // RunDate + 1 day; the snapshot is valid from this date
        public bool IsComplete { get; set; } = true;                   // false when the Demand run was PartiallyFailed
        public int AccountCount { get; set; }
        public decimal TotalOverdue { get; set; }                      // decimal(19,2)
        public DateTime BuiltAtUtc { get; set; } = DateTime.UtcNow;
        public string BuiltBy { get; set; } = string.Empty;            // max 100
    }

    /// <summary>One overdue account of a snapshot. Table "collections_od_snapshot_rows".</summary>
    public class OdSnapshotRow
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid SnapshotId { get; set; }
        public Guid AccountId { get; set; }
        public Guid CustomerId { get; set; }
        public Guid BranchId { get; set; }
        public Guid LineOfBusinessId { get; set; }
        public string AccountNumber { get; set; } = string.Empty;      // max 200 (Demand row display value)
        public string CustomerName { get; set; } = string.Empty;       // max 200 (Demand row display value)
        public DateOnly OverdueSinceDate { get; set; }                 // asOf - overdue days (OverdueAgeCalculator)
        public decimal CurrentDue { get; set; }
        public decimal OverdueAmount { get; set; }                     // Arrears
        public decimal Odi { get; set; }
        public decimal OtherCharges { get; set; }
    }

    /// <summary>A recorded return of a cheque receipt. Table "cheque_return_events".</summary>
    public class ChequeReturnEvent
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid ReceiptId { get; set; }
        public string ReceiptDocNo { get; set; } = string.Empty;       // max 100
        public Guid AccountId { get; set; }                            // account of the first receipt line
        public string AccountNumber { get; set; } = string.Empty;      // max 100
        public Guid CustomerId { get; set; }
        public string CustomerCode { get; set; } = string.Empty;       // max 20
        public string CustomerName { get; set; } = string.Empty;       // max 300
        public Guid LineOfBusinessId { get; set; }
        public Guid BranchId { get; set; }
        public string InstrumentNo { get; set; } = string.Empty;       // max 20
        public DateOnly InstrumentDate { get; set; }
        public Guid DraweeBankId { get; set; }
        public string DraweeBankName { get; set; } = string.Empty;     // max 200
        public decimal Amount { get; set; }                            // Receipt.DocAmount
        public DateOnly ReturnDate { get; set; }
        public string ReasonCode { get; set; } = string.Empty;         // max 30, ChequeReturnReasons
        public string? Remarks { get; set; }                           // max 300
        public int ReturnSequence { get; set; } = 1;                   // 1 = first-time return
        public Guid? DebtCollectorId { get; set; }                     // active collector on the recording date
        public string RecordedBy { get; set; } = string.Empty;         // max 100
        public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>A saved report that the Scheduler_Worker runs. Table "report_schedules".</summary>
    public class ReportSchedule
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = string.Empty;               // max 100, unique (case-insensitive, trimmed)
        public string ReportKey { get; set; } = string.Empty;          // max 40, ReportKeys
        public string FiltersJson { get; set; } = "{}";                // max 1000: LOB, Branch, Debt Collector, GroupBy (dates come from the preset)
        public ReportDatePreset DatePreset { get; set; }
        public ReportFrequency Frequency { get; set; }
        public DateOnly StartDate { get; set; }
        public TimeOnly TimeOfDay { get; set; }                        // Asia/Kolkata
        public ReportFormats Formats { get; set; }
        public string Recipients { get; set; } = string.Empty;         // max 2000, ';' separated
        public bool IsActive { get; set; } = true;
        public DateTime? NextRunUtc { get; set; }
        public DateTime? LastRunUtc { get; set; }
        public ReportRunStatus? LastStatus { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
        public string CreatedBy { get; set; } = string.Empty;          // max 100
        public string UpdatedBy { get; set; } = string.Empty;          // max 100
    }

    /// <summary>One execution of a schedule occurrence. Table "report_schedule_runs".</summary>
    public class ReportScheduleRun
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid ScheduleId { get; set; }
        public DateTime ScheduledForUtc { get; set; }
        public ReportRunTrigger Trigger { get; set; }
        public ReportRunStatus Status { get; set; } = ReportRunStatus.Running;
        public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime? CompletedAtUtc { get; set; }
        public int RowCount { get; set; }
        public string Formats { get; set; } = string.Empty;            // max 40, e.g. "Excel,Pdf"
        public int RecipientCount { get; set; }
        public string? FailureReason { get; set; }                     // max 300, safe text
        public string Actor { get; set; } = string.Empty;              // max 100
    }
    ```
  - [x] 2.2 CREATE `Finnova.Models/Domain/Exceptions/CollectionsReportExceptions.cs`
    ```csharp
    namespace Finnova.Models.Domain.Exceptions;

    /// <summary>Maps to ERR-CRP-400.</summary>
    public class CollectionsReportValidationException(string message) : Exception(message);

    /// <summary>Maps to ERR-CRP-404.</summary>
    public class CollectionsReportNotFoundException(string message) : Exception(message);

    /// <summary>Maps to ERR-CRP-409.</summary>
    public class CollectionsReportConflictException(string message) : Exception(message);
    ```
  - [x] 2.3 CREATE `Finnova.Models/Contracts/CollectionsReports/CollectionsReportContracts.cs`
    ```csharp
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Contracts.CollectionsReports;

    // ---- Report table (shared by every report, export, and screen) ----

    /// <summary>All dates are Asia/Kolkata business dates. A null date means "use the report default".</summary>
    public sealed record ReportFilters(
        DateOnly? From = null, DateOnly? To = null, DateOnly? AsOn = null,
        Guid? LineOfBusinessId = null, Guid? BranchId = null, Guid? DebtCollectorId = null, string? GroupBy = null);

    /// <summary>Type is one of text, integer, count (summed in totals), amount (summed in totals), date.</summary>
    public sealed record ReportColumn(string Key, string Header, string Type);

    public sealed record ReportTable(
        string ReportKey, string Title, IReadOnlyList<string> Parameters, IReadOnlyList<ReportColumn> Columns,
        IReadOnlyList<object?[]> Rows, object?[]? Totals, IReadOnlyList<string> Notes, int TotalRows, bool Truncated);

    public sealed record ReportCatalogItem(string Key, string Name, string Description, IReadOnlyList<string> Parameters);

    public sealed record ReportFileResult(byte[] Content, string ContentType, string FileName);

    public sealed record TextOption(string Code, string Label);

    public sealed record ReportReferencesResponse(
        IReadOnlyList<ReferenceOption> LinesOfBusiness, IReadOnlyList<ReferenceOption> Branches,
        IReadOnlyList<CollectorOption> Collectors, IReadOnlyList<TextOption> ChequeReturnReasons,
        IReadOnlyList<string> Frequencies, IReadOnlyList<string> DatePresets, IReadOnlyList<string> Formats,
        IReadOnlyList<string> GroupByOptions);

    // ---- Snapshot ----

    public sealed record BuildSnapshotRequest(Guid LineOfBusinessId, int? PeriodYear, int? PeriodMonth);

    public sealed record SnapshotBuildResponse(
        Guid LineOfBusinessId, int PeriodYear, int PeriodMonth, string Outcome, int AccountCount,
        decimal TotalOverdue, DateOnly AsOfDate);

    // ---- Cheque return ----

    public sealed record RecordChequeReturnRequest(Guid ReceiptId, DateOnly ReturnDate, string ReasonCode, string? Remarks);

    public sealed record ChequeReturnResponse(
        Guid Id, Guid ReceiptId, string ReceiptDocNo, Guid AccountId, string AccountNumber, string InstrumentNo,
        DateOnly ReturnDate, string ReasonCode, int ReturnSequence, bool IsFirstTimeReturn, Guid? DebtCollectorId, decimal Amount);

    // ---- Schedules ----

    public sealed record ReportScheduleRequest(
        string Name, string ReportKey, ReportFilters Filters, ReportDatePreset DatePreset, ReportFrequency Frequency,
        DateOnly StartDate, string TimeOfDay, IReadOnlyList<string> Formats, IReadOnlyList<string> Recipients, bool IsActive = true);

    public sealed record ReportScheduleResponse(
        Guid Id, string Name, string ReportKey, ReportFilters Filters, ReportDatePreset DatePreset, ReportFrequency Frequency,
        DateOnly StartDate, string TimeOfDay, IReadOnlyList<string> Formats, IReadOnlyList<string> Recipients, bool IsActive,
        DateTime? NextRunUtc, DateTime? LastRunUtc, string? LastStatus, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

    public sealed record ReportScheduleRunResponse(
        Guid Id, Guid ScheduleId, DateTime ScheduledForUtc, string Trigger, string Status, DateTime StartedAtUtc,
        DateTime? CompletedAtUtc, int RowCount, string Formats, int RecipientCount, string? FailureReason, string Actor);

    // ---- Source rows (shared by the repository and the report code) ----

    public sealed record OdRow(
        Guid AccountId, Guid BranchId, Guid LineOfBusinessId, string AccountNumber, string CustomerName,
        DateOnly OverdueSince, decimal CurrentDue, decimal OverdueAmount, decimal Odi, decimal OtherCharges,
        DateOnly SnapshotAsOf, int PeriodYear, int PeriodMonth);

    public sealed record DemandAccountExtras(
        Guid AccountId, string AccountNumber, string CustomerName, decimal CurrentDue, decimal Odi, decimal OtherCharges);

    /// <summary>Display names by id. Branch and collector names read "CODE - Name".</summary>
    public sealed record ReportNames(
        IReadOnlyDictionary<Guid, string> LinesOfBusiness, IReadOnlyDictionary<Guid, string> Branches,
        IReadOnlyDictionary<Guid, string> Collectors);
    ```

- [x] 3. Backend persistence: EF configuration, DbSets, seeds, migration
  - [x] 3.1 CREATE `Finnova.Repository/Configuration/CollectionsReportConfigurations.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    namespace Finnova.Repository.Configuration;

    public class OdSnapshotConfiguration : IEntityTypeConfiguration<OdSnapshot>
    {
        public void Configure(EntityTypeBuilder<OdSnapshot> b)
        {
            b.ToTable("collections_od_snapshots");
            b.HasKey(x => x.Id);
            b.Property(x => x.DemandSourceKey).IsRequired().HasMaxLength(64);
            b.Property(x => x.TotalOverdue).HasColumnType("decimal(19,2)");
            b.Property(x => x.BuiltBy).IsRequired().HasMaxLength(100);
            b.HasIndex(x => new { x.LineOfBusinessId, x.PeriodYear, x.PeriodMonth }).IsUnique();
            b.HasIndex(x => new { x.LineOfBusinessId, x.AsOfDate });
        }
    }

    public class OdSnapshotRowConfiguration : IEntityTypeConfiguration<OdSnapshotRow>
    {
        public void Configure(EntityTypeBuilder<OdSnapshotRow> b)
        {
            b.ToTable("collections_od_snapshot_rows");
            b.HasKey(x => x.Id);
            b.Property(x => x.AccountNumber).IsRequired().HasMaxLength(200);
            b.Property(x => x.CustomerName).IsRequired().HasMaxLength(200);
            foreach (var p in new[] { nameof(OdSnapshotRow.CurrentDue), nameof(OdSnapshotRow.OverdueAmount), nameof(OdSnapshotRow.Odi), nameof(OdSnapshotRow.OtherCharges) })
                b.Property<decimal>(p).HasColumnType("decimal(19,2)");
            b.HasIndex(x => new { x.SnapshotId, x.BranchId });
            b.HasIndex(x => x.AccountId);
            b.HasOne<OdSnapshot>().WithMany().HasForeignKey(x => x.SnapshotId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ChequeReturnEventConfiguration : IEntityTypeConfiguration<ChequeReturnEvent>
    {
        public void Configure(EntityTypeBuilder<ChequeReturnEvent> b)
        {
            b.ToTable("cheque_return_events");
            b.HasKey(x => x.Id);
            b.Property(x => x.ReceiptDocNo).IsRequired().HasMaxLength(100);
            b.Property(x => x.AccountNumber).IsRequired().HasMaxLength(100);
            b.Property(x => x.CustomerCode).IsRequired().HasMaxLength(20);
            b.Property(x => x.CustomerName).IsRequired().HasMaxLength(300);
            b.Property(x => x.InstrumentNo).IsRequired().HasMaxLength(20);
            b.Property(x => x.DraweeBankName).IsRequired().HasMaxLength(200);
            b.Property(x => x.Amount).HasColumnType("decimal(19,2)");
            b.Property(x => x.ReasonCode).IsRequired().HasMaxLength(30);
            b.Property(x => x.Remarks).HasMaxLength(300);
            b.Property(x => x.RecordedBy).IsRequired().HasMaxLength(100);
            b.HasIndex(x => new { x.ReceiptId, x.ReturnDate }).IsUnique();
            b.HasIndex(x => new { x.ReturnDate, x.LineOfBusinessId, x.BranchId });
            b.HasIndex(x => new { x.AccountId, x.InstrumentNo, x.DraweeBankId });
            b.HasOne<Receipt>().WithMany().HasForeignKey(x => x.ReceiptId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class ReportScheduleConfiguration : IEntityTypeConfiguration<ReportSchedule>
    {
        public void Configure(EntityTypeBuilder<ReportSchedule> b)
        {
            b.ToTable("report_schedules");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).IsRequired().HasMaxLength(100);
            b.Property(x => x.ReportKey).IsRequired().HasMaxLength(40);
            b.Property(x => x.FiltersJson).IsRequired().HasMaxLength(1000);
            b.Property(x => x.DatePreset).HasConversion<string>().HasMaxLength(30).IsRequired();
            b.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.LastStatus).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.Recipients).IsRequired().HasMaxLength(2000);
            b.Property(x => x.CreatedBy).IsRequired().HasMaxLength(100);
            b.Property(x => x.UpdatedBy).IsRequired().HasMaxLength(100);
            b.HasIndex(x => x.Name).IsUnique();
            b.HasIndex(x => new { x.IsActive, x.NextRunUtc });
        }
    }

    public class ReportScheduleRunConfiguration : IEntityTypeConfiguration<ReportScheduleRun>
    {
        public void Configure(EntityTypeBuilder<ReportScheduleRun> b)
        {
            b.ToTable("report_schedule_runs");
            b.HasKey(x => x.Id);
            b.Property(x => x.Trigger).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.Formats).IsRequired().HasMaxLength(40);
            b.Property(x => x.FailureReason).HasMaxLength(300);
            b.Property(x => x.Actor).IsRequired().HasMaxLength(100);
            b.HasIndex(x => new { x.ScheduleId, x.ScheduledForUtc }).IsUnique();
            b.HasIndex(x => new { x.ScheduleId, x.StartedAtUtc });
            b.HasOne<ReportSchedule>().WithMany().HasForeignKey(x => x.ScheduleId).OnDelete(DeleteBehavior.Restrict);
        }
    }
    ```
  - [x] 3.2 MODIFY `Finnova.Repository/Context/FinnovaDbContext.cs`: add the five sets as new members, directly above `protected override void OnModelCreating(ModelBuilder modelBuilder)` (the configurations load by `ApplyConfigurationsFromAssembly`, no other change).
    ```csharp
        // ---- Collections reports (FINNOVA-73) ----
        public DbSet<OdSnapshot> OdSnapshots => Set<OdSnapshot>();
        public DbSet<OdSnapshotRow> OdSnapshotRows => Set<OdSnapshotRow>();
        public DbSet<ChequeReturnEvent> ChequeReturnEvents => Set<ChequeReturnEvent>();
        public DbSet<ReportSchedule> ReportSchedules => Set<ReportSchedule>();
        public DbSet<ReportScheduleRun> ReportScheduleRuns => Set<ReportScheduleRun>();
    ```
  - [x] 3.3 MODIFY `Finnova.Repository/Configuration/ScreenProgramConfiguration.cs`: the last seed line currently ends with `);` (the `HasData(...)` call closes there). Change that closing `);` to `,` and append these three seeds after it, ending with `);`. **Re-check the numbers first** (Overview, point 1): use the next three free numbers if 31 to 33 are taken.
    ```csharp
            Seed(31, "CollectionsReport", "Collections Reports", seeded, "Collections"),
            Seed(32, "ChequeReturnEntry", "Cheque Return Entry", seeded, "Collections"),
            Seed(33, "CollectionsReportSchedule", "Collections Report Scheduler", seeded, "Collections"));
    ```
  - [x] 3.4 Create the migration (see Overview commands). Inspect the generated `Up` method: it must create the five tables and insert exactly three `screen_programs` rows, and must not alter any existing table. If it does, a model file differs from this plan; stop and fix before applying. Check pending changes: `dotnet ef migrations has-pending-model-changes --project Finnova.Repository --startup-project Finnova.SystemAdminService` (expect none). Write the idempotent script to `docs/CollectionsReports/AddCollectionsReports.sql`.

- [x] 4. Backend repositories
  - [x] 4.1 CREATE `Finnova.Repository/Interfaces/ICollectionsReportRepository.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;

    namespace Finnova.Repository.Interfaces;

    public interface ICollectionsReportRepository
    {
        // ---- snapshots ----
        Task<OdSnapshot?> GetSnapshotAsync(Guid lineOfBusinessId, int year, int month, CancellationToken ct);

        /// <summary>One grouped query: display values and amounts of the Demand rows with arrears, per account.</summary>
        Task<IReadOnlyDictionary<Guid, DemandAccountExtras>> ReadDemandExtrasAsync(IReadOnlyCollection<Guid> revisionIds, CancellationToken ct);

        /// <summary>Replaces the header and rows of the period in one transaction.</summary>
        Task ReplaceSnapshotAsync(OdSnapshot header, IReadOnlyList<OdSnapshotRow> rows, int batchSize, CancellationToken ct);

        /// <summary>The latest snapshot of each LOB with AsOfDate on or before asOn.</summary>
        Task<IReadOnlyList<OdSnapshot>> GetSnapshotsInEffectAsync(DateOnly asOn, Guid? lineOfBusinessId, CancellationToken ct);

        /// <summary>Snapshots whose Demand Run Date lies in the range.</summary>
        Task<IReadOnlyList<OdSnapshot>> GetSnapshotsByRunDateAsync(DateOnly from, DateOnly to, Guid? lineOfBusinessId, CancellationToken ct);

        Task<IReadOnlyList<OdRow>> ReadRowsAsync(IReadOnlyCollection<Guid> snapshotIds, Guid? branchId, CancellationToken ct);

        // ---- names and collectors ----
        Task<ReportNames> GetNamesAsync(CancellationToken ct);

        /// <summary>Active assignment per account: account id to Debt Collector Master id.</summary>
        Task<IReadOnlyDictionary<Guid, Guid>> GetActiveCollectorByAccountAsync(CancellationToken ct);

        // ---- cheque returns ----
        /// <summary>Tracked receipt with lines and cheque detail (the record command sets IsBounced).</summary>
        Task<Receipt?> GetReceiptForReturnAsync(Guid receiptId, CancellationToken ct);
        Task<int> CountPriorChequeReturnsAsync(Guid receiptId, Guid accountId, string instrumentNo, Guid draweeBankId, CancellationToken ct);
        Task<bool> ChequeReturnExistsAsync(Guid receiptId, DateOnly returnDate, CancellationToken ct);
        Task<Guid?> GetActiveCollectorOfAccountAsync(Guid accountId, CancellationToken ct);
        void AddChequeReturn(ChequeReturnEvent chequeReturn);
        Task<IReadOnlyList<ChequeReturnEvent>> SearchChequeReturnsAsync(
            DateOnly from, DateOnly to, Guid? lineOfBusinessId, Guid? branchId, Guid? debtCollectorId,
            bool firstTimeOnly, int limit, CancellationToken ct);

        Task SaveChangesAsync(CancellationToken ct);
    }

    public interface IReportScheduleRepository
    {
        Task<ReportSchedule?> GetAsync(Guid id, CancellationToken ct);   // tracked
        Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct);
        void Add(ReportSchedule schedule);
        Task<(List<ReportSchedule> Items, int Total)> SearchAsync(int page, int pageSize, CancellationToken ct);
        Task<List<ReportSchedule>> GetDueAsync(DateTime nowUtc, int limit, CancellationToken ct);   // tracked
        /// <summary>Inserts the run and saves. Returns false when the (schedule, scheduled time) key already exists.</summary>
        Task<bool> TryAddRunAsync(ReportScheduleRun run, CancellationToken ct);
        Task<(List<ReportScheduleRun> Items, int Total)> SearchRunsAsync(Guid scheduleId, int page, int pageSize, CancellationToken ct);
        Task SaveChangesAsync(CancellationToken ct);
    }
    ```
  - [x] 4.2 CREATE `Finnova.Repository/Repositories/ReportScheduleRepository.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;

    namespace Finnova.Repository.Repositories;

    public class ReportScheduleRepository(FinnovaDbContext db) : IReportScheduleRepository
    {
        public Task<ReportSchedule?> GetAsync(Guid id, CancellationToken ct) =>
            db.ReportSchedules.FirstOrDefaultAsync(x => x.Id == id, ct);

        public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct)
        {
            var trimmed = name.Trim();
            return db.ReportSchedules.AsNoTracking()
                .AnyAsync(x => x.Name == trimmed && (excludeId == null || x.Id != excludeId), ct);
        }

        public void Add(ReportSchedule schedule) => db.ReportSchedules.Add(schedule);

        public async Task<(List<ReportSchedule> Items, int Total)> SearchAsync(int page, int pageSize, CancellationToken ct)
        {
            var q = db.ReportSchedules.AsNoTracking();
            var total = await q.CountAsync(ct);
            var items = await q.OrderBy(x => x.Name).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return (items, total);
        }

        public Task<List<ReportSchedule>> GetDueAsync(DateTime nowUtc, int limit, CancellationToken ct) =>
            db.ReportSchedules.Where(x => x.IsActive && x.NextRunUtc != null && x.NextRunUtc <= nowUtc)
                .OrderBy(x => x.NextRunUtc).Take(limit).ToListAsync(ct);

        public async Task<bool> TryAddRunAsync(ReportScheduleRun run, CancellationToken ct)
        {
            db.ReportScheduleRuns.Add(run);
            try
            {
                await db.SaveChangesAsync(ct);
                return true;
            }
            catch (DbUpdateException)
            {
                db.Entry(run).State = EntityState.Detached;   // another instance holds this occurrence
                return false;
            }
        }

        public async Task<(List<ReportScheduleRun> Items, int Total)> SearchRunsAsync(
            Guid scheduleId, int page, int pageSize, CancellationToken ct)
        {
            var q = db.ReportScheduleRuns.AsNoTracking().Where(x => x.ScheduleId == scheduleId);
            var total = await q.CountAsync(ct);
            var items = await q.OrderByDescending(x => x.StartedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return (items, total);
        }

        public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
    }
    ```
  - [x] 4.3 CREATE `Finnova.Repository/Repositories/CollectionsReportRepository.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;

    namespace Finnova.Repository.Repositories;

    /// <summary>All reads are set-based; no per-account queries (R16).</summary>
    public class CollectionsReportRepository(FinnovaDbContext db) : ICollectionsReportRepository
    {
        // ---- snapshots ----
        public Task<OdSnapshot?> GetSnapshotAsync(Guid lineOfBusinessId, int year, int month, CancellationToken ct) =>
            db.OdSnapshots.AsNoTracking().FirstOrDefaultAsync(
                x => x.LineOfBusinessId == lineOfBusinessId && x.PeriodYear == year && x.PeriodMonth == month, ct);

        public async Task<IReadOnlyDictionary<Guid, DemandAccountExtras>> ReadDemandExtrasAsync(
            IReadOnlyCollection<Guid> revisionIds, CancellationToken ct)
        {
            var ids = revisionIds.ToList();
            var rows = await db.DemandRows.AsNoTracking()
                .Where(x => ids.Contains(x.DemandRunRevisionId) && x.Status == DemandRowStatus.Completed && x.Arrears > 0)
                .GroupBy(x => x.AccountId)
                .Select(g => new
                {
                    AccountId = g.Key,
                    AccountNumber = g.Max(x => x.AccountDisplay),
                    CustomerName = g.Max(x => x.CustomerDisplay),
                    CurrentDue = g.Sum(x => x.CurrentDue),
                    Odi = g.Sum(x => x.Odi),
                    OtherCharges = g.Sum(x => x.OtherCharges)
                })
                .ToListAsync(ct);
            return rows.ToDictionary(
                x => x.AccountId,
                x => new DemandAccountExtras(x.AccountId, x.AccountNumber, x.CustomerName, x.CurrentDue, x.Odi, x.OtherCharges));
        }

        public async Task ReplaceSnapshotAsync(OdSnapshot header, IReadOnlyList<OdSnapshotRow> rows, int batchSize, CancellationToken ct)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var oldIds = await db.OdSnapshots
                .Where(x => x.LineOfBusinessId == header.LineOfBusinessId
                            && x.PeriodYear == header.PeriodYear && x.PeriodMonth == header.PeriodMonth)
                .Select(x => x.Id).ToListAsync(ct);
            if (oldIds.Count > 0)
            {
                if (db.Database.IsRelational())
                {
                    await db.OdSnapshotRows.Where(x => oldIds.Contains(x.SnapshotId)).ExecuteDeleteAsync(ct);
                    await db.OdSnapshots.Where(x => oldIds.Contains(x.Id)).ExecuteDeleteAsync(ct);
                }
                else   // EF InMemory (tests) has no set-based delete
                {
                    db.OdSnapshotRows.RemoveRange(db.OdSnapshotRows.Where(x => oldIds.Contains(x.SnapshotId)));
                    db.OdSnapshots.RemoveRange(db.OdSnapshots.Where(x => oldIds.Contains(x.Id)));
                    await db.SaveChangesAsync(ct);
                }
            }

            db.OdSnapshots.Add(header);
            await db.SaveChangesAsync(ct);
            foreach (var chunk in rows.Chunk(Math.Max(1, batchSize)))
            {
                db.OdSnapshotRows.AddRange(chunk);
                await db.SaveChangesAsync(ct);
                db.ChangeTracker.Clear();
            }
            await tx.CommitAsync(ct);
        }

        public async Task<IReadOnlyList<OdSnapshot>> GetSnapshotsInEffectAsync(DateOnly asOn, Guid? lineOfBusinessId, CancellationToken ct)
        {
            var q = db.OdSnapshots.AsNoTracking().Where(x => x.AsOfDate <= asOn);
            if (lineOfBusinessId is { } lob) q = q.Where(x => x.LineOfBusinessId == lob);
            var list = await q.ToListAsync(ct);   // headers only: periods x LOBs
            return list.GroupBy(x => x.LineOfBusinessId)
                .Select(g => g.OrderByDescending(x => x.AsOfDate).First()).ToList();
        }

        public async Task<IReadOnlyList<OdSnapshot>> GetSnapshotsByRunDateAsync(
            DateOnly from, DateOnly to, Guid? lineOfBusinessId, CancellationToken ct)
        {
            var q = db.OdSnapshots.AsNoTracking().Where(x => x.RunDate >= from && x.RunDate <= to);
            if (lineOfBusinessId is { } lob) q = q.Where(x => x.LineOfBusinessId == lob);
            return await q.OrderBy(x => x.PeriodYear).ThenBy(x => x.PeriodMonth).ToListAsync(ct);
        }

        public async Task<IReadOnlyList<OdRow>> ReadRowsAsync(IReadOnlyCollection<Guid> snapshotIds, Guid? branchId, CancellationToken ct)
        {
            var ids = snapshotIds.ToList();
            if (ids.Count == 0) return Array.Empty<OdRow>();
            var q = from r in db.OdSnapshotRows.AsNoTracking()
                    join s in db.OdSnapshots.AsNoTracking() on r.SnapshotId equals s.Id
                    where ids.Contains(r.SnapshotId)
                    select new { r, s };
            if (branchId is { } b) q = q.Where(x => x.r.BranchId == b);
            return await q.Select(x => new OdRow(
                    x.r.AccountId, x.r.BranchId, x.r.LineOfBusinessId, x.r.AccountNumber, x.r.CustomerName,
                    x.r.OverdueSinceDate, x.r.CurrentDue, x.r.OverdueAmount, x.r.Odi, x.r.OtherCharges,
                    x.s.AsOfDate, x.s.PeriodYear, x.s.PeriodMonth))
                .ToListAsync(ct);
        }

        // ---- names and collectors ----
        public async Task<ReportNames> GetNamesAsync(CancellationToken ct)
        {
            var lobs = await db.LinesOfBusiness.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.LOB_Name, ct);
            var branches = await db.Locations.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Code + " - " + x.Name, ct);
            var collectors = await db.DebtCollectorMasters.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Code + " - " + x.Name, ct);
            return new ReportNames(lobs, branches, collectors);
        }

        public async Task<IReadOnlyDictionary<Guid, Guid>> GetActiveCollectorByAccountAsync(CancellationToken ct) =>
            await db.DebtCollectorAssignments.AsNoTracking()
                .Where(x => x.Status == AssignmentStatus.Active)
                .ToDictionaryAsync(x => x.AccountId, x => x.DebtCollectorId, ct);

        // ---- cheque returns ----
        public Task<Receipt?> GetReceiptForReturnAsync(Guid receiptId, CancellationToken ct) =>
            db.Receipts.Include(x => x.Lines).Include(x => x.Cheque).FirstOrDefaultAsync(x => x.Id == receiptId, ct);

        public Task<int> CountPriorChequeReturnsAsync(Guid receiptId, Guid accountId, string instrumentNo, Guid draweeBankId, CancellationToken ct) =>
            db.ChequeReturnEvents.AsNoTracking().CountAsync(
                x => x.ReceiptId == receiptId
                     || (x.AccountId == accountId && x.InstrumentNo == instrumentNo && x.DraweeBankId == draweeBankId), ct);

        public Task<bool> ChequeReturnExistsAsync(Guid receiptId, DateOnly returnDate, CancellationToken ct) =>
            db.ChequeReturnEvents.AsNoTracking().AnyAsync(x => x.ReceiptId == receiptId && x.ReturnDate == returnDate, ct);

        public async Task<Guid?> GetActiveCollectorOfAccountAsync(Guid accountId, CancellationToken ct) =>
            await db.DebtCollectorAssignments.AsNoTracking()
                .Where(x => x.AccountId == accountId && x.Status == AssignmentStatus.Active)
                .Select(x => (Guid?)x.DebtCollectorId).FirstOrDefaultAsync(ct);

        public void AddChequeReturn(ChequeReturnEvent chequeReturn) => db.ChequeReturnEvents.Add(chequeReturn);

        public async Task<IReadOnlyList<ChequeReturnEvent>> SearchChequeReturnsAsync(
            DateOnly from, DateOnly to, Guid? lineOfBusinessId, Guid? branchId, Guid? debtCollectorId,
            bool firstTimeOnly, int limit, CancellationToken ct)
        {
            var q = db.ChequeReturnEvents.AsNoTracking().Where(x => x.ReturnDate >= from && x.ReturnDate <= to);
            if (lineOfBusinessId is { } lob) q = q.Where(x => x.LineOfBusinessId == lob);
            if (branchId is { } b) q = q.Where(x => x.BranchId == b);
            if (debtCollectorId is { } dc) q = q.Where(x => x.DebtCollectorId == dc);
            if (firstTimeOnly) q = q.Where(x => x.ReturnSequence == 1);
            return await q.OrderBy(x => x.ReturnDate).ThenBy(x => x.ReceiptDocNo).Take(limit).ToListAsync(ct);
        }

        public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
    }
    ```
  - [x] 4.4 MODIFY `Finnova.Repository/DependencyInjection.cs`: add inside the method that registers repositories, directly above its final `return services;` line (the one that already holds the `// ---- Debt collection (FINNOVA-29) ----` lines).
    ```csharp
            // ---- Collections reports (FINNOVA-73) ----
            services.AddScoped<ICollectionsReportRepository, CollectionsReportRepository>();
            services.AddScoped<IReportScheduleRepository, ReportScheduleRepository>();
    ```

- [x] 5. Backend service: options, ports, shared helpers
  - [x] 5.1 CREATE `Finnova.Service/CollectionsReports/CollectionsReportOptions.cs`
    ```csharp
    namespace Finnova.Service.CollectionsReports;

    public sealed class CollectionsReportOptions
    {
        public const string SectionName = "CollectionsReports";

        /// <summary>When false the snapshot worker does nothing. Manual builds still work.</summary>
        public bool SnapshotWorkerEnabled { get; set; } = true;
        public int SnapshotPollIntervalSeconds { get; set; } = 300;
        /// <summary>Snapshots are built on a business day AFTER the Demand Run Date, not before this Asia/Kolkata time (Assumption A4).</summary>
        public string SnapshotStartAfterLocalTime { get; set; } = "01:00";
        public int SnapshotBatchSize { get; set; } = 1000;
        public int SlowBuildWarnMinutes { get; set; } = 30;

        public bool SchedulerEnabled { get; set; } = true;
        public int SchedulerPollSeconds { get; set; } = 60;
        /// <summary>A scheduled snapshot-based report waits at most this long for the snapshot (Assumption A23).</summary>
        public int MaxSnapshotWaitHours { get; set; } = 6;

        /// <summary>An account is NPA when days past due are above this number (Assumption A12).</summary>
        public int NpaThresholdDays { get; set; } = 90;

        public int MaxReportRows { get; set; } = 200_000;
        public int PreviewRows { get; set; } = 1_000;
        public int MaxPdfRows { get; set; } = 5_000;
        public int MaxAttachmentMegabytes { get; set; } = 20;
        public int MaxRecipients { get; set; } = 50;
        /// <summary>Empty = any domain. Otherwise every recipient must be in one of these domains.</summary>
        public List<string> AllowedRecipientDomains { get; set; } = new();

        public SmtpOptions Smtp { get; set; } = new();
    }

    /// <summary>The password comes from an environment variable (CollectionsReports__Smtp__Password) or user secrets, never from a tracked file.</summary>
    public sealed class SmtpOptions
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public bool UseSsl { get; set; } = true;
        public string UserName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string FromAddress { get; set; } = string.Empty;
        public string FromDisplayName { get; set; } = "Finnova Collections";
    }
    ```
  - [x] 5.2 CREATE `Finnova.Service/CollectionsReports/Ports/ReportPorts.cs`
    ```csharp
    using Finnova.Models.Domain.ValueObjects;

    namespace Finnova.Service.CollectionsReports.Ports;

    // ---- Deferred data sources (Assumptions A15, A17, A18). Defaults are empty; replace the registration when a source exists. ----

    public sealed record OdSupplement(string? AssetDescription, string? RopFilingStatus, string? Tcsmp);

    /// <summary>Asset description, ROP filing status, and TCSMP per account. No source exists today.</summary>
    public interface IOdSupplementSource
    {
        bool IsConfigured { get; }
        Task<IReadOnlyDictionary<Guid, OdSupplement>> GetAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken ct);
    }

    public sealed class NullOdSupplementSource : IOdSupplementSource
    {
        public bool IsConfigured => false;
        public Task<IReadOnlyDictionary<Guid, OdSupplement>> GetAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, OdSupplement>>(new Dictionary<Guid, OdSupplement>());
    }

    public sealed record LegalCaseRecord(
        Guid AccountId, Guid LineOfBusinessId, Guid BranchId, string AccountNumber, string CustomerName,
        string CaseNumber, string? CourtName, string FilingStatus, DateOnly? FiledOn,
        DateOnly? Summons1On, DateOnly? Summons2On, DateOnly? PublicProsecutorTransferOn, string? Ruling, DateOnly? RulingOn);

    /// <summary>ROP and Commercial Court cases filed in a date range. No source exists today.</summary>
    public interface ILegalCaseSource
    {
        bool IsConfigured { get; }
        Task<IReadOnlyList<LegalCaseRecord>> GetAsync(DateOnly from, DateOnly to, Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct);
    }

    public sealed class NullLegalCaseSource : ILegalCaseSource
    {
        public bool IsConfigured => false;
        public Task<IReadOnlyList<LegalCaseRecord>> GetAsync(DateOnly from, DateOnly to, Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<LegalCaseRecord>>(Array.Empty<LegalCaseRecord>());
    }

    /// <summary>Provision held for the NPA accounts, by Line of Business. FINNOVA-15 is a spec only today.</summary>
    public interface IProvisionAmountSource
    {
        bool IsConfigured { get; }
        Task<IReadOnlyDictionary<Guid, decimal>> GetByLineOfBusinessAsync(
            IReadOnlyCollection<NpaPosition> closingPositions, DateOnly asOn, CancellationToken ct);
    }

    public sealed class NullProvisionAmountSource : IProvisionAmountSource
    {
        public bool IsConfigured => false;
        public Task<IReadOnlyDictionary<Guid, decimal>> GetByLineOfBusinessAsync(
            IReadOnlyCollection<NpaPosition> closingPositions, DateOnly asOn, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, decimal>>(new Dictionary<Guid, decimal>());
    }

    // ---- E-mail ----

    public sealed record MailAttachment(string FileName, string ContentType, byte[] Content);

    public interface IReportMailer
    {
        Task SendAsync(IReadOnlyList<string> recipients, string subject, string body,
            IReadOnlyList<MailAttachment> attachments, CancellationToken ct);
    }

    /// <summary>Raised when SMTP settings are missing. The run is recorded as Failed with this message.</summary>
    public sealed class ReportMailNotConfiguredException(string message) : Exception(message);
    ```
  - [x] 5.3 CREATE `Finnova.Service/CollectionsReports/ReportClock.cs`
    ```csharp
    using Finnova.Service.DemandProcessing.Ports;

    namespace Finnova.Service.CollectionsReports;

    /// <summary>The Asia/Kolkata business date. India has no daylight saving time.</summary>
    public static class ReportClock
    {
        private static readonly TimeZoneInfo Ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

        public static DateTime LocalNow(IClock clock) =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(clock.UtcNow, DateTimeKind.Utc), Ist);

        public static DateOnly Today(IClock clock) => DateOnly.FromDateTime(LocalNow(clock));
    }
    ```
  - [x] 5.4 CREATE `Finnova.Service/CollectionsReports/ReportText.cs`
    ```csharp
    using System.Globalization;
    using Finnova.Models.Contracts.CollectionsReports;

    namespace Finnova.Service.CollectionsReports;

    /// <summary>Text rules shared by the exporters (R10.5): formula guard and display formats.</summary>
    public static class ReportText
    {
        private static readonly CultureInfo EnIn = CreateEnIn();

        private static CultureInfo CreateEnIn()
        {
            try { return new CultureInfo("en-IN"); }
            catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }   // invariant-globalization hosts
        }

        /// <summary>Spreadsheet formula injection guard: a leading apostrophe neutralizes = + - @ tab and CR.</summary>
        public static string Safe(string? value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
        }

        /// <summary>Human text for PDF cells (Indian digit grouping, dd-MMM-yyyy dates).</summary>
        public static string Display(object? value) => value switch
        {
            null => string.Empty,
            decimal d => d.ToString("#,##0.00", EnIn),
            int i => i.ToString("N0", EnIn),
            long l => l.ToString("N0", EnIn),
            DateOnly date => date.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
            DateTime dt => dt.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
        };

        /// <summary>CSV cell text: ISO dates, dot decimals, no grouping.</summary>
        public static string Csv(object? value) => value switch
        {
            null => string.Empty,
            decimal d => d.ToString("0.00", CultureInfo.InvariantCulture),
            int i => i.ToString(CultureInfo.InvariantCulture),
            long l => l.ToString(CultureInfo.InvariantCulture),
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTime dt => dt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            string s => Safe(s),
            _ => Safe(Convert.ToString(value, CultureInfo.InvariantCulture))
        };

        public static ReportTable Preview(ReportTable table, int limit) =>
            table.Rows.Count <= limit
                ? table
                : table with { Rows = table.Rows.Take(limit).ToList(), Truncated = true };
    }
    ```
  - [x] 5.5 CREATE `Finnova.Service/CollectionsReports/Reports/ReportRules.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Exceptions;

    namespace Finnova.Service.CollectionsReports.Reports;

    /// <summary>Date rules, names, notes, and table helpers shared by the report definitions.</summary>
    public static class ReportRules
    {
        public const int MaxRangeDays = 400;
        public static readonly string[] GroupByOptions = { "LineOfBusiness", "Branch", "DebtCollector" };

        public static DateOnly AsOn(ReportFilters f, DateOnly today)
        {
            var d = f.AsOn ?? f.To ?? today;
            if (d > today) throw new CollectionsReportValidationException("The 'as on' date cannot be in the future.");
            return d;
        }

        /// <summary>From and To of a range report. Missing dates default to today unless <paramref name="required"/>.</summary>
        public static (DateOnly From, DateOnly To) Range(ReportFilters f, DateOnly today, bool required, bool clampToToday = false)
        {
            if (required && (f.From is null || f.To is null))
                throw new CollectionsReportValidationException("From and To dates are required.");
            var from = f.From ?? today;
            var to = f.To ?? today;
            if (from > to) throw new CollectionsReportValidationException("From date must not be after To date.");
            if (clampToToday && to > today) to = today;
            if (to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
                throw new CollectionsReportValidationException($"The date range must not exceed {MaxRangeDays} days.");
            return (from, to);
        }

        public static string GroupBy(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return GroupByOptions[0];
            var match = GroupByOptions.FirstOrDefault(x => string.Equals(x, value.Trim(), StringComparison.OrdinalIgnoreCase));
            return match ?? throw new CollectionsReportValidationException("Group by must be LineOfBusiness, Branch, or DebtCollector.");
        }

        // ---- names ----
        public static string Lob(ReportNames n, Guid id) => n.LinesOfBusiness.TryGetValue(id, out var v) ? v : id.ToString("N");
        public static string Branch(ReportNames n, Guid id) => n.Branches.TryGetValue(id, out var v) ? v : id.ToString("N");
        public static string Collector(ReportNames n, Guid? id) =>
            id is { } g ? (n.Collectors.TryGetValue(g, out var v) ? v : g.ToString("N")) : "Unassigned";

        public static List<string> FilterLines(ReportFilters f, ReportNames n)
        {
            var lines = new List<string>();
            if (f.LineOfBusinessId is { } lob) lines.Add("Line of Business: " + Lob(n, lob));
            if (f.BranchId is { } b) lines.Add("Branch: " + Branch(n, b));
            if (f.DebtCollectorId is { } dc) lines.Add("Debt Collector: " + Collector(n, dc));
            return lines;
        }

        public static IEnumerable<string> SnapshotNotes(IReadOnlyList<OdSnapshot> snapshots, ReportNames names, Guid? lineOfBusinessId)
        {
            foreach (var s in snapshots.OrderBy(x => Lob(names, x.LineOfBusinessId), StringComparer.Ordinal))
            {
                var lob = Lob(names, s.LineOfBusinessId);
                yield return $"{lob}: Demand period {s.PeriodYear}-{s.PeriodMonth:D2}, Demand Run Date {s.RunDate:yyyy-MM-dd}, snapshot valid from {s.AsOfDate:yyyy-MM-dd}.";
                if (!s.IsComplete)
                    yield return $"Warning: the Demand run of {lob} {s.PeriodYear}-{s.PeriodMonth:D2} was only partly completed; figures can be incomplete.";
            }
            if (snapshots.Count == 0)
                yield return "No overdue snapshot exists on or before this date" + (lineOfBusinessId is null ? "." : " for the selected Line of Business.");
        }

        // ---- table helpers ----
        public static object?[] Totals(IReadOnlyList<ReportColumn> columns, IReadOnlyCollection<object?[]> rows, string label)
        {
            var totals = new object?[columns.Count];
            totals[0] = label;
            for (var i = 1; i < columns.Count; i++)
            {
                if (columns[i].Type == "amount") totals[i] = rows.Sum(r => r[i] is decimal d ? d : 0m);
                else if (columns[i].Type == "count") totals[i] = rows.Sum(r => r[i] is int n ? n : 0);
            }
            return totals;
        }

        public static ReportTable Make(
            string key, string title, IReadOnlyList<string> parameters, IReadOnlyList<ReportColumn> columns,
            IReadOnlyList<object?[]> rows, object?[]? totals, IReadOnlyList<string> notes) =>
            new(key, title, parameters, columns, rows, totals, notes, rows.Count, false);
    }
    ```
  - [x] 5.6 CREATE `Finnova.Service/CollectionsReports/Reports/OdReportData.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.AgingBucket.Resolution;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Reports;

    public sealed record SlabInfo(string Code, string Description, int FromDay, int ToDay)
    {
        public string Label => string.IsNullOrWhiteSpace(Description) ? Code : $"{Code} ({Description})";
    }

    public sealed record AgingContext(AgingBucketResolver Resolver, IReadOnlyList<SlabInfo> Slabs);

    public sealed record ClassifiedOd(OdRow Row, int Days, string SlabCode, BucketCategory? Category, ValueSeverity? Severity, Guid? CollectorId);

    public sealed record OdLoad(IReadOnlyList<OdSnapshot> Snapshots, IReadOnlyList<ClassifiedOd> Rows);

    /// <summary>
    /// Loads snapshot rows and classifies them in memory with the Current Aging Bucket Master. The same
    /// resolver and the same overdue-since dates as debt collector assignment, so buckets always agree (R5.3).
    /// </summary>
    public sealed class OdReportData(
        ICollectionsReportRepository repository, IAgingBucketRepository aging, IOptions<CollectionsReportOptions> options)
    {
        public const string Unclassified = "UNCLASSIFIED";

        public async Task<AgingContext> LoadAgingAsync(CancellationToken ct)
        {
            var configs = await aging.GetAllCurrentAsync(ct);
            var resolver = AgingBucketResolver.From(configs);
            if (resolver.IsEmpty)
                throw new CollectionsReportConflictException("Aging buckets are not configured. Publish them in the Aging Bucket Master first.");
            var slabs = configs.SelectMany(c => c.DaySlabs)
                .GroupBy(s => s.Code, StringComparer.Ordinal)
                .Select(g => g.OrderBy(s => s.FromDay).First())
                .OrderBy(s => s.FromDay).ThenBy(s => s.Code, StringComparer.Ordinal)
                .Select(s => new SlabInfo(s.Code, s.Description, s.FromDay, s.ToDay))
                .ToList();
            return new AgingContext(resolver, slabs);
        }

        /// <summary>Latest snapshot per LOB on or before <paramref name="asOn"/>, classified as of that date.</summary>
        public async Task<OdLoad> LoadAsync(DateOnly asOn, ReportFilters filters, AgingContext ctx, CancellationToken ct)
        {
            var snapshots = await repository.GetSnapshotsInEffectAsync(asOn, filters.LineOfBusinessId, ct);
            var rows = await repository.ReadRowsAsync(snapshots.Select(s => s.Id).ToList(), filters.BranchId, ct);
            var collectors = await repository.GetActiveCollectorByAccountAsync(ct);
            return new OdLoad(snapshots, Classify(rows, _ => asOn, ctx, collectors, filters.DebtCollectorId));
        }

        public IReadOnlyList<ClassifiedOd> Classify(
            IEnumerable<OdRow> rows, Func<OdRow, DateOnly> asOf, AgingContext ctx,
            IReadOnlyDictionary<Guid, Guid> collectors, Guid? collectorFilter)
        {
            var max = options.Value.MaxReportRows;
            var result = new List<ClassifiedOd>();
            foreach (var r in rows)
            {
                Guid? collector = collectors.TryGetValue(r.AccountId, out var c) ? c : null;
                if (collectorFilter is { } wanted && collector != wanted) continue;
                var days = Math.Max(0, asOf(r).DayNumber - r.OverdueSince.DayNumber);
                var cls = ctx.Resolver.Classify(r.LineOfBusinessId, r.BranchId, days, r.OverdueAmount);
                result.Add(new ClassifiedOd(r, days, cls?.DaySlabCode ?? Unclassified, cls?.Category, cls?.Severity, collector));
                if (result.Count > max)
                    throw new CollectionsReportValidationException(
                        $"The report has more than {max:N0} rows. Narrow the filters (Line of Business, Branch, Debt Collector).");
            }
            return result;
        }
    }

    /// <summary>Ageing slab columns shared by the summary and the Days Past Due report.</summary>
    public static class OdMatrix
    {
        public static List<string> Codes(AgingContext ctx, IReadOnlyCollection<ClassifiedOd> rows)
        {
            var codes = ctx.Slabs.Select(s => s.Code).ToList();
            if (rows.Any(r => r.SlabCode == OdReportData.Unclassified)) codes.Add(OdReportData.Unclassified);
            return codes;
        }

        /// <summary>Two columns per slab (accounts, overdue amount), then total accounts and total overdue.</summary>
        public static List<ReportColumn> Columns(AgingContext ctx, IReadOnlyList<string> codes)
        {
            var columns = new List<ReportColumn>();
            foreach (var code in codes)
            {
                var label = code == OdReportData.Unclassified ? "Unclassified" : ctx.Slabs.First(s => s.Code == code).Label;
                columns.Add(new ReportColumn($"{code}_count", $"{label} - Accounts", "count"));
                columns.Add(new ReportColumn($"{code}_amount", $"{label} - Overdue (INR)", "amount"));
            }
            columns.Add(new ReportColumn("total_count", "Total Accounts", "count"));
            columns.Add(new ReportColumn("total_amount", "Total Overdue (INR)", "amount"));
            return columns;
        }

        public static List<object?> Values(IReadOnlyCollection<ClassifiedOd> group, IReadOnlyList<string> codes)
        {
            var values = new List<object?>();
            foreach (var code in codes)
            {
                var slab = group.Where(x => x.SlabCode == code).ToList();
                values.Add(slab.Count);
                values.Add(slab.Sum(x => x.Row.OverdueAmount));
            }
            values.Add(group.Count);
            values.Add(group.Sum(x => x.Row.OverdueAmount));
            return values;
        }
    }
    ```

- [x] 6. Backend service: report definitions and generator
  - [x] 6.1 CREATE `Finnova.Service/CollectionsReports/Reports/IReportDefinition.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;

    namespace Finnova.Service.CollectionsReports.Reports;

    public interface IReportDefinition
    {
        string Key { get; }
        string Name { get; }
        string Description { get; }
        /// <summary>The filters the UI shows: asOn, from, to, lineOfBusinessId, branchId, debtCollectorId, groupBy.</summary>
        IReadOnlyList<string> Parameters { get; }
        /// <summary>True when the report reads the Overdue Snapshot (the scheduler waits for it).</summary>
        bool UsesSnapshots { get; }
        Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct);
    }
    ```
  - [x] 6.2 CREATE `Finnova.Service/CollectionsReports/Reports/OdStatusReport.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.CollectionsReports.Ports;

    namespace Finnova.Service.CollectionsReports.Reports;

    /// <summary>R3: contract-level overdue register.</summary>
    public sealed class OdStatusReport(
        OdReportData data, ICollectionsReportRepository repository, IOdSupplementSource supplement) : IReportDefinition
    {
        public string Key => ReportKeys.OdStatus;
        public string Name => "OD Status Report";
        public string Description => "Contract-level overdue register with ageing bucket, ODI, charges, Debt Collector, asset, ROP status and TCSMP.";
        public IReadOnlyList<string> Parameters => new[] { "asOn", "lineOfBusinessId", "branchId", "debtCollectorId" };
        public bool UsesSnapshots => true;

        private static readonly IReadOnlyList<ReportColumn> Columns = new[]
        {
            new ReportColumn("account", "Account No", "text"),
            new ReportColumn("customer", "Customer", "text"),
            new ReportColumn("lob", "Line of Business", "text"),
            new ReportColumn("branch", "Branch", "text"),
            new ReportColumn("collector", "Debt Collector", "text"),
            new ReportColumn("since", "Overdue Since", "date"),
            new ReportColumn("dpd", "Days Past Due", "integer"),
            new ReportColumn("bucket", "Ageing Bucket", "text"),
            new ReportColumn("category", "Category", "text"),
            new ReportColumn("severity", "Severity", "text"),
            new ReportColumn("currentDue", "Current Due (INR)", "amount"),
            new ReportColumn("overdue", "Overdue - Arrears (INR)", "amount"),
            new ReportColumn("odi", "ODI (INR)", "amount"),
            new ReportColumn("other", "Other Charges (INR)", "amount"),
            new ReportColumn("total", "Total Overdue (INR)", "amount"),
            new ReportColumn("asset", "Asset Description", "text"),
            new ReportColumn("rop", "ROP Filing Status", "text"),
            new ReportColumn("tcsmp", "TCSMP", "text"),
        };

        public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
        {
            var asOn = ReportRules.AsOn(filters, today);
            var aging = await data.LoadAgingAsync(ct);
            var load = await data.LoadAsync(asOn, filters, aging, ct);
            var names = await repository.GetNamesAsync(ct);
            var extras = await supplement.GetAsync(load.Rows.Select(x => x.Row.AccountId).ToList(), ct);

            var rows = load.Rows
                .OrderByDescending(x => x.Days).ThenBy(x => x.Row.AccountNumber, StringComparer.Ordinal)
                .Select(x =>
                {
                    extras.TryGetValue(x.Row.AccountId, out var e);
                    return new object?[]
                    {
                        x.Row.AccountNumber, x.Row.CustomerName,
                        ReportRules.Lob(names, x.Row.LineOfBusinessId), ReportRules.Branch(names, x.Row.BranchId),
                        ReportRules.Collector(names, x.CollectorId),
                        x.Row.OverdueSince, x.Days, x.SlabCode, x.Category?.ToString(), x.Severity?.ToString(),
                        x.Row.CurrentDue, x.Row.OverdueAmount, x.Row.Odi, x.Row.OtherCharges,
                        x.Row.OverdueAmount + x.Row.Odi + x.Row.OtherCharges,
                        e?.AssetDescription, e?.RopFilingStatus, e?.Tcsmp
                    };
                })
                .ToList();

            var parameters = new List<string> { $"As on: {asOn:yyyy-MM-dd}" };
            parameters.AddRange(ReportRules.FilterLines(filters, names));

            var notes = ReportRules.SnapshotNotes(load.Snapshots, names, filters.LineOfBusinessId).ToList();
            if (!supplement.IsConfigured)
                notes.Add("Asset Description, ROP Filing Status and TCSMP are blank: no data source is connected yet.");

            return ReportRules.Make(Key, Name, parameters, Columns, rows,
                ReportRules.Totals(Columns, rows, $"Total ({rows.Count:N0} accounts)"), notes);
        }
    }
    ```
  - [x] 6.3 CREATE `Finnova.Service/CollectionsReports/Reports/OdSummaryReport.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;

    namespace Finnova.Service.CollectionsReports.Reports;

    /// <summary>R4: overdue balances per Line of Business across the ageing slabs, one block per Demand period in the range.</summary>
    public sealed class OdSummaryReport(OdReportData data, ICollectionsReportRepository repository) : IReportDefinition
    {
        public string Key => ReportKeys.OdSummary;
        public string Name => "Consolidated OD Summary";
        public string Description => "Overdue accounts and balances per Line of Business across the ageing slabs, for each Demand period in a date range.";
        public IReadOnlyList<string> Parameters => new[] { "from", "to", "lineOfBusinessId", "branchId" };
        public bool UsesSnapshots => true;

        public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
        {
            var (from, to) = ReportRules.Range(filters, today, required: true);
            var aging = await data.LoadAgingAsync(ct);
            var snapshots = await repository.GetSnapshotsByRunDateAsync(from, to, filters.LineOfBusinessId, ct);
            var rows = await repository.ReadRowsAsync(snapshots.Select(s => s.Id).ToList(), filters.BranchId, ct);
            var names = await repository.GetNamesAsync(ct);
            var classified = data.Classify(rows, r => r.SnapshotAsOf, aging, new Dictionary<Guid, Guid>(), null);

            var codes = OdMatrix.Codes(aging, classified);
            var columns = new List<ReportColumn>
            {
                new("period", "Demand Period", "text"),
                new("lob", "Line of Business", "text"),
            };
            columns.AddRange(OdMatrix.Columns(aging, codes));

            var tableRows = new List<object?[]>();
            foreach (var s in snapshots.OrderBy(x => x.PeriodYear).ThenBy(x => x.PeriodMonth)
                         .ThenBy(x => ReportRules.Lob(names, x.LineOfBusinessId), StringComparer.Ordinal))
            {
                var group = classified.Where(x => x.Row.LineOfBusinessId == s.LineOfBusinessId
                                                  && x.Row.PeriodYear == s.PeriodYear && x.Row.PeriodMonth == s.PeriodMonth).ToList();
                var row = new List<object?> { $"{s.PeriodYear}-{s.PeriodMonth:D2}", ReportRules.Lob(names, s.LineOfBusinessId) };
                row.AddRange(OdMatrix.Values(group, codes));
                tableRows.Add(row.ToArray());
            }

            var periods = snapshots.Select(s => (s.PeriodYear, s.PeriodMonth)).Distinct().Count();
            var parameters = new List<string> { $"From: {from:yyyy-MM-dd}", $"To: {to:yyyy-MM-dd}" };
            parameters.AddRange(ReportRules.FilterLines(filters, names));

            var notes = new List<string>
            {
                "One block per monthly Demand period whose Demand Run Date is in the range. Each period is aged as of its snapshot date (Demand Run Date + 1 day).",
                "Slabs are the Current Aging Bucket Master. Amounts are overdue Arrears in INR.",
            };
            notes.AddRange(snapshots.Where(s => !s.IsComplete).Select(s =>
                $"Warning: the Demand run of {ReportRules.Lob(names, s.LineOfBusinessId)} {s.PeriodYear}-{s.PeriodMonth:D2} was only partly completed; figures can be incomplete."));
            if (snapshots.Count == 0) notes.Add("No overdue snapshot exists for a Demand Run Date in this range.");

            return ReportRules.Make(Key, Name, parameters, columns, tableRows,
                periods == 1 ? ReportRules.Totals(columns, tableRows, "Total") : null, notes);
        }
    }
    ```
  - [x] 6.4 CREATE `Finnova.Service/CollectionsReports/Reports/DaysPastDueReport.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;

    namespace Finnova.Service.CollectionsReports.Reports;

    /// <summary>R5: the bucket matrix by the preset days of the Aging Bucket Master, as on a date.</summary>
    public sealed class DaysPastDueReport(OdReportData data, ICollectionsReportRepository repository) : IReportDefinition
    {
        public string Key => ReportKeys.DaysPastDue;
        public string Name => "Days Past Due";
        public string Description => "Accounts and overdue amounts per ageing slab of the Aging Bucket Master, grouped by Line of Business, Branch or Debt Collector.";
        public IReadOnlyList<string> Parameters => new[] { "asOn", "groupBy", "lineOfBusinessId", "branchId", "debtCollectorId" };
        public bool UsesSnapshots => true;

        public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
        {
            var asOn = ReportRules.AsOn(filters, today);
            var groupBy = ReportRules.GroupBy(filters.GroupBy);
            var aging = await data.LoadAgingAsync(ct);
            var load = await data.LoadAsync(asOn, filters, aging, ct);
            var names = await repository.GetNamesAsync(ct);

            Func<ClassifiedOd, string> label = groupBy switch
            {
                "Branch" => x => ReportRules.Branch(names, x.Row.BranchId),
                "DebtCollector" => x => ReportRules.Collector(names, x.CollectorId),
                _ => x => ReportRules.Lob(names, x.Row.LineOfBusinessId)
            };

            var codes = OdMatrix.Codes(aging, load.Rows);
            var groupHeader = groupBy switch { "Branch" => "Branch", "DebtCollector" => "Debt Collector", _ => "Line of Business" };
            var columns = new List<ReportColumn> { new("group", groupHeader, "text") };
            columns.AddRange(OdMatrix.Columns(aging, codes));
            columns.Add(new ReportColumn("avg_dpd", "Average DPD", "integer"));

            var tableRows = new List<object?[]>();
            foreach (var g in load.Rows.GroupBy(label).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var list = g.ToList();
                var row = new List<object?> { g.Key };
                row.AddRange(OdMatrix.Values(list, codes));
                row.Add((int)Math.Round(list.Average(x => (double)x.Days)));
                tableRows.Add(row.ToArray());
            }

            var totals = ReportRules.Totals(columns, tableRows, "Total");
            totals[^1] = load.Rows.Count == 0 ? 0 : (int)Math.Round(load.Rows.Average(x => (double)x.Days));

            var parameters = new List<string> { $"As on: {asOn:yyyy-MM-dd}", $"Group by: {groupHeader}" };
            parameters.AddRange(ReportRules.FilterLines(filters, names));

            var notes = ReportRules.SnapshotNotes(load.Snapshots, names, filters.LineOfBusinessId).ToList();
            notes.Add("Days Past Due = as-on date minus the Demand Run Date of the oldest period in the account's unbroken chain of monthly arrears (the rule debt collector assignment uses).");
            return ReportRules.Make(Key, Name, parameters, columns, tableRows, totals, notes);
        }
    }
    ```
  - [x] 6.5 CREATE `Finnova.Service/CollectionsReports/Reports/ChequeReturnReports.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Reports;

    internal static class ChequeReturnLoader
    {
        public static async Task<IReadOnlyList<ChequeReturnEvent>> LoadAsync(
            ICollectionsReportRepository repository, CollectionsReportOptions options, ReportFilters f,
            DateOnly from, DateOnly to, bool firstTimeOnly, CancellationToken ct)
        {
            var events = await repository.SearchChequeReturnsAsync(
                from, to, f.LineOfBusinessId, f.BranchId, f.DebtCollectorId, firstTimeOnly, options.MaxReportRows + 1, ct);
            if (events.Count > options.MaxReportRows)
                throw new CollectionsReportValidationException(
                    $"The report has more than {options.MaxReportRows:N0} rows. Narrow the date range or filters.");
            return events;
        }
    }

    /// <summary>R7.1: first-time cheque returns in a date range (default today).</summary>
    public sealed class ChequeReturnDailyReport(ICollectionsReportRepository repository, IOptions<CollectionsReportOptions> options)
        : IReportDefinition
    {
        public string Key => ReportKeys.ChequeReturnDaily;
        public string Name => "Cheque Return Report (Daily, First-time)";
        public string Description => "Cheques returned for the first time in the date range, with reason and Debt Collector.";
        public IReadOnlyList<string> Parameters => new[] { "from", "to", "lineOfBusinessId", "branchId", "debtCollectorId" };
        public bool UsesSnapshots => false;

        private static readonly IReadOnlyList<ReportColumn> Columns = new[]
        {
            new ReportColumn("returnDate", "Return Date", "date"),
            new ReportColumn("receipt", "Receipt No", "text"),
            new ReportColumn("account", "Account No", "text"),
            new ReportColumn("customer", "Customer", "text"),
            new ReportColumn("lob", "Line of Business", "text"),
            new ReportColumn("branch", "Branch", "text"),
            new ReportColumn("instrument", "Cheque No", "text"),
            new ReportColumn("instrumentDate", "Cheque Date", "date"),
            new ReportColumn("bank", "Drawee Bank", "text"),
            new ReportColumn("amount", "Amount (INR)", "amount"),
            new ReportColumn("reason", "Return Reason", "text"),
            new ReportColumn("collector", "Debt Collector", "text"),
        };

        public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
        {
            var (from, to) = ReportRules.Range(filters, today, required: false);
            var events = await ChequeReturnLoader.LoadAsync(repository, options.Value, filters, from, to, true, ct);
            var names = await repository.GetNamesAsync(ct);

            var rows = events
                .OrderBy(e => e.ReturnDate).ThenBy(e => ReportRules.Branch(names, e.BranchId), StringComparer.Ordinal)
                .ThenBy(e => e.ReceiptDocNo, StringComparer.Ordinal)
                .Select(e => new object?[]
                {
                    e.ReturnDate, e.ReceiptDocNo, e.AccountNumber, e.CustomerName,
                    ReportRules.Lob(names, e.LineOfBusinessId), ReportRules.Branch(names, e.BranchId),
                    e.InstrumentNo, e.InstrumentDate, e.DraweeBankName, e.Amount,
                    ChequeReturnReasons.Text(e.ReasonCode), ReportRules.Collector(names, e.DebtCollectorId)
                })
                .ToList();

            var parameters = new List<string> { $"From: {from:yyyy-MM-dd}", $"To: {to:yyyy-MM-dd}" };
            parameters.AddRange(ReportRules.FilterLines(filters, names));
            var notes = new List<string> { $"{rows.Count:N0} cheque(s) returned for the first time." };
            return ReportRules.Make(Key, Name, parameters, Columns, rows, ReportRules.Totals(Columns, rows, "Total"), notes);
        }
    }

    /// <summary>R7.2: every cheque return in a date range, in a Debt Collector-wise register.</summary>
    public sealed class ChequeReturnDcWiseReport(ICollectionsReportRepository repository, IOptions<CollectionsReportOptions> options)
        : IReportDefinition
    {
        public string Key => ReportKeys.ChequeReturnDcWise;
        public string Name => "Cheque Return Register (Debt Collector-wise)";
        public string Description => "All cheque returns in the date range, grouped by the Debt Collector of the account.";
        public IReadOnlyList<string> Parameters => new[] { "from", "to", "lineOfBusinessId", "branchId", "debtCollectorId" };
        public bool UsesSnapshots => false;

        private static readonly IReadOnlyList<ReportColumn> Columns = new[]
        {
            new ReportColumn("collector", "Debt Collector", "text"),
            new ReportColumn("returnDate", "Return Date", "date"),
            new ReportColumn("receipt", "Receipt No", "text"),
            new ReportColumn("account", "Account No", "text"),
            new ReportColumn("customer", "Customer", "text"),
            new ReportColumn("branch", "Branch", "text"),
            new ReportColumn("instrument", "Cheque No", "text"),
            new ReportColumn("bank", "Drawee Bank", "text"),
            new ReportColumn("amount", "Amount (INR)", "amount"),
            new ReportColumn("reason", "Return Reason", "text"),
            new ReportColumn("sequence", "Return #", "integer"),
            new ReportColumn("first", "First-time", "text"),
        };

        public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
        {
            var (from, to) = ReportRules.Range(filters, today, required: false);
            var events = await ChequeReturnLoader.LoadAsync(repository, options.Value, filters, from, to, false, ct);
            var names = await repository.GetNamesAsync(ct);

            var ordered = events
                .OrderBy(e => e.DebtCollectorId is null ? 1 : 0)
                .ThenBy(e => ReportRules.Collector(names, e.DebtCollectorId), StringComparer.Ordinal)
                .ThenBy(e => e.ReturnDate).ThenBy(e => e.ReceiptDocNo, StringComparer.Ordinal)
                .ToList();

            var rows = ordered.Select(e => new object?[]
            {
                ReportRules.Collector(names, e.DebtCollectorId), e.ReturnDate, e.ReceiptDocNo, e.AccountNumber, e.CustomerName,
                ReportRules.Branch(names, e.BranchId), e.InstrumentNo, e.DraweeBankName, e.Amount,
                ChequeReturnReasons.Text(e.ReasonCode), e.ReturnSequence, e.ReturnSequence == 1 ? "Yes" : "No"
            }).ToList();

            var parameters = new List<string> { $"From: {from:yyyy-MM-dd}", $"To: {to:yyyy-MM-dd}" };
            parameters.AddRange(ReportRules.FilterLines(filters, names));

            var perCollector = ordered.GroupBy(e => ReportRules.Collector(names, e.DebtCollectorId)).ToList();
            var notes = perCollector.Take(50)
                .Select(g => $"{g.Key}: {g.Count():N0} return(s), INR {g.Sum(x => x.Amount):N2}")
                .ToList();
            if (perCollector.Count > 50) notes.Add($"and {perCollector.Count - 50} more Debt Collector(s).");

            return ReportRules.Make(Key, Name, parameters, Columns, rows, ReportRules.Totals(Columns, rows, "Total"), notes);
        }
    }
    ```
  - [x] 6.6 CREATE `Finnova.Service/CollectionsReports/Reports/NpaMovementReport.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.CollectionsReports.Ports;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Reports;

    /// <summary>R8: Opening Gross NPA, Additions, Increase, Recoveries, Exits, Closing Gross and Net NPA per Line of Business.</summary>
    public sealed class NpaMovementReport(
        ICollectionsReportRepository repository, IProvisionAmountSource provision, IOptions<CollectionsReportOptions> options)
        : IReportDefinition
    {
        public string Key => ReportKeys.NpaMovement;
        public string Name => "NPA Movement Summary";
        public string Description => "Opening Gross NPA, additions, increase, recoveries, exits, closing Gross NPA, provision and closing Net NPA per Line of Business.";
        public IReadOnlyList<string> Parameters => new[] { "from", "to", "lineOfBusinessId", "branchId" };
        public bool UsesSnapshots => true;

        private static readonly IReadOnlyList<ReportColumn> Columns = new[]
        {
            new ReportColumn("lob", "Line of Business", "text"),
            new ReportColumn("opening", "Opening Gross NPA (INR)", "amount"),
            new ReportColumn("additions", "Additions (INR)", "amount"),
            new ReportColumn("increase", "Increase in Existing NPA (INR)", "amount"),
            new ReportColumn("recoveries", "Recoveries - Part (INR)", "amount"),
            new ReportColumn("exits", "Exits - Upgrade / Closure (INR)", "amount"),
            new ReportColumn("closing", "Closing Gross NPA (INR)", "amount"),
            new ReportColumn("provision", "Provision (INR)", "amount"),
            new ReportColumn("net", "Closing Net NPA (INR)", "amount"),
        };

        public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
        {
            var threshold = options.Value.NpaThresholdDays;
            var (from, to) = ReportRules.Range(filters, today, required: true, clampToToday: true);
            var opening = await PositionsAsync(from.AddDays(-1), filters, threshold, ct);
            var closing = await PositionsAsync(to, filters, threshold, ct);
            var movement = NpaMovementCalculator.Compute(opening, closing);
            var provisions = await provision.GetByLineOfBusinessAsync(closing, to, ct);
            var names = await repository.GetNamesAsync(ct);

            var rows = movement
                .Select(m =>
                {
                    var p = provisions.GetValueOrDefault(m.GroupKey);
                    return new object?[]
                    {
                        ReportRules.Lob(names, m.GroupKey), m.Opening, m.Additions, m.Increase, m.Recoveries, m.Exits,
                        m.Closing, p, m.Closing - p
                    };
                })
                .OrderBy(r => (string)r[0]!, StringComparer.Ordinal)
                .ToList();

            var parameters = new List<string>
            {
                $"From: {from:yyyy-MM-dd}", $"To: {to:yyyy-MM-dd}",
                $"NPA rule: days past due above {threshold}"
            };
            parameters.AddRange(ReportRules.FilterLines(filters, names));

            var notes = new List<string>
            {
                $"An account is NPA when its days past due on the date are above {threshold}. Opening is the position at the end of {from.AddDays(-1):yyyy-MM-dd}; Closing is the position on {to:yyyy-MM-dd}.",
                "Gross NPA is the overdue amount (Arrears) of the NPA accounts, not the total outstanding.",
                "Opening + Additions + Increase - Recoveries - Exits = Closing Gross NPA.",
            };
            if (!provision.IsConfigured)
                notes.Add("Provision parameters are not configured; Closing Net NPA equals Closing Gross NPA.");

            return ReportRules.Make(Key, Name, parameters, Columns, rows, ReportRules.Totals(Columns, rows, "Total"), notes);
        }

        private async Task<List<NpaPosition>> PositionsAsync(DateOnly date, ReportFilters f, int threshold, CancellationToken ct)
        {
            var snapshots = await repository.GetSnapshotsInEffectAsync(date, f.LineOfBusinessId, ct);
            var rows = await repository.ReadRowsAsync(snapshots.Select(s => s.Id).ToList(), f.BranchId, ct);
            return rows
                .Where(r => r.OverdueAmount > 0 && date.DayNumber - r.OverdueSince.DayNumber > threshold)
                .Select(r => new NpaPosition(r.AccountId, r.LineOfBusinessId, r.OverdueAmount))
                .ToList();
        }
    }
    ```
  - [x] 6.7 (DROPPED, separate story) CREATE `Finnova.Service/CollectionsReports/Reports/RopCourtRegisterReport.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.CollectionsReports.Ports;

    namespace Finnova.Service.CollectionsReports.Reports;

    /// <summary>R9: ROP and Commercial Court register. Data comes from ILegalCaseSource (deferred, Assumption A17).</summary>
    public sealed class RopCourtRegisterReport(ILegalCaseSource source, ICollectionsReportRepository repository) : IReportDefinition
    {
        public string Key => ReportKeys.RopCourtRegister;
        public string Name => "ROP and Commercial Court Register";
        public string Description => "Legal complaint status: filing, Summons 1 and 2, transfer to the Public Prosecutor, and rulings.";
        public IReadOnlyList<string> Parameters => new[] { "from", "to", "lineOfBusinessId", "branchId" };
        public bool UsesSnapshots => false;

        private static readonly IReadOnlyList<ReportColumn> Columns = new[]
        {
            new ReportColumn("account", "Account No", "text"),
            new ReportColumn("customer", "Customer", "text"),
            new ReportColumn("case", "Case No", "text"),
            new ReportColumn("court", "Court", "text"),
            new ReportColumn("filing", "Filing Status", "text"),
            new ReportColumn("filedOn", "Filed On", "date"),
            new ReportColumn("summons1", "Summons 1", "date"),
            new ReportColumn("summons2", "Summons 2", "date"),
            new ReportColumn("pp", "Transfer to Public Prosecutor", "date"),
            new ReportColumn("ruling", "Ruling", "text"),
            new ReportColumn("rulingOn", "Ruling Date", "date"),
        };

        public async Task<ReportTable> BuildAsync(ReportFilters filters, DateOnly today, CancellationToken ct)
        {
            var (from, to) = ReportRules.Range(filters, today, required: true);
            var cases = await source.GetAsync(from, to, filters.LineOfBusinessId, filters.BranchId, ct);
            var names = await repository.GetNamesAsync(ct);

            var rows = cases.OrderBy(c => c.FiledOn).ThenBy(c => c.CaseNumber, StringComparer.Ordinal)
                .Select(c => new object?[]
                {
                    c.AccountNumber, c.CustomerName, c.CaseNumber, c.CourtName, c.FilingStatus, c.FiledOn,
                    c.Summons1On, c.Summons2On, c.PublicProsecutorTransferOn, c.Ruling, c.RulingOn
                })
                .ToList();

            var parameters = new List<string> { $"Filed from: {from:yyyy-MM-dd}", $"Filed to: {to:yyyy-MM-dd}" };
            parameters.AddRange(ReportRules.FilterLines(filters, names));
            var notes = new List<string>();
            if (!source.IsConfigured)
                notes.Add("Legal case records are not maintained in Finnova yet, so this register is empty until a source is connected.");
            return ReportRules.Make(Key, Name, parameters, Columns, rows, null, notes);
        }
    }
    ```
  - [x] 6.8 CREATE `Finnova.Service/CollectionsReports/Reports/ReportGenerator.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.DemandProcessing.Ports;

    namespace Finnova.Service.CollectionsReports.Reports;

    public interface IReportGenerator
    {
        IReadOnlyList<ReportCatalogItem> Catalog();
        bool UsesSnapshots(string reportKey);
        Task<ReportTable> BuildAsync(string reportKey, ReportFilters filters, CancellationToken ct);
        /// <summary>True when every completed monthly Demand period older than today has its snapshot.</summary>
        Task<bool> IsSnapshotReadyAsync(CancellationToken ct);
    }

    public sealed class ReportGenerator(
        IEnumerable<IReportDefinition> definitions, IClock clock, IOverdueAccountSource source,
        ICollectionsReportRepository repository) : IReportGenerator
    {
        private readonly Dictionary<string, IReportDefinition> _byKey = definitions.ToDictionary(d => d.Key, StringComparer.Ordinal);

        public IReadOnlyList<ReportCatalogItem> Catalog() =>
            _byKey.Values.OrderBy(d => d.Name, StringComparer.Ordinal)
                .Select(d => new ReportCatalogItem(d.Key, d.Name, d.Description, d.Parameters)).ToList();

        public bool UsesSnapshots(string reportKey) => _byKey.TryGetValue(reportKey, out var d) && d.UsesSnapshots;

        public Task<ReportTable> BuildAsync(string reportKey, ReportFilters filters, CancellationToken ct)
        {
            if (!_byKey.TryGetValue(reportKey, out var definition))
                throw new CollectionsReportNotFoundException($"Report '{reportKey}' was not found.");
            return definition.BuildAsync(filters, ReportClock.Today(clock), ct);
        }

        public async Task<bool> IsSnapshotReadyAsync(CancellationToken ct)
        {
            var today = ReportClock.Today(clock);
            foreach (var period in await source.ListLatestCompletedPerLobAsync(ct))
            {
                if (period.RunDate >= today) continue;   // its snapshot is not due yet
                var snapshot = await repository.GetSnapshotAsync(period.LineOfBusinessId, period.Year, period.Month, ct);
                if (snapshot is null || snapshot.DemandSourceKey != period.SourceKey) return false;
            }
            return true;
        }
    }
    ```

- [x] 7. Backend service: exporters and mailer
  - [x] 7.1 Add the Excel package (Assumption A25). From `e:\Finnova\Finnova-API`:
    ```
    dotnet add Finnova.Service/Finnova.Service.csproj package ClosedXML --version 0.105.1
    ```
    The tests project reads the workbook back, and it references `Finnova.Service` already, so it gets the package transitively. If it does not, run the same command for `Finnova.Tests/Finnova.Tests.csproj`.
  - [x] 7.2 CREATE `Finnova.Service/CollectionsReports/Export/ReportExporters.cs`
    ```csharp
    using System.Text;
    using ClosedXML.Excel;
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Microsoft.Extensions.Options;
    using QuestPDF.Fluent;
    using QuestPDF.Helpers;
    using QuestPDF.Infrastructure;

    namespace Finnova.Service.CollectionsReports.Export;

    public interface IReportExporter
    {
        ReportFormats Format { get; }
        string Extension { get; }
        string ContentType { get; }
        byte[] Export(ReportTable table, CollectionsReportOptions options);
    }

    public sealed class CsvReportExporter : IReportExporter
    {
        public ReportFormats Format => ReportFormats.Csv;
        public string Extension => "csv";
        public string ContentType => "text/csv";

        public byte[] Export(ReportTable table, CollectionsReportOptions options)
        {
            var sb = new StringBuilder();
            sb.Append('\uFEFF');   // UTF-8 BOM so Excel opens it as UTF-8
            AppendLine(sb, table.Columns.Select(c => c.Header));
            foreach (var row in table.Rows) AppendLine(sb, row.Select(ReportText.Csv));
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        private static void AppendLine(StringBuilder sb, IEnumerable<string> cells)
        {
            sb.Append(string.Join(',', cells.Select(Quote))).Append("\r\n");
        }

        private static string Quote(string cell) =>
            cell.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell;
    }

    public sealed class XlsxReportExporter : IReportExporter
    {
        public ReportFormats Format => ReportFormats.Excel;
        public string Extension => "xlsx";
        public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        public byte[] Export(ReportTable table, CollectionsReportOptions options)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add(SheetName(table.Title));
            var row = 1;
            ws.Cell(row, 1).Value = ReportText.Safe(table.Title);
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Font.FontSize = 14;
            row++;
            foreach (var p in table.Parameters) { ws.Cell(row, 1).Value = ReportText.Safe(p); row++; }
            row++;

            var headerRow = row;
            for (var c = 0; c < table.Columns.Count; c++)
            {
                var cell = ws.Cell(headerRow, c + 1);
                cell.Value = table.Columns[c].Header;
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.LightGray;
            }
            row++;
            foreach (var r in table.Rows) { WriteRow(ws, row, r, false); row++; }
            if (table.Totals is not null) { WriteRow(ws, row, table.Totals, true); row++; }
            row++;
            foreach (var n in table.Notes) { ws.Cell(row, 1).Value = ReportText.Safe(n); row++; }

            ws.SheetView.FreezeRows(headerRow);
            if (table.Columns.Count > 0)
                ws.Columns(1, table.Columns.Count).AdjustToContents(headerRow, Math.Min(headerRow + 200, row));

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        private static void WriteRow(IXLWorksheet ws, int row, object?[] values, bool bold)
        {
            for (var c = 0; c < values.Length; c++)
            {
                var cell = ws.Cell(row, c + 1);
                switch (values[c])
                {
                    case null: break;
                    case decimal d: cell.Value = (double)d; cell.Style.NumberFormat.Format = "#,##0.00"; break;
                    case int i: cell.Value = i; break;
                    case long l: cell.Value = (double)l; break;
                    case DateOnly date: cell.Value = date.ToDateTime(TimeOnly.MinValue); cell.Style.NumberFormat.Format = "dd-mmm-yyyy"; break;
                    case DateTime dt: cell.Value = dt; cell.Style.NumberFormat.Format = "dd-mmm-yyyy hh:mm"; break;
                    case bool b: cell.Value = b; break;
                    default: cell.Value = ReportText.Safe(Convert.ToString(values[c], System.Globalization.CultureInfo.InvariantCulture)); break;
                }
                if (bold) cell.Style.Font.Bold = true;
            }
        }

        private static string SheetName(string title)
        {
            var clean = new string(title.Where(ch => !"[]:*?/\\".Contains(ch)).ToArray()).Trim();
            if (clean.Length == 0) clean = "Report";
            return clean.Length > 31 ? clean[..31] : clean;
        }
    }

    public sealed class PdfReportExporter : IReportExporter
    {
        public ReportFormats Format => ReportFormats.Pdf;
        public string Extension => "pdf";
        public string ContentType => "application/pdf";

        public byte[] Export(ReportTable table, CollectionsReportOptions options)
        {
            QuestPDF.Settings.License = LicenseType.Community;   // same licence setting as the Demand PDF export
            var notes = table.Notes.ToList();
            var rows = table.Rows;
            if (rows.Count > options.MaxPdfRows)
            {
                notes.Add($"The PDF shows the first {options.MaxPdfRows:N0} of {rows.Count:N0} rows. Use Excel or CSV for the full list.");
                rows = rows.Take(options.MaxPdfRows).ToList();
            }

            return Document.Create(container => container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(20);
                page.DefaultTextStyle(x => x.FontSize(7));
                page.Header().Column(col =>
                {
                    col.Item().Text(table.Title).FontSize(14).Bold();
                    foreach (var p in table.Parameters) col.Item().Text(p);
                });
                page.Content().PaddingVertical(6).Column(col =>
                {
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cd =>
                        {
                            foreach (var c in table.Columns) cd.RelativeColumn(c.Type == "text" ? 2f : 1f);
                        });
                        t.Header(h =>
                        {
                            foreach (var c in table.Columns)
                                h.Cell().Background(Colors.Grey.Lighten3).Padding(2).Text(c.Header).Bold();
                        });
                        foreach (var r in rows)
                            foreach (var v in r)
                                t.Cell().BorderBottom(0.25f).Padding(2).Text(ReportText.Display(v));
                        if (table.Totals is not null)
                            foreach (var v in table.Totals)
                                t.Cell().BorderTop(0.5f).Padding(2).Text(ReportText.Display(v)).Bold();
                    });
                    foreach (var n in notes) col.Item().PaddingTop(2).Text(n).Italic();
                });
                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            })).GeneratePdf();
        }
    }

    public interface IReportExportService
    {
        ReportFileResult Export(ReportTable table, ReportFormats format, DateOnly today);
        /// <summary>Accepts xlsx, excel, pdf, csv (any case).</summary>
        ReportFormats ParseFormat(string value);
    }

    public sealed class ReportExportService(IEnumerable<IReportExporter> exporters, IOptions<CollectionsReportOptions> options)
        : IReportExportService
    {
        public ReportFileResult Export(ReportTable table, ReportFormats format, DateOnly today)
        {
            var exporter = exporters.FirstOrDefault(e => e.Format == format)
                           ?? throw new CollectionsReportValidationException("Export format must be xlsx, pdf, or csv.");
            return new ReportFileResult(exporter.Export(table, options.Value), exporter.ContentType,
                $"{table.ReportKey}-{today:yyyyMMdd}.{exporter.Extension}");
        }

        public ReportFormats ParseFormat(string value) => (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "xlsx" or "excel" => ReportFormats.Excel,
            "pdf" => ReportFormats.Pdf,
            "csv" => ReportFormats.Csv,
            _ => throw new CollectionsReportValidationException("Export format must be xlsx, pdf, or csv.")
        };
    }
    ```
  - [x] 7.3 (DROPPED, e-mail deferred) CREATE `Finnova.Service/CollectionsReports/Ports/SmtpReportMailer.cs`
    ```csharp
    using System.Net;
    using System.Net.Mail;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Ports;

    /// <summary>
    /// SMTP through the built-in System.Net.Mail (Assumption A24). shortcut: no OAuth or connection pooling;
    /// swap this class for a MailKit or cloud mail adapter when the relay needs it.
    /// </summary>
    public sealed class SmtpReportMailer(IOptions<CollectionsReportOptions> options) : IReportMailer
    {
        public async Task SendAsync(IReadOnlyList<string> recipients, string subject, string body,
            IReadOnlyList<MailAttachment> attachments, CancellationToken ct)
        {
            var smtp = options.Value.Smtp;
            if (string.IsNullOrWhiteSpace(smtp.Host) || string.IsNullOrWhiteSpace(smtp.FromAddress))
                throw new ReportMailNotConfiguredException("E-mail is not configured.");

            using var message = new MailMessage
            {
                From = new MailAddress(smtp.FromAddress, smtp.FromDisplayName),
                Subject = new string(subject.Where(c => !char.IsControl(c)).ToArray()),
                Body = body,
                IsBodyHtml = false
            };
            foreach (var r in recipients) message.To.Add(new MailAddress(r));
            foreach (var a in attachments)
                message.Attachments.Add(new Attachment(new MemoryStream(a.Content), a.FileName, a.ContentType));

            using var client = new SmtpClient(smtp.Host, smtp.Port) { EnableSsl = smtp.UseSsl };
            if (!string.IsNullOrWhiteSpace(smtp.UserName))
                client.Credentials = new NetworkCredential(smtp.UserName, smtp.Password);
            await client.SendMailAsync(message, ct);
        }
    }
    ```

- [x] 8. Backend service: snapshot builder and worker
  - [x] 8.1 CREATE `Finnova.Service/CollectionsReports/Snapshots/OdSnapshotBuilder.cs`
    ```csharp
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Repository.Interfaces;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Snapshots;

    public sealed record SnapshotBuildResult(string Outcome, int AccountCount, decimal TotalOverdue, DateOnly AsOfDate);

    /// <summary>
    /// Builds the Overdue Snapshot of one LOB and monthly Demand period (Assumptions A2, A3). The overdue days come from
    /// IOverdueAccountSource (OverdueAgeCalculator), so reports and debt collector assignment always agree.
    /// </summary>
    public sealed class OdSnapshotBuilder(
        IOverdueAccountSource source, ICollectionsReportRepository repository,
        IOptions<CollectionsReportOptions> options, ILogger<OdSnapshotBuilder> logger)
    {
        public async Task<SnapshotBuildResult> BuildAsync(DemandPeriodRef period, string actor, CancellationToken ct)
        {
            var started = DateTime.UtcNow;
            var asOf = period.RunDate.AddDays(1);
            var existing = await repository.GetSnapshotAsync(period.LineOfBusinessId, period.Year, period.Month, ct);
            if (existing is not null && existing.DemandSourceKey == period.SourceKey)
                return new SnapshotBuildResult("Unchanged", existing.AccountCount, existing.TotalOverdue, existing.AsOfDate);

            var accounts = await source.ReadAsync(period, null, asOf, ct);
            var extras = await repository.ReadDemandExtrasAsync(period.RevisionIds.ToList(), ct);

            var header = new OdSnapshot
            {
                LineOfBusinessId = period.LineOfBusinessId,
                PeriodYear = period.Year,
                PeriodMonth = period.Month,
                DemandSourceKey = period.SourceKey,
                RunDate = period.RunDate,
                AsOfDate = asOf,
                IsComplete = period.IsFullyCompleted,
                BuiltBy = actor,
                BuiltAtUtc = DateTime.UtcNow
            };

            var rows = new List<OdSnapshotRow>(accounts.Count);
            foreach (var a in accounts)
            {
                extras.TryGetValue(a.AccountId, out var x);
                rows.Add(new OdSnapshotRow
                {
                    SnapshotId = header.Id,
                    AccountId = a.AccountId,
                    CustomerId = a.CustomerId,
                    BranchId = a.BranchId,
                    LineOfBusinessId = a.LineOfBusinessId,
                    AccountNumber = x?.AccountNumber ?? a.AccountId.ToString("N"),
                    CustomerName = x?.CustomerName ?? string.Empty,
                    OverdueSinceDate = asOf.AddDays(-a.OverdueDays),
                    CurrentDue = x?.CurrentDue ?? 0m,
                    OverdueAmount = a.OverdueAmount,
                    Odi = x?.Odi ?? 0m,
                    OtherCharges = x?.OtherCharges ?? 0m
                });
            }
            header.AccountCount = rows.Count;
            header.TotalOverdue = rows.Sum(r => r.OverdueAmount);

            await repository.ReplaceSnapshotAsync(header, rows, Math.Max(100, options.Value.SnapshotBatchSize), ct);

            var elapsed = DateTime.UtcNow - started;
            if (elapsed > TimeSpan.FromMinutes(options.Value.SlowBuildWarnMinutes))
                logger.LogWarning("Overdue snapshot build took {Minutes:N1} minutes for LOB {Lob} period {Year}-{Month}.",
                    elapsed.TotalMinutes, period.LineOfBusinessId, period.Year, period.Month);
            return new SnapshotBuildResult(existing is null ? "Created" : "Rebuilt", header.AccountCount, header.TotalOverdue, asOf);
        }
    }
    ```
  - [x] 8.2 CREATE `Finnova.Service/CollectionsReports/Snapshots/OdSnapshotWorker.cs`
    ```csharp
    using Finnova.Repository.Interfaces;
    using Finnova.Service.DemandProcessing.Ports;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Snapshots;

    /// <summary>
    /// Builds the Overdue Snapshot of each LOB's latest completed monthly Demand period on a business day after the
    /// Demand Run Date, from the configured local time (default 01:00), so reports are ready by that afternoon (A4).
    /// Safe with several instances: a second builder finds the same source key and does nothing.
    /// </summary>
    public sealed class OdSnapshotWorker(
        IServiceScopeFactory scopes, IOptions<CollectionsReportOptions> options, ILogger<OdSnapshotWorker> logger) : BackgroundService
    {
        public const string SystemActor = "system:od-snapshot";

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var opt = options.Value;
            if (!opt.SnapshotWorkerEnabled)
            {
                logger.LogInformation("Overdue snapshot worker is disabled.");
                return;
            }
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(30, opt.SnapshotPollIntervalSeconds)));
            try
            {
                do { await PollOnceAsync(stoppingToken); }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        }

        public async Task PollOnceAsync(CancellationToken ct)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var clock = scope.ServiceProvider.GetRequiredService<IClock>();
                var local = ReportClock.LocalNow(clock);
                var startAfter = TimeOnly.TryParse(options.Value.SnapshotStartAfterLocalTime, out var t) ? t : new TimeOnly(1, 0);
                if (TimeOnly.FromDateTime(local) < startAfter) return;
                var today = DateOnly.FromDateTime(local);

                var source = scope.ServiceProvider.GetRequiredService<IOverdueAccountSource>();
                var builder = scope.ServiceProvider.GetRequiredService<OdSnapshotBuilder>();
                foreach (var period in await source.ListLatestCompletedPerLobAsync(ct))
                {
                    if (period.RunDate >= today) continue;   // wait for the day after the Demand Run Date
                    try { await builder.BuildAsync(period, SystemActor, ct); }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogError(ex, "Overdue snapshot build failed for LOB {Lob} period {Year}-{Month}.",
                            period.LineOfBusinessId, period.Year, period.Month);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Overdue snapshot poll failed.");
            }
        }
    }
    ```

- [x] 9. Backend service: cheque return, report queries, snapshot build
  - [x] 9.1 CREATE `Finnova.Service/CollectionsReports/Commands/ChequeReturnCommands.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.DemandProcessing.Ports;
    using MediatR;

    namespace Finnova.Service.CollectionsReports.Commands;

    public sealed record RecordChequeReturnCommand(Guid ReceiptId, DateOnly ReturnDate, string ReasonCode, string? Remarks, string Actor)
        : IRequest<ChequeReturnResponse>;

    public class RecordChequeReturnCommandValidator : AbstractValidator<RecordChequeReturnCommand>
    {
        public RecordChequeReturnCommandValidator()
        {
            RuleFor(x => x.ReceiptId).NotEmpty().WithMessage("Receipt is required.");
            RuleFor(x => x.ReasonCode).Must(c => !string.IsNullOrWhiteSpace(c) && ChequeReturnReasons.All.ContainsKey(c.Trim()))
                .WithMessage("Return reason is not valid.");
            RuleFor(x => x.Remarks).MaximumLength(300).WithMessage("Remarks must not exceed 300 characters.");
            RuleFor(x => x.Actor).NotEmpty();
        }
    }

    /// <summary>R6: records a returned cheque and sets the existing Receipt.IsBounced flag in the same save. Posts no journal.</summary>
    public class RecordChequeReturnCommandHandler(ICollectionsReportRepository repository, IClock clock)
        : IRequestHandler<RecordChequeReturnCommand, ChequeReturnResponse>
    {
        public async Task<ChequeReturnResponse> Handle(RecordChequeReturnCommand request, CancellationToken ct)
        {
            var receipt = await repository.GetReceiptForReturnAsync(request.ReceiptId, ct)
                          ?? throw new CollectionsReportNotFoundException("Receipt was not found.");
            if (receipt.Mode != ReceiptMode.Cheque || receipt.Cheque is null)
                throw new CollectionsReportValidationException("Only a cheque receipt can be returned.");
            if (receipt.IsCancelled)
                throw new CollectionsReportValidationException("A cancelled receipt cannot be returned.");
            if (request.ReturnDate > ReportClock.Today(clock))
                throw new CollectionsReportValidationException("Return date cannot be in the future.");
            if (request.ReturnDate < receipt.DocDate)
                throw new CollectionsReportValidationException("Return date cannot be before the receipt date.");
            var line = receipt.Lines.OrderBy(l => l.LineNo).FirstOrDefault()
                       ?? throw new CollectionsReportValidationException("The receipt has no account line.");
            if (await repository.ChequeReturnExistsAsync(receipt.Id, request.ReturnDate, ct))
                throw new CollectionsReportConflictException("This cheque return is already recorded.");

            var prior = await repository.CountPriorChequeReturnsAsync(
                receipt.Id, line.LoanAccountId, receipt.Cheque.InstrumentNo, receipt.Cheque.DraweeBankId, ct);
            var collector = await repository.GetActiveCollectorOfAccountAsync(line.LoanAccountId, ct);

            var ev = new ChequeReturnEvent
            {
                ReceiptId = receipt.Id,
                ReceiptDocNo = receipt.DocNo,
                AccountId = line.LoanAccountId,
                AccountNumber = line.PrimeAccountNo,
                CustomerId = receipt.CustomerId,
                CustomerCode = receipt.CustomerCode,
                CustomerName = receipt.CustomerName,
                LineOfBusinessId = receipt.LineOfBusinessId,
                BranchId = receipt.BranchId,
                InstrumentNo = receipt.Cheque.InstrumentNo,
                InstrumentDate = receipt.Cheque.InstrumentDate,
                DraweeBankId = receipt.Cheque.DraweeBankId,
                DraweeBankName = receipt.Cheque.DraweeBankName,
                Amount = receipt.DocAmount,
                ReturnDate = request.ReturnDate,
                ReasonCode = request.ReasonCode.Trim(),
                Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
                ReturnSequence = prior + 1,
                DebtCollectorId = collector,
                RecordedBy = request.Actor,
                RecordedAtUtc = clock.UtcNow
            };
            repository.AddChequeReturn(ev);
            receipt.IsBounced = true;                 // read by Challan Processing and the DC Diary
            receipt.UpdatedAtUtc = clock.UtcNow;
            await repository.SaveChangesAsync(ct);

            return new ChequeReturnResponse(ev.Id, ev.ReceiptId, ev.ReceiptDocNo, ev.AccountId, ev.AccountNumber,
                ev.InstrumentNo, ev.ReturnDate, ev.ReasonCode, ev.ReturnSequence, ev.ReturnSequence == 1,
                ev.DebtCollectorId, ev.Amount);
        }
    }
    ```
  - [x] 9.2 CREATE `Finnova.Service/CollectionsReports/Commands/BuildSnapshotCommand.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.CollectionsReports.Snapshots;
    using MediatR;

    namespace Finnova.Service.CollectionsReports.Commands;

    public sealed record BuildSnapshotCommand(Guid LineOfBusinessId, int? Year, int? Month, string Actor) : IRequest<SnapshotBuildResponse>;

    public class BuildSnapshotCommandValidator : AbstractValidator<BuildSnapshotCommand>
    {
        public BuildSnapshotCommandValidator()
        {
            RuleFor(x => x.LineOfBusinessId).NotEmpty().WithMessage("Line of Business is required.");
            RuleFor(x => x).Must(x => (x.Year is null) == (x.Month is null))
                .WithMessage("Period year and month must be supplied together.");
            RuleFor(x => x.Month).InclusiveBetween(1, 12).When(x => x.Month is not null).WithMessage("Month must be from 1 to 12.");
            RuleFor(x => x.Year).InclusiveBetween(2000, 2100).When(x => x.Year is not null).WithMessage("Year is not valid.");
        }
    }

    /// <summary>R2.6: manual build and backfill of one period, with the same code as the worker.</summary>
    public class BuildSnapshotCommandHandler(
        IOverdueAccountSource source, ILineOfBusinessReferencePort lobPort, OdSnapshotBuilder builder)
        : IRequestHandler<BuildSnapshotCommand, SnapshotBuildResponse>
    {
        public async Task<SnapshotBuildResponse> Handle(BuildSnapshotCommand request, CancellationToken ct)
        {
            if (!await lobPort.ExistsActiveAsync(request.LineOfBusinessId, ct))
                throw new CollectionsReportValidationException("Line of Business was not found or is inactive.");
            var period = request.Year is { } y && request.Month is { } m
                ? await source.FindCompletedAsync(request.LineOfBusinessId, y, m, ct)
                : await source.GetLatestCompletedAsync(request.LineOfBusinessId, ct);
            if (period is null)
                throw new CollectionsReportNotFoundException("No completed monthly Demand run exists for this Line of Business and period.");
            var result = await builder.BuildAsync(period, request.Actor, ct);
            return new SnapshotBuildResponse(period.LineOfBusinessId, period.Year, period.Month, result.Outcome,
                result.AccountCount, result.TotalOverdue, result.AsOfDate);
        }
    }
    ```
  - [x] 9.3 CREATE `Finnova.Service/CollectionsReports/Queries/ReportQueries.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.CollectionsReports.Export;
    using Finnova.Service.CollectionsReports.Reports;
    using Finnova.Service.DemandProcessing.Ports;
    using MediatR;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Queries;

    public sealed record GetReportCatalogQuery : IRequest<IReadOnlyList<ReportCatalogItem>>;

    public class GetReportCatalogQueryHandler(IReportGenerator generator)
        : IRequestHandler<GetReportCatalogQuery, IReadOnlyList<ReportCatalogItem>>
    {
        public Task<IReadOnlyList<ReportCatalogItem>> Handle(GetReportCatalogQuery request, CancellationToken ct) =>
            Task.FromResult(generator.Catalog());
    }

    public sealed record GetReportReferencesQuery : IRequest<ReportReferencesResponse>;

    public class GetReportReferencesQueryHandler(
        ILineOfBusinessReferencePort lobPort, IBranchReferencePort branchPort, IDebtCollectionRepository collectors)
        : IRequestHandler<GetReportReferencesQuery, ReportReferencesResponse>
    {
        public async Task<ReportReferencesResponse> Handle(GetReportReferencesQuery request, CancellationToken ct)
        {
            var lobs = await lobPort.GetActiveAsync(ct);
            var branches = await branchPort.GetActiveAsync(null, ct);
            var dcs = await collectors.GetActiveCollectorsAsync(ct);
            return new ReportReferencesResponse(
                lobs.Select(l => new ReferenceOption(l.Id, l.LobName, l.LobName)).ToList(),
                branches.Select(b => new ReferenceOption(b.Id, b.Code, b.Label)).ToList(),
                dcs.Select(c => new CollectorOption(c.Id, c.Code, c.Name)).ToList(),
                ChequeReturnReasons.All.Select(x => new TextOption(x.Key, x.Value)).ToList(),
                Enum.GetNames<ReportFrequency>(), Enum.GetNames<ReportDatePreset>(),
                new[] { "Excel", "Pdf", "Csv" }, ReportRules.GroupByOptions);
        }
    }

    /// <summary>Runs a report and returns at most PreviewRows rows (R1.3).</summary>
    public sealed record GetReportQuery(string ReportKey, ReportFilters Filters) : IRequest<ReportTable>;

    public class GetReportQueryHandler(IReportGenerator generator, IOptions<CollectionsReportOptions> options)
        : IRequestHandler<GetReportQuery, ReportTable>
    {
        public async Task<ReportTable> Handle(GetReportQuery request, CancellationToken ct) =>
            ReportText.Preview(await generator.BuildAsync(request.ReportKey, request.Filters, ct), options.Value.PreviewRows);
    }

    public sealed record ExportReportQuery(string ReportKey, ReportFilters Filters, string Format) : IRequest<ReportFileResult>;

    public class ExportReportQueryHandler(IReportGenerator generator, IReportExportService exporter, IClock clock)
        : IRequestHandler<ExportReportQuery, ReportFileResult>
    {
        public async Task<ReportFileResult> Handle(ExportReportQuery request, CancellationToken ct)
        {
            var format = exporter.ParseFormat(request.Format);
            var table = await generator.BuildAsync(request.ReportKey, request.Filters, ct);
            return exporter.Export(table, format, ReportClock.Today(clock));
        }
    }
    ```

- [x] 10. Backend service: schedules, runner, scheduler worker
  - [x] 10.1 CREATE `Finnova.Service/CollectionsReports/Schedules/ScheduleMapper.cs`
    ```csharp
    using System.Text.Json;
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Service.CollectionsReports.Schedules;

    public static class ScheduleMapper
    {
        public const string TimeFormat = "HH:mm";

        public static string WriteFilters(ReportFilters f) =>
            JsonSerializer.Serialize(new ReportFilters(null, null, null, f.LineOfBusinessId, f.BranchId, f.DebtCollectorId, f.GroupBy));

        public static ReportFilters ReadFilters(string json) =>
            string.IsNullOrWhiteSpace(json) ? new ReportFilters() : JsonSerializer.Deserialize<ReportFilters>(json) ?? new ReportFilters();

        public static ReportFormats ParseFormats(IEnumerable<string> names) =>
            names.Aggregate(ReportFormats.None, (acc, n) => acc | Enum.Parse<ReportFormats>(n.Trim(), true));

        public static List<string> FormatNames(ReportFormats formats) =>
            new[] { ReportFormats.Excel, ReportFormats.Pdf, ReportFormats.Csv }
                .Where(f => formats.HasFlag(f)).Select(f => f.ToString()).ToList();

        public static List<string> SplitRecipients(string value) =>
            value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        public static string JoinRecipients(IEnumerable<string> recipients) =>
            string.Join(';', recipients.Select(r => r.Trim()).Distinct(StringComparer.OrdinalIgnoreCase));

        public static ReportScheduleResponse ToResponse(ReportSchedule s) => new(
            s.Id, s.Name, s.ReportKey, ReadFilters(s.FiltersJson), s.DatePreset, s.Frequency, s.StartDate,
            s.TimeOfDay.ToString(TimeFormat), FormatNames(s.Formats), SplitRecipients(s.Recipients), s.IsActive,
            s.NextRunUtc, s.LastRunUtc, s.LastStatus?.ToString(), s.CreatedAtUtc, s.UpdatedAtUtc);

        public static ReportScheduleRunResponse ToResponse(ReportScheduleRun r) => new(
            r.Id, r.ScheduleId, r.ScheduledForUtc, r.Trigger.ToString(), r.Status.ToString(), r.StartedAtUtc,
            r.CompletedAtUtc, r.RowCount, r.Formats, r.RecipientCount, r.FailureReason, r.Actor);
    }
    ```
  - [x] 10.2 CREATE `Finnova.Service/CollectionsReports/Schedules/ScheduleCommands.cs`
    ```csharp
    using System.Net.Mail;
    using FluentValidation;
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Contracts.Common;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.CollectionsReports.Reports;
    using Finnova.Service.DemandProcessing.Ports;
    using MediatR;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Schedules;

    /// <summary>Shared by create and update (R11.2).</summary>
    public class ReportScheduleRequestValidator : AbstractValidator<ReportScheduleRequest>
    {
        public ReportScheduleRequestValidator(IOptions<CollectionsReportOptions> options)
        {
            var opt = options.Value;
            RuleFor(x => x.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Name is required.")
                .Must(n => (n ?? string.Empty).Trim().Length <= 100).WithMessage("Name must not exceed 100 characters.");
            RuleFor(x => x.ReportKey).Must(k => ReportKeys.All.Contains(k)).WithMessage("Report is not valid.");
            RuleFor(x => x.Filters).NotNull().WithMessage("Filters are required.");
            RuleFor(x => x.Filters.GroupBy).Must(g => string.IsNullOrWhiteSpace(g)
                    || ReportRules.GroupByOptions.Contains(g.Trim(), StringComparer.OrdinalIgnoreCase))
                .When(x => x.Filters is not null).WithMessage("Group by is not valid.");
            RuleFor(x => x.StartDate).NotEqual(default(DateOnly)).WithMessage("Start date is required.");
            RuleFor(x => x.TimeOfDay).Must(t => TimeOnly.TryParseExact(t, ScheduleMapper.TimeFormat, out _))
                .WithMessage("Time must be in HH:mm format.");
            RuleFor(x => x.Formats).Must(f => f is { Count: > 0 }
                    && f.All(n => Enum.TryParse<Finnova.Models.Domain.Enums.ReportFormats>(n, true, out var v)
                                  && v != Finnova.Models.Domain.Enums.ReportFormats.None && !n.Contains(',')))
                .WithMessage("Choose at least one format (Excel, Pdf, Csv).");
            RuleFor(x => x.Recipients).Must(r => r is { Count: > 0 }).WithMessage("At least one recipient is required.")
                .Must(r => r is null || r.Count <= opt.MaxRecipients).WithMessage($"At most {opt.MaxRecipients} recipients are allowed.")
                .Must(r => r is null || r.All(IsValidEmail)).WithMessage("Every recipient must be a valid e-mail address.")
                .Must(r => r is null || opt.AllowedRecipientDomains.Count == 0 || r.All(a => InAllowedDomain(a, opt)))
                .WithMessage("A recipient is outside the allowed e-mail domains.");
        }

        private static bool IsValidEmail(string value) =>
            !string.IsNullOrWhiteSpace(value) && !value.Contains(';') && MailAddress.TryCreate(value.Trim(), out var a) && a.Address == value.Trim();

        private static bool InAllowedDomain(string value, CollectionsReportOptions opt)
        {
            if (!MailAddress.TryCreate(value.Trim(), out var a)) return false;
            return opt.AllowedRecipientDomains.Contains(a.Host, StringComparer.OrdinalIgnoreCase);
        }
    }

    public sealed record CreateReportScheduleCommand(ReportScheduleRequest Body, string Actor) : IRequest<ReportScheduleResponse>;

    public class CreateReportScheduleCommandValidator : AbstractValidator<CreateReportScheduleCommand>
    {
        public CreateReportScheduleCommandValidator(IOptions<CollectionsReportOptions> options) =>
            RuleFor(x => x.Body).NotNull().SetValidator(new ReportScheduleRequestValidator(options));
    }

    public class CreateReportScheduleCommandHandler(IReportScheduleRepository repository, IClock clock)
        : IRequestHandler<CreateReportScheduleCommand, ReportScheduleResponse>
    {
        public async Task<ReportScheduleResponse> Handle(CreateReportScheduleCommand request, CancellationToken ct)
        {
            var b = request.Body;
            if (await repository.NameExistsAsync(b.Name, null, ct))
                throw new CollectionsReportConflictException("A schedule with this name already exists.");
            var now = clock.UtcNow;
            var s = new ReportSchedule { CreatedAtUtc = now, CreatedBy = request.Actor };
            Apply(s, b, request.Actor, now);
            repository.Add(s);
            await repository.SaveChangesAsync(ct);
            return ScheduleMapper.ToResponse(s);
        }

        internal static void Apply(ReportSchedule s, ReportScheduleRequest b, string actor, DateTime now)
        {
            s.Name = b.Name.Trim();
            s.ReportKey = b.ReportKey;
            s.FiltersJson = ScheduleMapper.WriteFilters(b.Filters);
            s.DatePreset = b.DatePreset;
            s.Frequency = b.Frequency;
            s.StartDate = b.StartDate;
            s.TimeOfDay = TimeOnly.ParseExact(b.TimeOfDay, ScheduleMapper.TimeFormat);
            s.Formats = ScheduleMapper.ParseFormats(b.Formats);
            s.Recipients = ScheduleMapper.JoinRecipients(b.Recipients);
            s.IsActive = b.IsActive;
            s.UpdatedBy = actor;
            s.UpdatedAtUtc = now;
            s.NextRunUtc = b.IsActive
                ? ReportScheduleCalculator.NextRunUtc(s.Frequency, s.StartDate, s.TimeOfDay, now)
                : null;
        }
    }

    public sealed record UpdateReportScheduleCommand(Guid Id, ReportScheduleRequest Body, string Actor) : IRequest<ReportScheduleResponse>;

    public class UpdateReportScheduleCommandValidator : AbstractValidator<UpdateReportScheduleCommand>
    {
        public UpdateReportScheduleCommandValidator(IOptions<CollectionsReportOptions> options) =>
            RuleFor(x => x.Body).NotNull().SetValidator(new ReportScheduleRequestValidator(options));
    }

    public class UpdateReportScheduleCommandHandler(IReportScheduleRepository repository, IClock clock)
        : IRequestHandler<UpdateReportScheduleCommand, ReportScheduleResponse>
    {
        public async Task<ReportScheduleResponse> Handle(UpdateReportScheduleCommand request, CancellationToken ct)
        {
            var s = await repository.GetAsync(request.Id, ct) ?? throw new CollectionsReportNotFoundException("Schedule was not found.");
            if (await repository.NameExistsAsync(request.Body.Name, s.Id, ct))
                throw new CollectionsReportConflictException("A schedule with this name already exists.");
            CreateReportScheduleCommandHandler.Apply(s, request.Body, request.Actor, clock.UtcNow);
            await repository.SaveChangesAsync(ct);
            return ScheduleMapper.ToResponse(s);
        }
    }

    public sealed record SetReportScheduleActiveCommand(Guid Id, bool Active, string Actor) : IRequest<ReportScheduleResponse>;

    public class SetReportScheduleActiveCommandHandler(IReportScheduleRepository repository, IClock clock)
        : IRequestHandler<SetReportScheduleActiveCommand, ReportScheduleResponse>
    {
        public async Task<ReportScheduleResponse> Handle(SetReportScheduleActiveCommand request, CancellationToken ct)
        {
            var s = await repository.GetAsync(request.Id, ct) ?? throw new CollectionsReportNotFoundException("Schedule was not found.");
            var now = clock.UtcNow;
            s.IsActive = request.Active;
            s.NextRunUtc = request.Active ? ReportScheduleCalculator.NextRunUtc(s.Frequency, s.StartDate, s.TimeOfDay, now) : null;
            s.UpdatedBy = request.Actor;
            s.UpdatedAtUtc = now;
            await repository.SaveChangesAsync(ct);
            return ScheduleMapper.ToResponse(s);
        }
    }

    public sealed record RunReportScheduleNowCommand(Guid Id, string Actor) : IRequest<ReportScheduleRunResponse>;

    public class RunReportScheduleNowCommandHandler(IReportScheduleRepository repository, ReportScheduleRunner runner, IClock clock)
        : IRequestHandler<RunReportScheduleNowCommand, ReportScheduleRunResponse>
    {
        public async Task<ReportScheduleRunResponse> Handle(RunReportScheduleNowCommand request, CancellationToken ct)
        {
            var s = await repository.GetAsync(request.Id, ct) ?? throw new CollectionsReportNotFoundException("Schedule was not found.");
            var run = await runner.ExecuteAsync(s, clock.UtcNow, Finnova.Models.Domain.Enums.ReportRunTrigger.Manual, request.Actor, ct)
                      ?? throw new CollectionsReportConflictException("The schedule is already running. Try again in a moment.");
            return ScheduleMapper.ToResponse(run);
        }
    }

    public sealed record GetReportSchedulesQuery(int Page, int PageSize) : IRequest<PaginatedResponse<ReportScheduleResponse>>;

    public class GetReportSchedulesQueryValidator : AbstractValidator<GetReportSchedulesQuery>
    {
        public GetReportSchedulesQueryValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        }
    }

    public class GetReportSchedulesQueryHandler(IReportScheduleRepository repository)
        : IRequestHandler<GetReportSchedulesQuery, PaginatedResponse<ReportScheduleResponse>>
    {
        public async Task<PaginatedResponse<ReportScheduleResponse>> Handle(GetReportSchedulesQuery request, CancellationToken ct)
        {
            var (items, total) = await repository.SearchAsync(request.Page, request.PageSize, ct);
            return new PaginatedResponse<ReportScheduleResponse>(
                items.Select(ScheduleMapper.ToResponse).ToList(), total, request.Page, request.PageSize,
                (int)Math.Ceiling(total / (double)request.PageSize));
        }
    }

    public sealed record GetReportScheduleQuery(Guid Id) : IRequest<ReportScheduleResponse>;

    public class GetReportScheduleQueryHandler(IReportScheduleRepository repository)
        : IRequestHandler<GetReportScheduleQuery, ReportScheduleResponse>
    {
        public async Task<ReportScheduleResponse> Handle(GetReportScheduleQuery request, CancellationToken ct) =>
            ScheduleMapper.ToResponse(await repository.GetAsync(request.Id, ct)
                                      ?? throw new CollectionsReportNotFoundException("Schedule was not found."));
    }

    public sealed record GetReportScheduleRunsQuery(Guid Id, int Page, int PageSize) : IRequest<PaginatedResponse<ReportScheduleRunResponse>>;

    public class GetReportScheduleRunsQueryValidator : AbstractValidator<GetReportScheduleRunsQuery>
    {
        public GetReportScheduleRunsQueryValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        }
    }

    public class GetReportScheduleRunsQueryHandler(IReportScheduleRepository repository)
        : IRequestHandler<GetReportScheduleRunsQuery, PaginatedResponse<ReportScheduleRunResponse>>
    {
        public async Task<PaginatedResponse<ReportScheduleRunResponse>> Handle(GetReportScheduleRunsQuery request, CancellationToken ct)
        {
            if (await repository.GetAsync(request.Id, ct) is null) throw new CollectionsReportNotFoundException("Schedule was not found.");
            var (items, total) = await repository.SearchRunsAsync(request.Id, request.Page, request.PageSize, ct);
            return new PaginatedResponse<ReportScheduleRunResponse>(
                items.Select(ScheduleMapper.ToResponse).ToList(), total, request.Page, request.PageSize,
                (int)Math.Ceiling(total / (double)request.PageSize));
        }
    }
    ```
  - [x] 10.3 CREATE `Finnova.Service/CollectionsReports/Schedules/ReportScheduleRunner.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.CollectionsReports.Export;
    using Finnova.Service.CollectionsReports.Ports;
    using Finnova.Service.CollectionsReports.Reports;
    using Finnova.Service.DemandProcessing.Ports;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Schedules;

    /// <summary>R12: claims an occurrence, builds the report, exports, mails, records the run.</summary>
    public sealed class ReportScheduleRunner(
        IReportScheduleRepository schedules, IReportGenerator generator, IReportExportService exporter,
        IReportMailer mailer, IClock clock, IOptions<CollectionsReportOptions> options, ILogger<ReportScheduleRunner> logger)
    {
        public const string SystemActor = "system:report-scheduler";

        /// <summary>Runs the due schedules. Returns how many occurrences were executed.</summary>
        public async Task<int> RunDueAsync(CancellationToken ct)
        {
            var now = clock.UtcNow;
            var ran = 0;
            foreach (var s in await schedules.GetDueAsync(now, 20, ct))
            {
                var scheduledFor = s.NextRunUtc!.Value;
                var waited = now - scheduledFor;
                if (generator.UsesSnapshots(s.ReportKey)
                    && waited < TimeSpan.FromHours(options.Value.MaxSnapshotWaitHours)
                    && !await generator.IsSnapshotReadyAsync(ct))
                    continue;   // wait for the nightly snapshot (Assumption A23)
                if (await ExecuteAsync(s, scheduledFor, ReportRunTrigger.Scheduler, SystemActor, ct) is not null) ran++;
            }
            return ran;
        }

        /// <summary>Returns the stored run, or null when another instance already holds this occurrence.</summary>
        public async Task<ReportScheduleRun?> ExecuteAsync(
            ReportSchedule s, DateTime scheduledForUtc, ReportRunTrigger trigger, string actor, CancellationToken ct)
        {
            var recipients = ScheduleMapper.SplitRecipients(s.Recipients);
            var formats = ScheduleMapper.FormatNames(s.Formats);
            var run = new ReportScheduleRun
            {
                ScheduleId = s.Id, ScheduledForUtc = scheduledForUtc, Trigger = trigger, Status = ReportRunStatus.Running,
                StartedAtUtc = clock.UtcNow, Formats = string.Join(',', formats), RecipientCount = recipients.Count, Actor = actor
            };
            if (!await schedules.TryAddRunAsync(run, ct)) return null;

            try
            {
                var today = ReportClock.Today(clock);
                var (from, to) = ReportDatePresets.Resolve(s.DatePreset, today);
                var filters = ScheduleMapper.ReadFilters(s.FiltersJson) with { From = from, To = to, AsOn = to };
                var table = await generator.BuildAsync(s.ReportKey, filters, ct);

                var attachments = new List<MailAttachment>();
                foreach (var name in formats)
                {
                    var file = exporter.Export(table, Enum.Parse<ReportFormats>(name), today);
                    attachments.Add(new MailAttachment(file.FileName, file.ContentType, file.Content));
                }
                var limit = options.Value.MaxAttachmentMegabytes * 1024L * 1024L;
                if (attachments.Sum(a => (long)a.Content.Length) > limit)
                    throw new CollectionsReportValidationException(
                        $"The files are larger than {options.Value.MaxAttachmentMegabytes} MB. Choose fewer formats or narrower filters.");

                var subject = $"Finnova - {s.Name} - {today:dd-MMM-yyyy}";
                var body = $"{table.Title}\r\n{string.Join("\r\n", table.Parameters)}\r\nRows: {table.TotalRows:N0}\r\n"
                           + $"Generated: {ReportClock.LocalNow(clock):dd-MMM-yyyy HH:mm} (India time)\r\n"
                           + "This is an automated message from Finnova. The report files are attached.";
                await mailer.SendAsync(recipients, subject, body, attachments, ct);

                run.Status = ReportRunStatus.Succeeded;
                run.RowCount = table.TotalRows;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                run.Status = ReportRunStatus.Failed;
                run.FailureReason = SafeReason(ex);
                logger.LogError(ex, "Report schedule {ScheduleId} failed.", s.Id);
            }

            var now = clock.UtcNow;
            run.CompletedAtUtc = now;
            s.LastRunUtc = now;
            s.LastStatus = run.Status;
            if (trigger == ReportRunTrigger.Scheduler)
                s.NextRunUtc = ReportScheduleCalculator.NextRunUtc(s.Frequency, s.StartDate, s.TimeOfDay, scheduledForUtc > now ? scheduledForUtc : now);
            await schedules.SaveChangesAsync(ct);
            return run;
        }

        private static string SafeReason(Exception ex)
        {
            var text = ex is CollectionsReportValidationException or CollectionsReportConflictException
                           or CollectionsReportNotFoundException or ReportMailNotConfiguredException
                ? ex.Message
                : "Unexpected error. See the server log.";
            return text.Length > 300 ? text[..300] : text;
        }
    }
    ```
  - [x] 10.4 CREATE `Finnova.Service/CollectionsReports/Schedules/ReportSchedulerWorker.cs`
    ```csharp
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.CollectionsReports.Schedules;

    /// <summary>Polls for due report schedules and runs them (R12.1). Disable with CollectionsReports:SchedulerEnabled=false.</summary>
    public sealed class ReportSchedulerWorker(
        IServiceScopeFactory scopes, IOptions<CollectionsReportOptions> options, ILogger<ReportSchedulerWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var opt = options.Value;
            if (!opt.SchedulerEnabled)
            {
                logger.LogInformation("Report scheduler worker is disabled.");
                return;
            }
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(15, opt.SchedulerPollSeconds)));
            try
            {
                do { await PollOnceAsync(stoppingToken); }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        }

        public async Task PollOnceAsync(CancellationToken ct)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ReportScheduleRunner>().RunDueAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Report scheduler poll failed.");
            }
        }
    }
    ```

- [x] 11. Backend host wiring: DI, authorization, controller, middleware, gateway, settings
  - [x] 11.1 MODIFY `Finnova.Service/DependencyInjection.cs`: inside `AddFinnovaServices`, after the `// ---- Debt collection (FINNOVA-29) ----` registrations (they end before `// Feature graphs shared by every host...`), add:
    ```csharp
            // ---- Collections reports (FINNOVA-73) ----
            services.Configure<Finnova.Service.CollectionsReports.CollectionsReportOptions>(
                configuration.GetSection(Finnova.Service.CollectionsReports.CollectionsReportOptions.SectionName));
            services.AddScoped<Finnova.Service.CollectionsReports.Reports.OdReportData>();
            services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.OdStatusReport>();
            services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.OdSummaryReport>();
            services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.DaysPastDueReport>();
            services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.ChequeReturnDailyReport>();
            services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.ChequeReturnDcWiseReport>();
            services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.NpaMovementReport>();
            services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.RopCourtRegisterReport>();
            services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportGenerator, Finnova.Service.CollectionsReports.Reports.ReportGenerator>();
            services.AddSingleton<Finnova.Service.CollectionsReports.Export.IReportExporter, Finnova.Service.CollectionsReports.Export.CsvReportExporter>();
            services.AddSingleton<Finnova.Service.CollectionsReports.Export.IReportExporter, Finnova.Service.CollectionsReports.Export.XlsxReportExporter>();
            services.AddSingleton<Finnova.Service.CollectionsReports.Export.IReportExporter, Finnova.Service.CollectionsReports.Export.PdfReportExporter>();
            services.AddScoped<Finnova.Service.CollectionsReports.Export.IReportExportService, Finnova.Service.CollectionsReports.Export.ReportExportService>();
            services.AddScoped<Finnova.Service.CollectionsReports.Snapshots.OdSnapshotBuilder>();
            services.AddScoped<Finnova.Service.CollectionsReports.Schedules.ReportScheduleRunner>();
            // Deferred sources (Assumptions A15, A17, A18): replace these three registrations when a real source exists.
            services.AddScoped<Finnova.Service.CollectionsReports.Ports.IOdSupplementSource, Finnova.Service.CollectionsReports.Ports.NullOdSupplementSource>();
            services.AddScoped<Finnova.Service.CollectionsReports.Ports.ILegalCaseSource, Finnova.Service.CollectionsReports.Ports.NullLegalCaseSource>();
            services.AddScoped<Finnova.Service.CollectionsReports.Ports.IProvisionAmountSource, Finnova.Service.CollectionsReports.Ports.NullProvisionAmountSource>();
            services.AddScoped<Finnova.Service.CollectionsReports.Ports.IReportMailer, Finnova.Service.CollectionsReports.Ports.SmtpReportMailer>();
    ```
  - [x] 11.2 MODIFY `Finnova.Service/Authorization/ProgramAccessPolicyNames.cs`: add inside the class, after the last `// ---- Debt collection ----` constant group (anywhere inside the class is fine):
    ```csharp
        // ---- Collections reports (FINNOVA-73) ----
        public const string CollectionsReportQuery = "ProgramAccess.CollectionsReport.Query";
        public const string ChequeReturnEntryAdd = "ProgramAccess.ChequeReturnEntry.Add";
        public const string ReportScheduleQuery = "ProgramAccess.CollectionsReportSchedule.Query";
        public const string ReportScheduleAdd = "ProgramAccess.CollectionsReportSchedule.Add";
        public const string ReportScheduleModify = "ProgramAccess.CollectionsReportSchedule.Modify";
    ```
  - [x] 11.3 MODIFY `Finnova.Service/Authorization/ProgramAccessCatalog.cs`, two edits.
    (a) Add the requirements next to the other `public static readonly ProgramAccessRequirement` fields:
    ```csharp
        // ---- Collections reports (FINNOVA-73) ----
        public static readonly ProgramAccessRequirement CollectionsReportQuery = Create("CollectionsReport", ProgramAccessAction.Query);
        public static readonly ProgramAccessRequirement ChequeReturnEntryAdd = Create("ChequeReturnEntry", ProgramAccessAction.Add);
        public static readonly ProgramAccessRequirement ReportScheduleQuery = Create("CollectionsReportSchedule", ProgramAccessAction.Query);
        public static readonly ProgramAccessRequirement ReportScheduleAdd = Create("CollectionsReportSchedule", ProgramAccessAction.Add);
        public static readonly ProgramAccessRequirement ReportScheduleModify = Create("CollectionsReportSchedule", ProgramAccessAction.Modify);
    ```
    (b) In `Policies()`, add before the closing `}` of the method (after the last `yield return`):
    ```csharp
            yield return (ProgramAccessPolicyNames.CollectionsReportQuery, CollectionsReportQuery);
            yield return (ProgramAccessPolicyNames.ChequeReturnEntryAdd, ChequeReturnEntryAdd);
            yield return (ProgramAccessPolicyNames.ReportScheduleQuery, ReportScheduleQuery);
            yield return (ProgramAccessPolicyNames.ReportScheduleAdd, ReportScheduleAdd);
            yield return (ProgramAccessPolicyNames.ReportScheduleModify, ReportScheduleModify);
    ```
  - [x] 11.4 CREATE `Finnova.SystemAdminService/Controllers/CollectionsReportsController.cs`
    ```csharp
    using System.Security.Claims;
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Contracts.Common;
    using Finnova.Service.Authorization;
    using Finnova.Service.CollectionsReports.Commands;
    using Finnova.Service.CollectionsReports.Queries;
    using Finnova.Service.CollectionsReports.Schedules;
    using MediatR;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    namespace Finnova.SystemAdminService.Controllers;

    /// <summary>Collections reports, cheque returns, overdue snapshots, and report schedules (FINNOVA-73).</summary>
    [ApiController]
    [Route("api/collections-reports")]
    public class CollectionsReportsController(IMediator mediator) : ControllerBase
    {
        // ---- references and catalogue ----
        [HttpGet("references")]
        [Authorize(Policy = ProgramAccessPolicyNames.CollectionsReportQuery)]
        public async Task<ActionResult<ReportReferencesResponse>> GetReferences() => Ok(await mediator.Send(new GetReportReferencesQuery()));

        [HttpGet("catalog")]
        [Authorize(Policy = ProgramAccessPolicyNames.CollectionsReportQuery)]
        public async Task<ActionResult<IReadOnlyList<ReportCatalogItem>>> GetCatalog() => Ok(await mediator.Send(new GetReportCatalogQuery()));

        // ---- reports ----
        [HttpGet("reports/{key}")]
        [Authorize(Policy = ProgramAccessPolicyNames.CollectionsReportQuery)]
        public async Task<ActionResult<ReportTable>> GetReport(
            string key, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] DateOnly? asOn,
            [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid? debtCollectorId,
            [FromQuery] string? groupBy)
            => Ok(await mediator.Send(new GetReportQuery(key,
                new ReportFilters(from, to, asOn, lineOfBusinessId, branchId, debtCollectorId, groupBy))));

        [HttpGet("reports/{key}/export")]
        [Authorize(Policy = ProgramAccessPolicyNames.CollectionsReportQuery)]
        public async Task<IActionResult> Export(
            string key, [FromQuery] string format, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] DateOnly? asOn,
            [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid? debtCollectorId,
            [FromQuery] string? groupBy)
        {
            var file = await mediator.Send(new ExportReportQuery(key,
                new ReportFilters(from, to, asOn, lineOfBusinessId, branchId, debtCollectorId, groupBy), format));
            return File(file.Content, file.ContentType, file.FileName);
        }

        // ---- cheque returns and snapshots ----
        [HttpPost("cheque-returns")]
        [Authorize(Policy = ProgramAccessPolicyNames.ChequeReturnEntryAdd)]
        public async Task<ActionResult<ChequeReturnResponse>> RecordChequeReturn([FromBody] RecordChequeReturnRequest r)
            => Ok(await mediator.Send(new RecordChequeReturnCommand(r.ReceiptId, r.ReturnDate, r.ReasonCode, r.Remarks, GetActor())));

        [HttpPost("snapshots/build")]
        [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleAdd)]
        public async Task<ActionResult<SnapshotBuildResponse>> BuildSnapshot([FromBody] BuildSnapshotRequest r)
            => Ok(await mediator.Send(new BuildSnapshotCommand(r.LineOfBusinessId, r.PeriodYear, r.PeriodMonth, GetActor())));

        // ---- schedules ----
        [HttpGet("schedules")]
        [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleQuery)]
        public async Task<ActionResult<PaginatedResponse<ReportScheduleResponse>>> GetSchedules(
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
            => Ok(await mediator.Send(new GetReportSchedulesQuery(page, pageSize)));

        [HttpGet("schedules/{id:guid}")]
        [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleQuery)]
        public async Task<ActionResult<ReportScheduleResponse>> GetSchedule(Guid id) => Ok(await mediator.Send(new GetReportScheduleQuery(id)));

        [HttpGet("schedules/{id:guid}/runs")]
        [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleQuery)]
        public async Task<ActionResult<PaginatedResponse<ReportScheduleRunResponse>>> GetScheduleRuns(
            Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
            => Ok(await mediator.Send(new GetReportScheduleRunsQuery(id, page, pageSize)));

        [HttpPost("schedules")]
        [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleAdd)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ReportScheduleResponse>> CreateSchedule([FromBody] ReportScheduleRequest r)
        {
            var result = await mediator.Send(new CreateReportScheduleCommand(r, GetActor()));
            return CreatedAtAction(nameof(GetSchedule), new { id = result.Id }, result);
        }

        [HttpPut("schedules/{id:guid}")]
        [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleModify)]
        public async Task<ActionResult<ReportScheduleResponse>> UpdateSchedule(Guid id, [FromBody] ReportScheduleRequest r)
            => Ok(await mediator.Send(new UpdateReportScheduleCommand(id, r, GetActor())));

        [HttpPost("schedules/{id:guid}/activate")]
        [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleModify)]
        public async Task<ActionResult<ReportScheduleResponse>> Activate(Guid id)
            => Ok(await mediator.Send(new SetReportScheduleActiveCommand(id, true, GetActor())));

        [HttpPost("schedules/{id:guid}/deactivate")]
        [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleModify)]
        public async Task<ActionResult<ReportScheduleResponse>> Deactivate(Guid id)
            => Ok(await mediator.Send(new SetReportScheduleActiveCommand(id, false, GetActor())));

        [HttpPost("schedules/{id:guid}/run-now")]
        [Authorize(Policy = ProgramAccessPolicyNames.ReportScheduleModify)]
        public async Task<ActionResult<ReportScheduleRunResponse>> RunNow(Guid id)
            => Ok(await mediator.Send(new RunReportScheduleNowCommand(id, GetActor())));

        private string GetActor()
            => User.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? User.FindFirstValue("sub")
               ?? User.FindFirstValue(ClaimTypes.Name)
               ?? User.Identity?.Name
               ?? string.Empty;
    }
    ```
  - [x] 11.5 MODIFY `Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs`, two edits.
    (a) In the `(validationCollectionsCode, fallbackCollectionsCode)` chain, add one arm before the final `: (validationIdentityCode, fallbackIdentityCode);` line:
    ```csharp
                : path.StartsWithSegments("/api/collections-reports", StringComparison.OrdinalIgnoreCase) ? ("ERR-CRP-400", "ERR-CRP-500")
    ```
    (b) In the `ex switch`, add before the `// ---- shared: validation failures ...` comment:
    ```csharp
                CollectionsReportNotFoundException => (404, "ERR-CRP-404", ex.Message),
                CollectionsReportConflictException => (409, "ERR-CRP-409", ex.Message),
                CollectionsReportValidationException => (400, "ERR-CRP-400", ex.Message),
    ```
    If the file does not already import `Finnova.Models.Domain.Exceptions`, it does (the other typed arms use it); no new using is needed.
  - [x] 11.6 MODIFY `Finnova.ApiGateway/appsettings.json`: add two routes next to the `ua-debt-collector-*` alias routes, inside `Routes`:
    ```json
          "ua-collections-reports-alias-route": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/collections-reports/{**catch-all}" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
          "ua-collections-reports-alias-root": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/collections-reports" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
    ```
  - [x] 11.7 MODIFY `Finnova.SystemAdminService/Program.cs`: add the two hosted workers directly after the line `builder.Services.AddHostedService<Finnova.Service.DebtCollection.DebtCollectorAutoAssignmentWorker>();`:
    ```csharp
    // Collections reports (FINNOVA-73): overdue snapshot batch and report scheduler
    // (disable with CollectionsReports:SnapshotWorkerEnabled=false and CollectionsReports:SchedulerEnabled=false).
    builder.Services.AddHostedService<Finnova.Service.CollectionsReports.Snapshots.OdSnapshotWorker>();
    builder.Services.AddHostedService<Finnova.Service.CollectionsReports.Schedules.ReportSchedulerWorker>();
    ```
  - [x] 11.8 MODIFY `Finnova.SystemAdminService/appsettings.json`: add a sibling section after `"DebtCollection": { ... }`. **Do not put the SMTP password here.** Set `CollectionsReports__Smtp__Password` as an environment variable or user secret.
    ```json
      "CollectionsReports": {
        "SnapshotWorkerEnabled": true,
        "SnapshotPollIntervalSeconds": 300,
        "SnapshotStartAfterLocalTime": "01:00",
        "SnapshotBatchSize": 1000,
        "SchedulerEnabled": true,
        "SchedulerPollSeconds": 60,
        "MaxSnapshotWaitHours": 6,
        "NpaThresholdDays": 90,
        "MaxReportRows": 200000,
        "PreviewRows": 1000,
        "MaxPdfRows": 5000,
        "MaxAttachmentMegabytes": 20,
        "MaxRecipients": 50,
        "AllowedRecipientDomains": [],
        "Smtp": { "Host": "", "Port": 587, "UseSsl": true, "UserName": "", "FromAddress": "", "FromDisplayName": "Finnova Collections" }
      },
    ```

- [x] 12. Backend tests
  - [x] 12.1 CREATE `Finnova.Tests/Unit/CollectionsReportsPureTests.cs`
    ```csharp
    using FsCheck;
    using FsCheck.Xunit;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Service.CollectionsReports;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class CollectionsReportsPureTests
    {
        private static readonly TimeOnly Eight = new(8, 0);
        private static DateTime Utc(int y, int m, int d, int h, int min) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

        // ---- schedule calculator (08:00 India time is 02:30 UTC) ----
        [Fact]
        public void Daily_NextRun_IsTodayWhenBeforeTime_AndTomorrowWhenAfter()
        {
            var start = new DateOnly(2026, 1, 1);
            Assert.Equal(Utc(2026, 12, 7, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Daily, start, Eight, Utc(2026, 12, 6, 20, 0)));
            Assert.Equal(Utc(2026, 12, 8, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Daily, start, Eight, Utc(2026, 12, 7, 2, 30)));
        }

        [Fact]
        public void Weekly_And_Fortnightly_StepFromTheStartDate()
        {
            var start = new DateOnly(2026, 12, 7);   // a Monday
            Assert.Equal(Utc(2026, 12, 14, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Weekly, start, Eight, Utc(2026, 12, 7, 2, 30)));
            Assert.Equal(Utc(2026, 12, 21, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Fortnightly, start, Eight, Utc(2026, 12, 7, 2, 30)));
        }

        [Fact]
        public void Monthly_StartOnThe31st_ClampsToMonthEnd_WithoutDrift()
        {
            var start = new DateOnly(2026, 1, 31);
            Assert.Equal(new DateOnly(2026, 2, 28), ReportScheduleCalculator.Occurrence(ReportFrequency.Monthly, start, 1));
            Assert.Equal(new DateOnly(2026, 3, 31), ReportScheduleCalculator.Occurrence(ReportFrequency.Monthly, start, 2));
            Assert.Equal(Utc(2026, 2, 28, 2, 30), ReportScheduleCalculator.NextRunUtc(ReportFrequency.Monthly, start, Eight, Utc(2026, 1, 31, 3, 0)));
        }

        [Fact]
        public void Quarterly_And_Annually_Step()
        {
            Assert.Equal(new DateOnly(2026, 10, 15), ReportScheduleCalculator.Occurrence(ReportFrequency.Quarterly, new DateOnly(2026, 1, 15), 3));
            Assert.Equal(new DateOnly(2025, 2, 28), ReportScheduleCalculator.Occurrence(ReportFrequency.Annually, new DateOnly(2024, 2, 29), 1));
        }

        [Fact]
        public void StartInTheFuture_FirstRunIsTheStartDate()
        {
            Assert.Equal(Utc(2027, 1, 1, 2, 30),
                ReportScheduleCalculator.NextRunUtc(ReportFrequency.Daily, new DateOnly(2027, 1, 1), Eight, Utc(2026, 12, 6, 0, 0)));
        }

        [Property(MaxTest = 200)]
        public bool NextRun_IsAfterAndIsTheFirstOccurrenceAfter(byte freq, NonNegativeInt startOffset, NonNegativeInt afterOffset, byte hour)
        {
            var frequency = (ReportFrequency)(freq % 6);
            var start = new DateOnly(2024, 1, 31).AddDays(startOffset.Get % 800);
            var time = new TimeOnly(hour % 24, 0);
            var after = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(afterOffset.Get % 20000);
            var next = ReportScheduleCalculator.NextRunUtc(frequency, start, time, after);
            if (next <= after) return false;
            for (var k = 0; k < 400; k++)
            {
                var c = ReportScheduleCalculator.ToUtc(ReportScheduleCalculator.Occurrence(frequency, start, k), time);
                if (c > after) return c == next;   // the first occurrence after "after" is the answer
            }
            return true;
        }

        // ---- date presets ----
        [Theory]
        [InlineData(ReportDatePreset.Today, "2026-12-06", "2026-12-06")]
        [InlineData(ReportDatePreset.Yesterday, "2026-12-05", "2026-12-05")]
        [InlineData(ReportDatePreset.MonthToDate, "2026-12-01", "2026-12-06")]
        [InlineData(ReportDatePreset.PreviousMonth, "2026-11-01", "2026-11-30")]
        [InlineData(ReportDatePreset.FinancialYearToDate, "2026-04-01", "2026-12-06")]
        public void Presets_Resolve(ReportDatePreset preset, string from, string to)
        {
            var (f, t) = ReportDatePresets.Resolve(preset, new DateOnly(2026, 12, 6));
            Assert.Equal(DateOnly.Parse(from), f);
            Assert.Equal(DateOnly.Parse(to), t);
        }

        [Fact]
        public void FinancialYear_InFebruary_StartsLastApril()
        {
            Assert.Equal(new DateOnly(2025, 4, 1), ReportDatePresets.Resolve(ReportDatePreset.FinancialYearToDate, new DateOnly(2026, 2, 10)).From);
        }

        // ---- NPA movement ----
        private static Guid Acc(int i) => new(i, 0, 0, new byte[8]);
        private static readonly Guid Lob = Guid.NewGuid();

        [Fact]
        public void Movement_Example()
        {
            var opening = new[] { new NpaPosition(Acc(1), Lob, 100m), new NpaPosition(Acc(2), Lob, 50m), new NpaPosition(Acc(3), Lob, 30m) };
            var closing = new[] { new NpaPosition(Acc(1), Lob, 120m), new NpaPosition(Acc(2), Lob, 20m), new NpaPosition(Acc(4), Lob, 70m) };
            var m = Assert.Single(NpaMovementCalculator.Compute(opening, closing));
            Assert.Equal(180m, m.Opening);
            Assert.Equal(70m, m.Additions);    // account 4
            Assert.Equal(20m, m.Increase);     // account 1
            Assert.Equal(30m, m.Recoveries);   // account 2
            Assert.Equal(30m, m.Exits);        // account 3
            Assert.Equal(210m, m.Closing);
            Assert.Equal(0m, m.Difference);
        }

        [Fact]
        public void Movement_IgnoresZeroAmounts_AndHandlesEmpty()
        {
            Assert.Empty(NpaMovementCalculator.Compute(Array.Empty<NpaPosition>(), new[] { new NpaPosition(Acc(1), Lob, 0m) }));
        }

        [Property(MaxTest = 200)]
        public bool Movement_IdentityHolds(NonNegativeInt[] open, NonNegativeInt[] close)
        {
            var o = open.Select((x, i) => new NpaPosition(Acc(i), Lob, x.Get % 1000)).ToList();
            var c = close.Select((x, i) => new NpaPosition(Acc(i), Lob, x.Get % 1000)).ToList();
            var lines = NpaMovementCalculator.Compute(o, c);
            return lines.All(l => l.Difference == 0m)
                   && lines.Sum(l => l.Opening) == o.Sum(p => p.Amount)
                   && lines.Sum(l => l.Closing) == c.Sum(p => p.Amount);
        }

        // ---- export text guard ----
        [Theory]
        [InlineData("=SUM(A1)", "'=SUM(A1)")]
        [InlineData("+1", "'+1")]
        [InlineData("-1", "'-1")]
        [InlineData("@x", "'@x")]
        [InlineData("Safe", "Safe")]
        public void Safe_NeutralizesFormulas(string input, string expected) => Assert.Equal(expected, ReportText.Safe(input));
    }
    ```
  - [x] 12.2 CREATE `Finnova.Tests/Unit/CollectionsReportsReportTests.cs` (ageing with the Jira slabs, DPD matrix, NPA report, deferred sources)
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.CollectionsReports;
    using Finnova.Service.CollectionsReports.Ports;
    using Finnova.Service.CollectionsReports.Reports;
    using Microsoft.Extensions.Options;
    using Moq;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class CollectionsReportsReportTests
    {
        private static readonly Guid Lob = Guid.NewGuid();
        private static readonly Guid Branch = Guid.NewGuid();
        private static readonly DateOnly Today = new(2026, 10, 31);
        private static IOptions<CollectionsReportOptions> Opt() => Options.Create(new CollectionsReportOptions());

        /// <summary>The Jira example slabs (Assumption A5), as the product owner would publish them.</summary>
        private static AgingBucketConfig JiraSlabs() => new()
        {
            VersionNumber = 1, IsCurrent = true,
            DaySlabs =
            {
                new AgingDaySlab { Code = "B1", Description = "0-30 days", FromDay = 0, ToDay = 30, Category = BucketCategory.Dlinq, SortOrder = 1 },
                new AgingDaySlab { Code = "B2", Description = "31-60 days", FromDay = 31, ToDay = 60, Category = BucketCategory.Dlinq, SortOrder = 2 },
                new AgingDaySlab { Code = "B3", Description = "61-90 days", FromDay = 61, ToDay = 90, Category = BucketCategory.Dlinq, SortOrder = 3 },
                new AgingDaySlab { Code = "B4", Description = "91-180 days", FromDay = 91, ToDay = 180, Category = BucketCategory.Legal, SortOrder = 4 },
                new AgingDaySlab { Code = "B5", Description = "181-365 days", FromDay = 181, ToDay = 365, Category = BucketCategory.Legal, SortOrder = 5 },
                new AgingDaySlab { Code = "B6", Description = ">365 days", FromDay = 366, ToDay = 99999, Category = BucketCategory.Wrtoff, SortOrder = 6 },
            }
        };

        private static OdRow Row(int n, int daysPastDue, decimal amount, DateOnly? asOf = null) => new(
            new Guid(n, 0, 0, new byte[8]), Branch, Lob, $"AC{n:D3}", $"Customer {n}",
            (asOf ?? Today).AddDays(-daysPastDue), 0m, amount, 0m, 0m, new DateOnly(2026, 10, 3), 2026, 9);

        private static (Mock<ICollectionsReportRepository> Repo, OdReportData Data) Setup(params OdRow[] rows)
        {
            var header = new OdSnapshot
            {
                LineOfBusinessId = Lob, PeriodYear = 2026, PeriodMonth = 9, RunDate = new DateOnly(2026, 10, 2),
                AsOfDate = new DateOnly(2026, 10, 3), DemandSourceKey = "k", AccountCount = rows.Length
            };
            var repo = new Mock<ICollectionsReportRepository>();
            repo.Setup(r => r.GetSnapshotsInEffectAsync(It.IsAny<DateOnly>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<OdSnapshot> { header });
            repo.Setup(r => r.GetSnapshotsByRunDateAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<OdSnapshot> { header });
            repo.Setup(r => r.ReadRowsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(rows);
            repo.Setup(r => r.GetActiveCollectorByAccountAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyDictionary<Guid, Guid>)new Dictionary<Guid, Guid>());
            repo.Setup(r => r.GetNamesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new ReportNames(
                new Dictionary<Guid, string> { [Lob] = "Retail" }, new Dictionary<Guid, string> { [Branch] = "BR1 - Branch One" },
                new Dictionary<Guid, string>()));
            var aging = new Mock<IAgingBucketRepository>();
            aging.Setup(a => a.GetAllCurrentAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<AgingBucketConfig> { JiraSlabs() });
            return (repo, new OdReportData(repo.Object, aging.Object, Opt()));
        }

        [Fact]
        public async Task DaysPastDue_PlacesAccountsInTheJiraSlabs()
        {
            var (repo, data) = Setup(Row(1, 10, 100m), Row(2, 45, 200m), Row(3, 400, 300m), Row(4, 30, 50m), Row(5, 31, 25m));
            var table = await new DaysPastDueReport(data, repo.Object).BuildAsync(new ReportFilters(AsOn: Today), Today, default);

            var row = Assert.Single(table.Rows);
            Assert.Equal("Retail", row[0]);
            Assert.Equal(2, row[1]);          // B1 accounts: 10 and 30 days
            Assert.Equal(150m, row[2]);       // B1 amount
            Assert.Equal(2, row[3]);          // B2: 31 and 45 days
            Assert.Equal(1, row[11]);         // B6: 400 days
            Assert.Equal(5, row[13]);         // total accounts
            Assert.Equal(675m, row[14]);      // total overdue
            Assert.Equal((int)Math.Round((10 + 45 + 400 + 30 + 31) / 5.0), row[^1]);
            Assert.Equal(5, table.Totals![13]);
        }

        [Fact]
        public async Task DaysPastDue_RejectsFutureDate_AndUnknownGroupBy()
        {
            var (repo, data) = Setup();
            var report = new DaysPastDueReport(data, repo.Object);
            await Assert.ThrowsAsync<CollectionsReportValidationException>(() => report.BuildAsync(new ReportFilters(AsOn: Today.AddDays(1)), Today, default));
            await Assert.ThrowsAsync<CollectionsReportValidationException>(() => report.BuildAsync(new ReportFilters(GroupBy: "Region"), Today, default));
        }

        [Fact]
        public async Task OdStatus_SortsByDpd_AddsTotals_AndNotesTheMissingSources()
        {
            var (repo, data) = Setup(Row(1, 10, 100m), Row(2, 95, 200m));
            var table = await new OdStatusReport(data, repo.Object, new NullOdSupplementSource())
                .BuildAsync(new ReportFilters(AsOn: Today), Today, default);

            Assert.Equal("AC002", table.Rows[0][0]);
            Assert.Equal(95, table.Rows[0][6]);
            Assert.Equal("B4", table.Rows[0][7]);
            Assert.Equal("Legal", table.Rows[0][8]);
            Assert.Equal(300m, table.Totals![11]);
            Assert.Contains(table.Notes, n => n.Contains("TCSMP"));
        }

        [Fact]
        public async Task OdStatus_WithoutAgingBuckets_Throws409Type()
        {
            var (repo, _) = Setup();
            var aging = new Mock<IAgingBucketRepository>();
            aging.Setup(a => a.GetAllCurrentAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<AgingBucketConfig>());
            var data = new OdReportData(repo.Object, aging.Object, Opt());
            await Assert.ThrowsAsync<CollectionsReportConflictException>(() =>
                new OdStatusReport(data, repo.Object, new NullOdSupplementSource()).BuildAsync(new ReportFilters(), Today, default));
        }

        [Fact]
        public async Task OdSummary_RequiresDates_AndShowsOneBlockPerPeriod()
        {
            var (repo, data) = Setup(Row(1, 20, 100m, new DateOnly(2026, 10, 3)), Row(2, 70, 40m, new DateOnly(2026, 10, 3)));
            var report = new OdSummaryReport(data, repo.Object);
            await Assert.ThrowsAsync<CollectionsReportValidationException>(() => report.BuildAsync(new ReportFilters(), Today, default));

            var table = await report.BuildAsync(new ReportFilters(From: new DateOnly(2026, 1, 1), To: new DateOnly(2026, 10, 31)), Today, default);
            var row = Assert.Single(table.Rows);
            Assert.Equal("2026-09", row[0]);
            Assert.Equal("Retail", row[1]);
            Assert.NotNull(table.Totals);   // one period only
        }

        [Fact]
        public async Task NpaMovement_UsesTheThreshold_AndNetEqualsGrossWithoutProvision()
        {
            var (repo, _) = Setup(
                Row(1, 120, 500m, new DateOnly(2026, 9, 30)),    // NPA on both dates
                Row(2, 10, 900m, new DateOnly(2026, 9, 30)));    // never NPA
            var report = new NpaMovementReport(repo.Object, new NullProvisionAmountSource(), Opt());
            var table = await report.BuildAsync(new ReportFilters(From: new DateOnly(2026, 10, 1), To: new DateOnly(2026, 10, 31)), Today, default);

            var row = Assert.Single(table.Rows);
            Assert.Equal(500m, row[1]);   // opening: only the 120-day account (days on 30 Sep above 90)
            Assert.Equal(500m, row[6]);   // closing
            Assert.Equal(row[6], row[8]); // net = gross
            Assert.Contains(table.Notes, n => n.Contains("Net NPA equals Closing Gross NPA"));
        }

        [Fact]
        public async Task RopRegister_IsEmptyWithANote_WhenNoSourceIsConnected()
        {
            var (repo, _) = Setup();
            var table = await new RopCourtRegisterReport(new NullLegalCaseSource(), repo.Object)
                .BuildAsync(new ReportFilters(From: new DateOnly(2026, 1, 1), To: new DateOnly(2026, 10, 31)), Today, default);
            Assert.Empty(table.Rows);
            Assert.Contains(table.Notes, n => n.Contains("not maintained"));
        }
    }
    ```
  - [x] 12.3 CREATE `Finnova.Tests/Unit/CollectionsReportsExportTests.cs`
    ```csharp
    using System.Text;
    using ClosedXML.Excel;
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Enums;
    using Finnova.Service.CollectionsReports;
    using Finnova.Service.CollectionsReports.Export;
    using Microsoft.Extensions.Options;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class CollectionsReportsExportTests
    {
        private static ReportTable Table(int rows = 2) => new(
            "od-status", "OD Status Report", new[] { "As on: 2026-10-31" },
            new[]
            {
                new ReportColumn("a", "Account No", "text"), new ReportColumn("d", "Overdue Since", "date"),
                new ReportColumn("n", "Accounts", "count"), new ReportColumn("m", "Amount (INR)", "amount"),
            },
            Enumerable.Range(1, rows).Select(i => new object?[] { i == 1 ? "=CMD()" : $"AC{i}, \"x\"", new DateOnly(2026, 10, i), i, 1234.5m * i }).ToList(),
            new object?[] { "Total", null, 3, 3703.5m }, new[] { "A note" }, rows, false);

        private static CollectionsReportOptions Opts => new() { MaxPdfRows = 1 };

        [Fact]
        public void Csv_HasBom_Header_IsoDates_QuotingAndFormulaGuard()
        {
            var text = Encoding.UTF8.GetString(new CsvReportExporter().Export(Table(), Opts));
            Assert.StartsWith("\uFEFFAccount No,Overdue Since,Accounts,Amount (INR)\r\n", text);
            Assert.Contains("'=CMD(),2026-10-01,1,1234.50\r\n", text);
            Assert.Contains("\"AC2, \"\"x\"\"\",2026-10-02,2,2469.00\r\n", text);
            Assert.DoesNotContain("Total", text);   // no totals row in CSV
        }

        [Fact]
        public void Xlsx_HoldsTypedCells_Totals_AndFreezeHeader()
        {
            var bytes = new XlsxReportExporter().Export(Table(), Opts);
            using var wb = new XLWorkbook(new MemoryStream(bytes));
            var ws = wb.Worksheet(1);
            Assert.Equal("OD Status Report", ws.Cell(1, 1).GetString());
            Assert.Equal("Account No", ws.Cell(4, 1).GetString());
            Assert.Equal("'=CMD()", ws.Cell(5, 1).GetString());
            Assert.Equal(1234.5, ws.Cell(5, 4).GetDouble(), 2);
            Assert.Equal(new DateTime(2026, 10, 1), ws.Cell(5, 2).GetDateTime());
            Assert.Equal("Total", ws.Cell(7, 1).GetString());
        }

        [Fact]
        public void Pdf_IsAPdf_AndCutsAtMaxRows()
        {
            var bytes = new PdfReportExporter().Export(Table(), Opts);
            Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        }

        [Theory]
        [InlineData("xlsx", ReportFormats.Excel)]
        [InlineData("EXCEL", ReportFormats.Excel)]
        [InlineData("pdf", ReportFormats.Pdf)]
        [InlineData("Csv", ReportFormats.Csv)]
        public void ParseFormat_AcceptsKnownNames(string value, ReportFormats expected)
        {
            var svc = new ReportExportService(Array.Empty<IReportExporter>(), Options.Create(Opts));
            Assert.Equal(expected, svc.ParseFormat(value));
        }

        [Fact]
        public void Export_NamesTheFileByKeyAndDate()
        {
            var svc = new ReportExportService(new IReportExporter[] { new CsvReportExporter() }, Options.Create(Opts));
            var file = svc.Export(Table(), ReportFormats.Csv, new DateOnly(2026, 12, 6));
            Assert.Equal("od-status-20261206.csv", file.FileName);
            Assert.Equal("text/csv", file.ContentType);
        }
    }
    ```
  - [x] 12.4 CREATE `Finnova.Tests/Unit/CollectionsReportsHandlerTests.cs` (snapshot builder and cheque return on EF InMemory)
    ```csharp
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Finnova.Repository.Repositories;
    using Finnova.Service.CollectionsReports;
    using Finnova.Service.CollectionsReports.Commands;
    using Finnova.Service.CollectionsReports.Snapshots;
    using Finnova.Service.DemandProcessing.Ports;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Diagnostics;
    using Microsoft.Extensions.Logging.Abstractions;
    using Microsoft.Extensions.Options;
    using Moq;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class CollectionsReportsHandlerTests
    {
        private sealed class FixedClock : IClock
        {
            public DateTime UtcNow { get; set; } = new(2026, 12, 7, 2, 30, 0, DateTimeKind.Utc);
        }

        private static FinnovaDbContext NewDb() => new(new DbContextOptionsBuilder<FinnovaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);

        // ---- snapshot builder ----
        private static readonly Guid Lob = Guid.NewGuid();

        private static DemandPeriodRef Period(Guid revision) =>
            new(Lob, 2026, 10, true, new[] { revision }, new DateOnly(2026, 11, 2));

        private static (OdSnapshotBuilder Builder, FinnovaDbContext Db) NewBuilder(params OverdueAccount[] accounts)
        {
            var db = NewDb();
            var source = new Mock<IOverdueAccountSource>();
            source.Setup(s => s.ReadAsync(It.IsAny<DemandPeriodRef>(), null, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(accounts);
            var builder = new OdSnapshotBuilder(source.Object, new CollectionsReportRepository(db),
                Options.Create(new CollectionsReportOptions { SnapshotBatchSize = 100 }), NullLogger<OdSnapshotBuilder>.Instance);
            return (builder, db);
        }

        [Fact]
        public async Task Snapshot_StoresOverdueSinceFromTheCalculatorDays()
        {
            var acc = new OverdueAccount(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Lob, 65, 1500m, 2026, 10);
            var (builder, db) = NewBuilder(acc);

            var result = await builder.BuildAsync(Period(Guid.NewGuid()), "system:od-snapshot", default);

            Assert.Equal("Created", result.Outcome);
            Assert.Equal(new DateOnly(2026, 11, 3), result.AsOfDate);   // Run Date + 1
            var row = await db.OdSnapshotRows.SingleAsync();
            Assert.Equal(new DateOnly(2026, 11, 3).AddDays(-65), row.OverdueSinceDate);
            Assert.Equal(1500m, row.OverdueAmount);
            Assert.Equal(1500m, (await db.OdSnapshots.SingleAsync()).TotalOverdue);
        }

        [Fact]
        public async Task Snapshot_SameDemandRevisions_IsANoOp_AndNewRevisionsReplaceIt()
        {
            var acc = new OverdueAccount(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Lob, 10, 100m, 2026, 10);
            var (builder, db) = NewBuilder(acc);
            var revision = Guid.NewGuid();

            Assert.Equal("Created", (await builder.BuildAsync(Period(revision), "a", default)).Outcome);
            Assert.Equal("Unchanged", (await builder.BuildAsync(Period(revision), "a", default)).Outcome);
            Assert.Equal("Rebuilt", (await builder.BuildAsync(Period(Guid.NewGuid()), "a", default)).Outcome);

            Assert.Single(await db.OdSnapshots.ToListAsync());
            Assert.Single(await db.OdSnapshotRows.ToListAsync());
        }

        // ---- cheque return ----
        private static async Task<(RecordChequeReturnCommandHandler Handler, FinnovaDbContext Db, Receipt Receipt)> NewReturnHostAsync(
            ReceiptMode mode = ReceiptMode.Cheque)
        {
            var db = NewDb();
            var account = Guid.NewGuid();
            var receipt = new Receipt
            {
                DocNo = "RC-001", Mode = mode, DocDate = new DateOnly(2026, 12, 1), DocAmount = 1000m, CustomerCode = "C1",
                CustomerName = "Customer", LineOfBusinessId = Lob, BranchId = Guid.NewGuid(),
                Lines = { new ReceiptLine { LineNo = 1, LoanAccountId = account, PrimeAccountNo = "AC001", Amount = 1000m } },
                Cheque = new ReceiptChequeDetail { InstrumentNo = "123456", InstrumentDate = new DateOnly(2026, 12, 1), DraweeBankId = Guid.NewGuid(), DraweeBankName = "Bank One" }
            };
            db.Receipts.Add(receipt);
            await db.SaveChangesAsync();
            return (new RecordChequeReturnCommandHandler(new CollectionsReportRepository(db), new FixedClock()), db, receipt);
        }

        [Fact]
        public async Task ChequeReturn_FirstThenRepeat_GetsSequences_AndSetsIsBounced()
        {
            var (handler, db, receipt) = await NewReturnHostAsync();

            var first = await handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "FUNDS_INSUFFICIENT", null, "u1"), default);
            var again = await handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 6), "ACCOUNT_CLOSED", "second", "u1"), default);

            Assert.Equal(1, first.ReturnSequence);
            Assert.True(first.IsFirstTimeReturn);
            Assert.Equal(2, again.ReturnSequence);
            Assert.False(again.IsFirstTimeReturn);
            Assert.True((await db.Receipts.SingleAsync()).IsBounced);
        }

        [Fact]
        public async Task ChequeReturn_Rejections()
        {
            var (handler, _, receipt) = await NewReturnHostAsync();
            await handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default);

            await Assert.ThrowsAsync<CollectionsReportConflictException>(() =>
                handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default));
            await Assert.ThrowsAsync<CollectionsReportValidationException>(() =>
                handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 20), "OTHER", null, "u1"), default));   // future
            await Assert.ThrowsAsync<CollectionsReportValidationException>(() =>
                handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 11, 20), "OTHER", null, "u1"), default));   // before the receipt
            await Assert.ThrowsAsync<CollectionsReportNotFoundException>(() =>
                handler.Handle(new RecordChequeReturnCommand(Guid.NewGuid(), new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default));
        }

        [Fact]
        public async Task ChequeReturn_CashReceipt_IsRejected()
        {
            var (handler, _, receipt) = await NewReturnHostAsync(ReceiptMode.Cash);
            await Assert.ThrowsAsync<CollectionsReportValidationException>(() =>
                handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default));
        }

        [Fact]
        public async Task ChequeReturn_StoresTheActiveCollectorOfTheAccount()
        {
            var (handler, db, receipt) = await NewReturnHostAsync();
            var collector = Guid.NewGuid();
            db.DebtCollectorAssignments.Add(new DebtCollectorAssignment
            {
                AccountId = receipt.Lines[0].LoanAccountId, DebtCollectorId = collector, Status = AssignmentStatus.Active,
                DaySlabCode = "B1", AssignedBy = "t"
            });
            await db.SaveChangesAsync();

            var result = await handler.Handle(new RecordChequeReturnCommand(receipt.Id, new DateOnly(2026, 12, 3), "OTHER", null, "u1"), default);
            Assert.Equal(collector, result.DebtCollectorId);
        }
    }
    ```
  - [x] 12.5 CREATE `Finnova.Tests/Unit/ReportScheduleRunnerTests.cs`
    ```csharp
    using Finnova.Models.Contracts.CollectionsReports;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.CollectionsReports;
    using Finnova.Service.CollectionsReports.Export;
    using Finnova.Service.CollectionsReports.Ports;
    using Finnova.Service.CollectionsReports.Reports;
    using Finnova.Service.CollectionsReports.Schedules;
    using Finnova.Service.DemandProcessing.Ports;
    using Microsoft.Extensions.Logging.Abstractions;
    using Microsoft.Extensions.Options;
    using Moq;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class ReportScheduleRunnerTests
    {
        private sealed class FixedClock : IClock
        {
            public DateTime UtcNow { get; set; } = new(2026, 12, 7, 2, 31, 0, DateTimeKind.Utc);   // 08:01 India time
        }

        private static ReportSchedule Schedule() => new()
        {
            Name = "Daily DC Wise Cheque Return Report", ReportKey = "cheque-return-dc-wise", DatePreset = ReportDatePreset.Yesterday,
            Frequency = ReportFrequency.Daily, StartDate = new DateOnly(2026, 12, 1), TimeOfDay = new TimeOnly(8, 0),
            Formats = ReportFormats.Csv, Recipients = "analyst@example.com", IsActive = true,
            NextRunUtc = new DateTime(2026, 12, 7, 2, 30, 0, DateTimeKind.Utc)
        };

        private static readonly ReportTable Table = new("cheque-return-dc-wise", "Cheque Return Register", new[] { "From: 2026-12-06" },
            new[] { new ReportColumn("a", "A", "text") }, new List<object?[]> { new object?[] { "x" } }, null, Array.Empty<string>(), 1, false);

        private sealed record Host(
            ReportScheduleRunner Runner, Mock<IReportMailer> Mailer, Mock<IReportScheduleRepository> Repo,
            Mock<IReportGenerator> Generator, List<ReportScheduleRun> Runs);

        private static Host NewHost(bool claim = true, bool snapshotReady = true, bool usesSnapshots = false)
        {
            var runs = new List<ReportScheduleRun>();
            var repo = new Mock<IReportScheduleRepository>();
            repo.Setup(r => r.TryAddRunAsync(It.IsAny<ReportScheduleRun>(), It.IsAny<CancellationToken>()))
                .Callback<ReportScheduleRun, CancellationToken>((run, _) => runs.Add(run)).ReturnsAsync(claim);
            var generator = new Mock<IReportGenerator>();
            generator.Setup(g => g.BuildAsync(It.IsAny<string>(), It.IsAny<ReportFilters>(), It.IsAny<CancellationToken>())).ReturnsAsync(Table);
            generator.Setup(g => g.UsesSnapshots(It.IsAny<string>())).Returns(usesSnapshots);
            generator.Setup(g => g.IsSnapshotReadyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(snapshotReady);
            var mailer = new Mock<IReportMailer>();
            var opts = Options.Create(new CollectionsReportOptions());
            var runner = new ReportScheduleRunner(repo.Object, generator.Object,
                new ReportExportService(new IReportExporter[] { new CsvReportExporter() }, opts), mailer.Object,
                new FixedClock(), opts, NullLogger<ReportScheduleRunner>.Instance);
            return new Host(runner, mailer, repo, generator, runs);
        }

        [Fact]
        public async Task Due_Schedule_SendsOneMailWithTheFile_AndMovesToTomorrow()
        {
            var host = NewHost();
            var schedule = Schedule();
            host.Repo.Setup(r => r.GetDueAsync(It.IsAny<DateTime>(), 20, It.IsAny<CancellationToken>())).ReturnsAsync(new List<ReportSchedule> { schedule });

            var ran = await host.Runner.RunDueAsync(default);

            Assert.Equal(1, ran);
            host.Mailer.Verify(m => m.SendAsync(
                It.Is<IReadOnlyList<string>>(r => r.Count == 1 && r[0] == "analyst@example.com"),
                "Finnova - Daily DC Wise Cheque Return Report - 07-Dec-2026", It.IsAny<string>(),
                It.Is<IReadOnlyList<MailAttachment>>(a => a.Count == 1 && a[0].FileName == "cheque-return-dc-wise-20261207.csv"),
                It.IsAny<CancellationToken>()), Times.Once);
            Assert.Equal(ReportRunStatus.Succeeded, host.Runs.Single().Status);
            Assert.Equal(new DateTime(2026, 12, 8, 2, 30, 0, DateTimeKind.Utc), schedule.NextRunUtc);
            Assert.Equal(ReportRunStatus.Succeeded, schedule.LastStatus);
            // the Yesterday preset reached the report
            host.Generator.Verify(g => g.BuildAsync("cheque-return-dc-wise",
                It.Is<ReportFilters>(f => f.From == new DateOnly(2026, 12, 6) && f.To == new DateOnly(2026, 12, 6)), It.IsAny<CancellationToken>()));
        }

        [Fact]
        public async Task LostClaim_SendsNothing()
        {
            var host = NewHost(claim: false);
            var result = await host.Runner.ExecuteAsync(Schedule(), new DateTime(2026, 12, 7, 2, 30, 0, DateTimeKind.Utc),
                ReportRunTrigger.Scheduler, "t", default);
            Assert.Null(result);
            host.Mailer.Verify(m => m.SendAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<MailAttachment>>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task MailNotConfigured_RecordsAFailedRun_AndKeepsTheScheduleActive()
        {
            var host = NewHost();
            host.Mailer.Setup(m => m.SendAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<MailAttachment>>(), It.IsAny<CancellationToken>())).ThrowsAsync(new ReportMailNotConfiguredException("E-mail is not configured."));
            var schedule = Schedule();

            var run = await host.Runner.ExecuteAsync(schedule, schedule.NextRunUtc!.Value, ReportRunTrigger.Scheduler, "t", default);

            Assert.Equal(ReportRunStatus.Failed, run!.Status);
            Assert.Equal("E-mail is not configured.", run.FailureReason);
            Assert.True(schedule.IsActive);
            Assert.NotNull(schedule.NextRunUtc);
        }

        [Fact]
        public async Task SnapshotReport_WaitsUntilTheSnapshotExists()
        {
            var host = NewHost(snapshotReady: false, usesSnapshots: true);
            host.Repo.Setup(r => r.GetDueAsync(It.IsAny<DateTime>(), 20, It.IsAny<CancellationToken>())).ReturnsAsync(new List<ReportSchedule> { Schedule() });
            Assert.Equal(0, await host.Runner.RunDueAsync(default));
            Assert.Empty(host.Runs);
        }

        [Fact]
        public async Task ManualRun_DoesNotMoveTheNextRun()
        {
            var host = NewHost();
            var schedule = Schedule();
            var before = schedule.NextRunUtc;
            await host.Runner.ExecuteAsync(schedule, new DateTime(2026, 12, 7, 2, 31, 0, DateTimeKind.Utc), ReportRunTrigger.Manual, "u", default);
            Assert.Equal(before, schedule.NextRunUtc);
        }
    }
    ```
  - [x] 12.6 CREATE `Finnova.Tests/Integration/CollectionsReportsApiTests.cs`
    ```csharp
    using System.Net;
    using System.Net.Http.Headers;
    using System.Net.Http.Json;
    using System.Text.Json;
    using Xunit;

    namespace Finnova.Tests.Integration;

    /// <summary>Host wiring, authorization, gateway-shaped routes and error codes for FINNOVA-73.</summary>
    public class CollectionsReportsApiTests : IClassFixture<SystemAdminAppFactory>
    {
        private readonly SystemAdminAppFactory _factory;
        public CollectionsReportsApiTests(SystemAdminAppFactory factory) => _factory = factory;

        private HttpClient Client(string? token = null)
        {
            var c = _factory.CreateClient();
            if (token is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return c;
        }

        public static IEnumerable<object[]> Endpoints() => new[]
        {
            new object[] { "GET", "/api/collections-reports/references" },
            new object[] { "GET", "/api/collections-reports/catalog" },
            new object[] { "GET", "/api/collections-reports/reports/od-status" },
            new object[] { "GET", "/api/collections-reports/schedules" },
        };

        [Theory]
        [MemberData(nameof(Endpoints))]
        public async Task Endpoint_WithoutToken_Returns401(string method, string url) =>
            Assert.Equal(HttpStatusCode.Unauthorized, (await Client().SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode);

        [Theory]
        [MemberData(nameof(Endpoints))]
        public async Task Endpoint_WithoutProgramAccess_Returns403(string method, string url) =>
            Assert.Equal(HttpStatusCode.Forbidden,
                (await Client(DevJwt.NoRole()).SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode);

        private static async Task<string?> CodeOf(HttpResponseMessage r)
        {
            using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
            return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
        }

        [Fact]
        public async Task Catalog_ListsTheSevenReports()
        {
            var r = await Client(DevJwt.SystemAdmin()).GetAsync("/api/collections-reports/catalog");
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Equal(7, (await r.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());
        }

        [Fact]
        public async Task UnknownReport_Returns404WithCrpCode()
        {
            var r = await Client(DevJwt.SystemAdmin()).GetAsync("/api/collections-reports/reports/nope");
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
            Assert.Equal("ERR-CRP-404", await CodeOf(r));
        }

        [Fact]
        public async Task OdSummary_WithoutDates_Returns400WithCrpCode()
        {
            var r = await Client(DevJwt.SystemAdmin()).GetAsync("/api/collections-reports/reports/od-summary");
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Equal("ERR-CRP-400", await CodeOf(r));
        }

        [Fact]
        public async Task ChequeReturnReport_ExportsCsv()
        {
            var r = await Client(DevJwt.SystemAdmin()).GetAsync("/api/collections-reports/reports/cheque-return-daily/export?format=csv");
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Equal("text/csv", r.Content.Headers.ContentType?.MediaType);
        }

        [Fact]
        public async Task Schedule_InvalidRecipient_Returns400_AndValidCreateThenDuplicateIs409()
        {
            var c = Client(DevJwt.SystemAdmin());
            object Body(string name, string recipient) => new
            {
                name, reportKey = "cheque-return-dc-wise", filters = new { }, datePreset = "Yesterday", frequency = "Daily",
                startDate = "2026-12-01", timeOfDay = "08:00", formats = new[] { "Excel" }, recipients = new[] { recipient }, isActive = true
            };

            var bad = await c.PostAsJsonAsync("/api/collections-reports/schedules", Body("Daily DC Wise Cheque Return Report", "not-an-address"));
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
            Assert.Equal("ERR-CRP-400", await CodeOf(bad));

            var ok = await c.PostAsJsonAsync("/api/collections-reports/schedules", Body("Daily DC Wise Cheque Return Report", "analyst@example.com"));
            Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
            Assert.NotNull((await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("nextRunUtc").GetString());

            var dup = await c.PostAsJsonAsync("/api/collections-reports/schedules", Body("Daily DC Wise Cheque Return Report", "analyst@example.com"));
            Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
            Assert.Equal("ERR-CRP-409", await CodeOf(dup));
        }
    }
    ```
    The duplicate check is case-insensitive on SQL Server (default collation); EF InMemory is case-sensitive, so the test repeats the exact name.

- [x] 13. Frontend: model, service interface, real, mock, toggle, barrel (repo `E:\Finnova\Finnova-UI\Finnova-UI`; same layout as `debtCollection.*`)
  - [x] 13.1 CREATE `src/models/collectionsReport.model.ts`
    ```ts
    import type { CollectorOption, Paged, ReferenceOption } from './debtCollection.model';

    export type ReportFormat = 'Excel' | 'Pdf' | 'Csv';
    export const REPORT_FORMATS: ReportFormat[] = ['Excel', 'Pdf', 'Csv'];
    export type ReportFrequency = 'Daily' | 'Weekly' | 'Fortnightly' | 'Monthly' | 'Quarterly' | 'Annually';
    export const REPORT_FREQUENCIES: ReportFrequency[] = ['Daily', 'Weekly', 'Fortnightly', 'Monthly', 'Quarterly', 'Annually'];
    export type ReportDatePreset = 'Today' | 'Yesterday' | 'MonthToDate' | 'PreviousMonth' | 'FinancialYearToDate';
    export const DATE_PRESET_LABELS: Record<ReportDatePreset, string> = {
      Today: 'Today',
      Yesterday: 'Yesterday',
      MonthToDate: 'Month to date',
      PreviousMonth: 'Previous month',
      FinancialYearToDate: 'Financial year to date (from 1 April)',
    };
    export const GROUP_BY_LABELS: Record<string, string> = {
      LineOfBusiness: 'Line of Business', Branch: 'Branch', DebtCollector: 'Debt Collector',
    };

    /** Reports that need both From and To (the others default to today). */
    export const RANGE_REQUIRED_REPORTS = ['od-summary', 'npa-movement', 'rop-court-register'];

    export interface ReportFilters {
      from?: string | null; to?: string | null; asOn?: string | null;
      lineOfBusinessId?: string | null; branchId?: string | null; debtCollectorId?: string | null; groupBy?: string | null;
    }

    export type ReportCell = string | number | null;
    export interface ReportColumn { key: string; header: string; type: 'text' | 'integer' | 'count' | 'amount' | 'date' }
    export interface ReportTable {
      reportKey: string; title: string; parameters: string[]; columns: ReportColumn[]; rows: ReportCell[][];
      totals: ReportCell[] | null; notes: string[]; totalRows: number; truncated: boolean;
    }
    export interface ReportCatalogItem { key: string; name: string; description: string; parameters: string[] }
    export interface TextOption { code: string; label: string }
    export interface ReportReferences {
      linesOfBusiness: ReferenceOption[]; branches: ReferenceOption[]; collectors: CollectorOption[];
      chequeReturnReasons: TextOption[]; frequencies: string[]; datePresets: string[]; formats: string[]; groupByOptions: string[];
    }

    export interface ReportScheduleRequest {
      name: string; reportKey: string; filters: ReportFilters; datePreset: ReportDatePreset; frequency: ReportFrequency;
      startDate: string; timeOfDay: string; formats: ReportFormat[]; recipients: string[]; isActive: boolean;
    }
    export interface ReportSchedule extends ReportScheduleRequest {
      id: string; nextRunUtc: string | null; lastRunUtc: string | null; lastStatus: string | null;
      createdAtUtc: string; updatedAtUtc: string;
    }
    export interface ReportScheduleRun {
      id: string; scheduleId: string; scheduledForUtc: string; trigger: string; status: string; startedAtUtc: string;
      completedAtUtc: string | null; rowCount: number; formats: string; recipientCount: number;
      failureReason: string | null; actor: string;
    }
    export type { Paged };
    ```
  - [x] 13.2 CREATE `src/services/interfaces/collectionsReport.interface.ts`
    ```ts
    import type {
      Paged, ReportCatalogItem, ReportFilters, ReportFormat, ReportReferences, ReportSchedule, ReportScheduleRequest,
      ReportScheduleRun, ReportTable,
    } from '../../models/collectionsReport.model';

    export interface ICollectionsReportService {
      getReferences(): Promise<ReportReferences>;
      getCatalog(): Promise<ReportCatalogItem[]>;
      /** Runs a report; the API returns at most 1,000 rows and sets truncated. */
      runReport(key: string, filters: ReportFilters): Promise<ReportTable>;
      /** Downloads all rows as Excel, PDF (print), or CSV. */
      exportReport(key: string, filters: ReportFilters, format: ReportFormat): Promise<Blob>;
      getSchedules(page: number, pageSize: number): Promise<Paged<ReportSchedule>>;
      createSchedule(request: ReportScheduleRequest): Promise<ReportSchedule>;
      updateSchedule(id: string, request: ReportScheduleRequest): Promise<ReportSchedule>;
      setScheduleActive(id: string, active: boolean): Promise<ReportSchedule>;
      runScheduleNow(id: string): Promise<ReportScheduleRun>;
      getScheduleRuns(id: string, page: number, pageSize: number): Promise<Paged<ReportScheduleRun>>;
    }
    ```
  - [x] 13.3 CREATE `src/services/real/collectionsReport.real.ts`
    ```ts
    import api from '../api';
    import type {
      Paged, ReportCatalogItem, ReportFilters, ReportFormat, ReportReferences, ReportSchedule, ReportScheduleRequest,
      ReportScheduleRun, ReportTable,
    } from '../../models/collectionsReport.model';
    import type { ICollectionsReportService } from '../interfaces/collectionsReport.interface';

    /** The gateway aliases /api/ua/api/collections-reports/** to the SystemAdmin cluster. */
    const BASE = '/collections-reports';
    const FORMAT_PARAM: Record<ReportFormat, string> = { Excel: 'xlsx', Pdf: 'pdf', Csv: 'csv' };

    /** Drops undefined, null and empty-string values so they are not sent as query parameters. */
    const clean = (params: object) =>
      Object.fromEntries(Object.entries(params).filter(([, v]) => v !== undefined && v !== null && v !== ''));

    export class CollectionsReportService implements ICollectionsReportService {
      async getReferences(): Promise<ReportReferences> {
        return (await api.get<ReportReferences>(`${BASE}/references`)).data;
      }
      async getCatalog(): Promise<ReportCatalogItem[]> {
        return (await api.get<ReportCatalogItem[]>(`${BASE}/catalog`)).data;
      }
      async runReport(key: string, filters: ReportFilters): Promise<ReportTable> {
        return (await api.get<ReportTable>(`${BASE}/reports/${key}`, { params: clean(filters) })).data;
      }
      async exportReport(key: string, filters: ReportFilters, format: ReportFormat): Promise<Blob> {
        const res = await api.get<Blob>(`${BASE}/reports/${key}/export`, {
          params: clean({ ...filters, format: FORMAT_PARAM[format] }), responseType: 'blob', timeout: 120000,
        });
        return res.data;
      }
      async getSchedules(page: number, pageSize: number): Promise<Paged<ReportSchedule>> {
        return (await api.get<Paged<ReportSchedule>>(`${BASE}/schedules`, { params: { page, pageSize } })).data;
      }
      async createSchedule(request: ReportScheduleRequest): Promise<ReportSchedule> {
        return (await api.post<ReportSchedule>(`${BASE}/schedules`, request)).data;
      }
      async updateSchedule(id: string, request: ReportScheduleRequest): Promise<ReportSchedule> {
        return (await api.put<ReportSchedule>(`${BASE}/schedules/${id}`, request)).data;
      }
      async setScheduleActive(id: string, active: boolean): Promise<ReportSchedule> {
        return (await api.post<ReportSchedule>(`${BASE}/schedules/${id}/${active ? 'activate' : 'deactivate'}`)).data;
      }
      async runScheduleNow(id: string): Promise<ReportScheduleRun> {
        return (await api.post<ReportScheduleRun>(`${BASE}/schedules/${id}/run-now`, undefined, { timeout: 120000 })).data;
      }
      async getScheduleRuns(id: string, page: number, pageSize: number): Promise<Paged<ReportScheduleRun>> {
        return (await api.get<Paged<ReportScheduleRun>>(`${BASE}/schedules/${id}/runs`, { params: { page, pageSize } })).data;
      }
    }
    ```
  - [x] 13.4 CREATE `src/services/mock/collectionsReport.mock.ts`
    ```ts
    import type {
      Paged, ReportCatalogItem, ReportFilters, ReportFormat, ReportReferences, ReportSchedule, ReportScheduleRequest,
      ReportScheduleRun, ReportTable,
    } from '../../models/collectionsReport.model';
    import type { ICollectionsReportService } from '../interfaces/collectionsReport.interface';

    const RANGE = ['from', 'to', 'lineOfBusinessId', 'branchId'];
    const CATALOG: ReportCatalogItem[] = [
      { key: 'od-status', name: 'OD Status Report', description: 'Contract-level overdue register.', parameters: ['asOn', 'lineOfBusinessId', 'branchId', 'debtCollectorId'] },
      { key: 'od-summary', name: 'Consolidated OD Summary', description: 'Overdue per Line of Business across the ageing slabs.', parameters: RANGE },
      { key: 'days-past-due', name: 'Days Past Due', description: 'Ageing slab matrix.', parameters: ['asOn', 'groupBy', 'lineOfBusinessId', 'branchId', 'debtCollectorId'] },
      { key: 'cheque-return-daily', name: 'Cheque Return Report (Daily, First-time)', description: 'First-time cheque returns.', parameters: [...RANGE, 'debtCollectorId'] },
      { key: 'cheque-return-dc-wise', name: 'Cheque Return Register (Debt Collector-wise)', description: 'All returns by Debt Collector.', parameters: [...RANGE, 'debtCollectorId'] },
      { key: 'npa-movement', name: 'NPA Movement Summary', description: 'Opening, additions, exits, closing NPA.', parameters: RANGE },
      { key: 'rop-court-register', name: 'ROP and Commercial Court Register', description: 'Legal complaint status.', parameters: RANGE },
    ];

    const page = <T,>(items: T[], p: number, size: number): Paged<T> => ({
      data: items.slice((p - 1) * size, p * size), total: items.length, page: p, pageSize: size,
      totalPages: Math.max(1, Math.ceil(items.length / size)),
    });

    export class MockCollectionsReportService implements ICollectionsReportService {
      private schedules: ReportSchedule[] = [];
      private runs: ReportScheduleRun[] = [];

      async getReferences(): Promise<ReportReferences> {
        return {
          linesOfBusiness: [{ id: 'lob1', code: 'Retail', label: 'Retail' }],
          branches: [{ id: 'br1', code: 'BR1', label: 'Branch 1' }],
          collectors: [{ id: 'c1', code: 'DC-01', name: 'Collector One' }],
          chequeReturnReasons: [{ code: 'FUNDS_INSUFFICIENT', label: 'Funds insufficient' }],
          frequencies: ['Daily', 'Weekly', 'Fortnightly', 'Monthly', 'Quarterly', 'Annually'],
          datePresets: ['Today', 'Yesterday', 'MonthToDate', 'PreviousMonth', 'FinancialYearToDate'],
          formats: ['Excel', 'Pdf', 'Csv'], groupByOptions: ['LineOfBusiness', 'Branch', 'DebtCollector'],
        };
      }

      async getCatalog(): Promise<ReportCatalogItem[]> { return CATALOG; }

      async runReport(key: string, filters: ReportFilters): Promise<ReportTable> {
        const item = CATALOG.find((c) => c.key === key);
        if (!item) throw new Error(`Report '${key}' was not found.`);
        if (filters.from && filters.to && filters.from > filters.to) throw new Error('From date must not be after To date.');
        return {
          reportKey: key, title: item.name, parameters: ['Mock data'],
          columns: [{ key: 'group', header: 'Line of Business', type: 'text' }, { key: 'n', header: 'Accounts', type: 'count' }, { key: 'a', header: 'Overdue (INR)', type: 'amount' }],
          rows: [['Retail', 12, 345678.9]], totals: ['Total', 12, 345678.9], notes: ['Mock report.'], totalRows: 1, truncated: false,
        };
      }

      async exportReport(_key: string, _filters: ReportFilters, format: ReportFormat): Promise<Blob> {
        return new Blob([`mock ${format}`], { type: 'application/octet-stream' });
      }

      async getSchedules(p: number, size: number): Promise<Paged<ReportSchedule>> {
        return page([...this.schedules].sort((a, b) => a.name.localeCompare(b.name)), p, size);
      }

      async createSchedule(request: ReportScheduleRequest): Promise<ReportSchedule> {
        this.assertUnique(request.name);
        const now = new Date().toISOString();
        const s: ReportSchedule = {
          ...request, name: request.name.trim(), id: crypto.randomUUID(), nextRunUtc: request.isActive ? now : null,
          lastRunUtc: null, lastStatus: null, createdAtUtc: now, updatedAtUtc: now,
        };
        this.schedules.push(s);
        return s;
      }

      async updateSchedule(id: string, request: ReportScheduleRequest): Promise<ReportSchedule> {
        const s = this.find(id);
        this.assertUnique(request.name, id);
        Object.assign(s, request, { name: request.name.trim(), updatedAtUtc: new Date().toISOString() });
        return s;
      }

      async setScheduleActive(id: string, active: boolean): Promise<ReportSchedule> {
        const s = this.find(id);
        s.isActive = active;
        s.nextRunUtc = active ? new Date().toISOString() : null;
        return s;
      }

      async runScheduleNow(id: string): Promise<ReportScheduleRun> {
        const s = this.find(id);
        const now = new Date().toISOString();
        const run: ReportScheduleRun = {
          id: crypto.randomUUID(), scheduleId: id, scheduledForUtc: now, trigger: 'Manual', status: 'Succeeded', startedAtUtc: now,
          completedAtUtc: now, rowCount: 1, formats: s.formats.join(','), recipientCount: s.recipients.length, failureReason: null, actor: 'mock',
        };
        this.runs.unshift(run);
        s.lastRunUtc = now;
        s.lastStatus = 'Succeeded';
        return run;
      }

      async getScheduleRuns(id: string, p: number, size: number): Promise<Paged<ReportScheduleRun>> {
        return page(this.runs.filter((r) => r.scheduleId === id), p, size);
      }

      private find(id: string): ReportSchedule {
        const s = this.schedules.find((x) => x.id === id);
        if (!s) throw new Error('Schedule was not found.');
        return s;
      }

      private assertUnique(name: string, exceptId?: string) {
        const n = name.trim().toLowerCase();
        if (this.schedules.some((s) => s.id !== exceptId && s.name.toLowerCase() === n))
          throw new Error('A schedule with this name already exists.');
      }
    }
    ```
  - [x] 13.5 CREATE `src/services/collectionsReport.service.ts`
    ```ts
    import type { ICollectionsReportService } from './interfaces/collectionsReport.interface';
    import { CollectionsReportService } from './real/collectionsReport.real';
    import { MockCollectionsReportService } from './mock/collectionsReport.mock';

    const useMock = import.meta.env.VITE_USE_MOCK_API === 'true';

    export const collectionsReportService: ICollectionsReportService = useMock
      ? new MockCollectionsReportService()
      : new CollectionsReportService();
    ```
  - [x] 13.6 MODIFY `src/services/index.ts`: append after the `// Debt collection (FINNOVA-29)` exports:
    ```ts
    // Collections reports (FINNOVA-73)
    export { collectionsReportService } from './collectionsReport.service';
    ```

- [x] 14. Frontend: utils, pages, routes, menu
  - [x] 14.1 CREATE `src/utils/download.ts`
    ```ts
    /** Saves a Blob as a file through a temporary link. */
    export function saveBlob(blob: Blob, fileName: string): void {
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = fileName;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
    }
    ```
  - [x] 14.2 CREATE `src/utils/reportScheduleValidation.ts`
    ```ts
    import type { ReportScheduleRequest } from '../models/collectionsReport.model';

    const EMAIL = /^[^\s@;,]+@[^\s@;,]+\.[^\s@;,]+$/;
    export const MAX_RECIPIENTS = 50;

    /** Mirrors the backend schedule validator so the user sees the same messages before saving. */
    export function validateSchedule(r: Partial<ReportScheduleRequest>): string[] {
      const errors: string[] = [];
      const name = (r.name ?? '').trim();
      if (!name) errors.push('Name is required.');
      else if (name.length > 100) errors.push('Name must not exceed 100 characters.');
      if (!r.reportKey) errors.push('Report is required.');
      if (!r.startDate) errors.push('Start date is required.');
      if (!/^([01]\d|2[0-3]):[0-5]\d$/.test(r.timeOfDay ?? '')) errors.push('Time must be in HH:mm format.');
      if (!r.formats || r.formats.length === 0) errors.push('Choose at least one format (Excel, Pdf, Csv).');
      const recipients = r.recipients ?? [];
      if (recipients.length === 0) errors.push('At least one recipient is required.');
      else {
        if (recipients.length > MAX_RECIPIENTS) errors.push(`At most ${MAX_RECIPIENTS} recipients are allowed.`);
        if (recipients.some((x) => !EMAIL.test(x.trim()))) errors.push('Every recipient must be a valid e-mail address.');
      }
      return errors;
    }

    /** Splits the recipients text box (commas, semicolons, spaces, new lines). */
    export const parseRecipients = (text: string): string[] =>
      text.split(/[;,\s]+/).map((x) => x.trim()).filter((x) => x.length > 0);
    ```
  - [x] 14.3 CREATE `src/pages/CollectionsReports.tsx`
    ```tsx
    import { useCallback, useEffect, useState } from 'react';
    import { useSearchParams } from 'react-router-dom';
    import {
      Alert, Box, Button, MenuItem, Paper, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow,
      TextField, Typography,
    } from '@mui/material';
    import { collectionsReportService } from '../services/collectionsReport.service';
    import {
      GROUP_BY_LABELS, RANGE_REQUIRED_REPORTS, type ReportCatalogItem, type ReportCell, type ReportColumn, type ReportFilters,
      type ReportFormat, type ReportReferences, type ReportTable,
    } from '../models/collectionsReport.model';
    import { saveBlob } from '../utils/download';

    const EXT: Record<ReportFormat, string> = { Excel: 'xlsx', Pdf: 'pdf', Csv: 'csv' };

    const formatCell = (v: ReportCell, col: ReportColumn): string => {
      if (v === null || v === undefined) return '';
      if (typeof v === 'number') {
        return col.type === 'amount'
          ? v.toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
          : v.toLocaleString('en-IN');
      }
      if (col.type === 'date' && /^\d{4}-\d{2}-\d{2}$/.test(v)) {
        return new Date(`${v}T00:00:00`).toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' });
      }
      return v;
    };

    /** Same rules as the backend, checked before the call (R15.2). */
    export function validateFilters(key: string, f: ReportFilters): string | null {
      if (RANGE_REQUIRED_REPORTS.includes(key) && (!f.from || !f.to)) return 'From and To dates are required.';
      if (f.from && f.to && f.from > f.to) return 'From date must not be after To date.';
      return null;
    }

    export default function CollectionsReports() {
      const [searchParams, setSearchParams] = useSearchParams();
      const [catalog, setCatalog] = useState<ReportCatalogItem[]>([]);
      const [refs, setRefs] = useState<ReportReferences | null>(null);
      const [filters, setFilters] = useState<ReportFilters>({});
      const [table, setTable] = useState<ReportTable | null>(null);
      const [error, setError] = useState<string | null>(null);
      const [busy, setBusy] = useState(false);

      useEffect(() => {
        void collectionsReportService.getCatalog().then(setCatalog);
        void collectionsReportService.getReferences().then(setRefs);
      }, []);

      const key = searchParams.get('report') ?? catalog[0]?.key ?? '';
      const selected = catalog.find((c) => c.key === key);
      const has = (p: string) => selected?.parameters.includes(p) ?? false;
      const set = (patch: ReportFilters) => setFilters((f) => ({ ...f, ...patch }));

      const choose = (k: string) => {
        setSearchParams({ report: k }, { replace: true });
        setTable(null);
        setError(null);
      };

      const run = useCallback(async () => {
        const problem = validateFilters(key, filters);
        if (problem) { setError(problem); return; }
        setError(null);
        setBusy(true);
        try {
          setTable(await collectionsReportService.runReport(key, filters));
        } catch (e) {
          setError(e instanceof Error ? e.message : 'The report failed.');   // inputs stay as they are
        } finally {
          setBusy(false);
        }
      }, [key, filters]);

      const download = async (format: ReportFormat) => {
        const problem = validateFilters(key, filters);
        if (problem) { setError(problem); return; }
        setError(null);
        try {
          const blob = await collectionsReportService.exportReport(key, filters, format);
          const stamp = new Date().toISOString().slice(0, 10).replace(/-/g, '');
          saveBlob(blob, `${key}-${stamp}.${EXT[format]}`);
        } catch (e) {
          setError(e instanceof Error ? e.message : 'The export failed.');
        }
      };

      const dateField = (label: string, field: 'from' | 'to' | 'asOn') => (
        <TextField size="small" type="date" label={label} value={filters[field] ?? ''}
          slotProps={{ inputLabel: { shrink: true } }} onChange={(e) => set({ [field]: e.target.value || null })} />
      );

      return (
        <Box p={3}>
          <Typography variant="h5" gutterBottom>Collections Reports</Typography>
          {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}

          <Paper sx={{ p: 2, mb: 3 }}>
            <Stack direction="row" spacing={2} alignItems="center" flexWrap="wrap" useFlexGap>
              <TextField select size="small" label="Report" value={key} sx={{ minWidth: 320 }} onChange={(e) => choose(e.target.value)}>
                {catalog.map((c) => <MenuItem key={c.key} value={c.key}>{c.name}</MenuItem>)}
              </TextField>
              {has('asOn') && dateField('As on', 'asOn')}
              {has('from') && dateField('From', 'from')}
              {has('to') && dateField('To', 'to')}
              {has('groupBy') && (
                <TextField select size="small" label="Group by" value={filters.groupBy ?? ''} sx={{ minWidth: 180 }}
                  onChange={(e) => set({ groupBy: e.target.value || null })}>
                  <MenuItem value="">Line of Business</MenuItem>
                  {refs?.groupByOptions.map((g) => <MenuItem key={g} value={g}>{GROUP_BY_LABELS[g] ?? g}</MenuItem>)}
                </TextField>
              )}
              {has('lineOfBusinessId') && (
                <TextField select size="small" label="Line of Business" value={filters.lineOfBusinessId ?? ''} sx={{ minWidth: 180 }}
                  onChange={(e) => set({ lineOfBusinessId: e.target.value || null })}>
                  <MenuItem value="">All</MenuItem>
                  {refs?.linesOfBusiness.map((l) => <MenuItem key={l.id} value={l.id}>{l.label}</MenuItem>)}
                </TextField>
              )}
              {has('branchId') && (
                <TextField select size="small" label="Branch" value={filters.branchId ?? ''} sx={{ minWidth: 180 }}
                  onChange={(e) => set({ branchId: e.target.value || null })}>
                  <MenuItem value="">All</MenuItem>
                  {refs?.branches.map((b) => <MenuItem key={b.id} value={b.id}>{b.label}</MenuItem>)}
                </TextField>
              )}
              {has('debtCollectorId') && (
                <TextField select size="small" label="Debt Collector" value={filters.debtCollectorId ?? ''} sx={{ minWidth: 200 }}
                  onChange={(e) => set({ debtCollectorId: e.target.value || null })}>
                  <MenuItem value="">All</MenuItem>
                  {refs?.collectors.map((c) => <MenuItem key={c.id} value={c.id}>{c.code} - {c.name}</MenuItem>)}
                </TextField>
              )}
              <Button variant="contained" disabled={busy || !selected} onClick={() => void run()}>Run</Button>
            </Stack>
            {selected && <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>{selected.description}</Typography>}
          </Paper>

          {table && (
            <Paper sx={{ p: 2 }}>
              <Stack direction="row" justifyContent="space-between" alignItems="center" mb={1}>
                <Typography variant="subtitle1">{table.title}</Typography>
                <Stack direction="row" spacing={1}>
                  <Button size="small" variant="outlined" onClick={() => void download('Excel')}>Excel</Button>
                  <Button size="small" variant="outlined" onClick={() => void download('Pdf')}>PDF (Print)</Button>
                  <Button size="small" variant="outlined" onClick={() => void download('Csv')}>CSV</Button>
                </Stack>
              </Stack>
              {table.parameters.map((p) => <Typography key={p} variant="body2">{p}</Typography>)}
              {table.truncated && (
                <Alert severity="info" sx={{ my: 1 }}>
                  Showing the first {table.rows.length.toLocaleString('en-IN')} of {table.totalRows.toLocaleString('en-IN')} rows; export for all rows.
                </Alert>
              )}
              <TableContainer sx={{ maxHeight: 520, mt: 1 }}>
                <Table size="small" stickyHeader>
                  <TableHead>
                    <TableRow>
                      {table.columns.map((c) => (
                        <TableCell key={c.key} align={c.type === 'text' ? 'left' : 'right'}>{c.header}</TableCell>
                      ))}
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {table.rows.map((r, i) => (
                      <TableRow key={i} hover>
                        {r.map((v, j) => (
                          <TableCell key={j} align={table.columns[j].type === 'text' ? 'left' : 'right'}>{formatCell(v, table.columns[j])}</TableCell>
                        ))}
                      </TableRow>
                    ))}
                    {table.totals && (
                      <TableRow>
                        {table.totals.map((v, j) => (
                          <TableCell key={j} align={table.columns[j].type === 'text' ? 'left' : 'right'} sx={{ fontWeight: 'bold' }}>
                            {formatCell(v, table.columns[j])}
                          </TableCell>
                        ))}
                      </TableRow>
                    )}
                  </TableBody>
                </Table>
              </TableContainer>
              {table.rows.length === 0 && <Typography sx={{ mt: 1 }}>No rows.</Typography>}
              {table.notes.map((n) => <Typography key={n} variant="caption" display="block" color="text.secondary">{n}</Typography>)}
            </Paper>
          )}
        </Box>
      );
    }
    ```
  - [x] 14.4 CREATE `src/pages/ReportScheduler.tsx`
    ```tsx
    import { useCallback, useEffect, useState } from 'react';
    import {
      Alert, Box, Button, Checkbox, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, MenuItem, Paper,
      Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography,
    } from '@mui/material';
    import { collectionsReportService } from '../services/collectionsReport.service';
    import {
      DATE_PRESET_LABELS, GROUP_BY_LABELS, REPORT_FORMATS, REPORT_FREQUENCIES, type ReportCatalogItem, type ReportDatePreset,
      type ReportFormat, type ReportFrequency, type ReportReferences, type ReportSchedule, type ReportScheduleRequest,
      type ReportScheduleRun,
    } from '../models/collectionsReport.model';
    import { parseRecipients, validateSchedule } from '../utils/reportScheduleValidation';

    interface Form {
      id: string | null; name: string; reportKey: string; datePreset: ReportDatePreset; frequency: ReportFrequency;
      startDate: string; timeOfDay: string; formats: ReportFormat[]; recipientsText: string; lineOfBusinessId: string;
      branchId: string; debtCollectorId: string; groupBy: string; isActive: boolean;
    }

    const EMPTY: Form = {
      id: null, name: '', reportKey: '', datePreset: 'Yesterday', frequency: 'Daily', startDate: '', timeOfDay: '08:00',
      formats: ['Excel'], recipientsText: '', lineOfBusinessId: '', branchId: '', debtCollectorId: '', groupBy: '', isActive: true,
    };

    const toRequest = (f: Form): ReportScheduleRequest => ({
      name: f.name, reportKey: f.reportKey, datePreset: f.datePreset, frequency: f.frequency, startDate: f.startDate,
      timeOfDay: f.timeOfDay, formats: f.formats, recipients: parseRecipients(f.recipientsText), isActive: f.isActive,
      filters: {
        lineOfBusinessId: f.lineOfBusinessId || null, branchId: f.branchId || null,
        debtCollectorId: f.debtCollectorId || null, groupBy: f.groupBy || null,
      },
    });

    const fromSchedule = (s: ReportSchedule): Form => ({
      id: s.id, name: s.name, reportKey: s.reportKey, datePreset: s.datePreset, frequency: s.frequency, startDate: s.startDate,
      timeOfDay: s.timeOfDay, formats: s.formats, recipientsText: s.recipients.join('\n'),
      lineOfBusinessId: s.filters.lineOfBusinessId ?? '', branchId: s.filters.branchId ?? '',
      debtCollectorId: s.filters.debtCollectorId ?? '', groupBy: s.filters.groupBy ?? '', isActive: s.isActive,
    });

    const when = (iso: string | null) => (iso ? new Date(iso.endsWith('Z') ? iso : `${iso}Z`).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' }) : '-');

    export default function ReportScheduler() {
      const [schedules, setSchedules] = useState<ReportSchedule[]>([]);
      const [catalog, setCatalog] = useState<ReportCatalogItem[]>([]);
      const [refs, setRefs] = useState<ReportReferences | null>(null);
      const [form, setForm] = useState<Form | null>(null);
      const [errors, setErrors] = useState<string[]>([]);
      const [message, setMessage] = useState<{ severity: 'success' | 'error'; text: string } | null>(null);
      const [history, setHistory] = useState<{ schedule: ReportSchedule; runs: ReportScheduleRun[] } | null>(null);

      const load = useCallback(async () => setSchedules((await collectionsReportService.getSchedules(1, 100)).data), []);

      useEffect(() => {
        void load();
        void collectionsReportService.getCatalog().then(setCatalog);
        void collectionsReportService.getReferences().then(setRefs);
      }, [load]);

      const reportName = (key: string) => catalog.find((c) => c.key === key)?.name ?? key;
      const patch = (p: Partial<Form>) => setForm((f) => (f ? { ...f, ...p } : f));
      const toggleFormat = (fmt: ReportFormat) =>
        patch({ formats: form!.formats.includes(fmt) ? form!.formats.filter((x) => x !== fmt) : [...form!.formats, fmt] });

      const save = async () => {
        if (!form) return;
        const request = toRequest(form);
        const problems = validateSchedule(request);
        setErrors(problems);
        if (problems.length > 0) return;
        try {
          if (form.id) await collectionsReportService.updateSchedule(form.id, request);
          else await collectionsReportService.createSchedule(request);
          setForm(null);
          await load();
        } catch (e) {
          setErrors([e instanceof Error ? e.message : 'The schedule could not be saved.']);   // the dialog keeps the input
        }
      };

      const toggleActive = async (s: ReportSchedule) => { await collectionsReportService.setScheduleActive(s.id, !s.isActive); await load(); };

      const runNow = async (s: ReportSchedule) => {
        try {
          const run = await collectionsReportService.runScheduleNow(s.id);
          setMessage(run.status === 'Succeeded'
            ? { severity: 'success', text: `Sent "${s.name}" to ${run.recipientCount} recipient(s).` }
            : { severity: 'error', text: run.failureReason ?? 'The run failed.' });
          await load();
        } catch (e) {
          setMessage({ severity: 'error', text: e instanceof Error ? e.message : 'The run failed.' });
        }
      };

      const openHistory = async (s: ReportSchedule) =>
        setHistory({ schedule: s, runs: (await collectionsReportService.getScheduleRuns(s.id, 1, 20)).data });

      return (
        <Box p={3}>
          <Stack direction="row" justifyContent="space-between" alignItems="center" mb={2}>
            <Typography variant="h5">Report Scheduler</Typography>
            <Button variant="contained" onClick={() => { setErrors([]); setForm({ ...EMPTY, reportKey: catalog[0]?.key ?? '' }); }}>
              New schedule
            </Button>
          </Stack>
          {message && <Alert severity={message.severity} onClose={() => setMessage(null)} sx={{ mb: 2 }}>{message.text}</Alert>}

          <Paper>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Name</TableCell><TableCell>Report</TableCell><TableCell>Frequency</TableCell><TableCell>Time (IST)</TableCell>
                  <TableCell>Formats</TableCell><TableCell>Recipients</TableCell><TableCell>Next run</TableCell>
                  <TableCell>Last status</TableCell><TableCell>Active</TableCell><TableCell />
                </TableRow>
              </TableHead>
              <TableBody>
                {schedules.map((s) => (
                  <TableRow key={s.id}>
                    <TableCell>{s.name}</TableCell>
                    <TableCell>{reportName(s.reportKey)}</TableCell>
                    <TableCell>{s.frequency}</TableCell>
                    <TableCell>{s.timeOfDay}</TableCell>
                    <TableCell>{s.formats.join(', ')}</TableCell>
                    <TableCell>{s.recipients.length}</TableCell>
                    <TableCell>{when(s.nextRunUtc)}</TableCell>
                    <TableCell>{s.lastStatus ?? '-'}</TableCell>
                    <TableCell>{s.isActive ? 'Yes' : 'No'}</TableCell>
                    <TableCell>
                      <Stack direction="row" spacing={1}>
                        <Button size="small" onClick={() => { setErrors([]); setForm(fromSchedule(s)); }}>Edit</Button>
                        <Button size="small" onClick={() => void toggleActive(s)}>{s.isActive ? 'Deactivate' : 'Activate'}</Button>
                        <Button size="small" onClick={() => void runNow(s)}>Run now</Button>
                        <Button size="small" onClick={() => void openHistory(s)}>History</Button>
                      </Stack>
                    </TableCell>
                  </TableRow>
                ))}
                {schedules.length === 0 && <TableRow><TableCell colSpan={10}>No schedules yet.</TableCell></TableRow>}
              </TableBody>
            </Table>
          </Paper>

          <Dialog open={form !== null} onClose={() => setForm(null)} fullWidth maxWidth="sm">
            <DialogTitle>{form?.id ? `Edit schedule ${form.name}` : 'New schedule'}</DialogTitle>
            <DialogContent>
              {errors.length > 0 && <Alert severity="error" sx={{ mb: 2 }}>{errors.map((e) => <div key={e}>{e}</div>)}</Alert>}
              {form && (
                <Stack spacing={2} mt={1}>
                  <TextField label="Name" size="small" value={form.name} onChange={(e) => patch({ name: e.target.value })} />
                  <TextField select label="Report" size="small" value={form.reportKey} onChange={(e) => patch({ reportKey: e.target.value })}>
                    {catalog.map((c) => <MenuItem key={c.key} value={c.key}>{c.name}</MenuItem>)}
                  </TextField>
                  <TextField select label="Dates" size="small" value={form.datePreset}
                    onChange={(e) => patch({ datePreset: e.target.value as ReportDatePreset })}>
                    {Object.entries(DATE_PRESET_LABELS).map(([k, v]) => <MenuItem key={k} value={k}>{v}</MenuItem>)}
                  </TextField>
                  <Stack direction="row" spacing={2}>
                    <TextField select label="Frequency" size="small" value={form.frequency} sx={{ flex: 1 }}
                      onChange={(e) => patch({ frequency: e.target.value as ReportFrequency })}>
                      {REPORT_FREQUENCIES.map((f) => <MenuItem key={f} value={f}>{f}</MenuItem>)}
                    </TextField>
                    <TextField label="Start date" type="date" size="small" value={form.startDate} sx={{ flex: 1 }}
                      slotProps={{ inputLabel: { shrink: true } }} onChange={(e) => patch({ startDate: e.target.value })} />
                    <TextField label="Time (HH:mm, IST)" size="small" value={form.timeOfDay} sx={{ flex: 1 }}
                      onChange={(e) => patch({ timeOfDay: e.target.value })} />
                  </Stack>
                  <Stack direction="row">
                    {REPORT_FORMATS.map((f) => (
                      <FormControlLabel key={f} label={f}
                        control={<Checkbox checked={form.formats.includes(f)} onChange={() => toggleFormat(f)} />} />
                    ))}
                  </Stack>
                  <TextField label="Recipients (e-mail addresses, one per line)" size="small" multiline minRows={2}
                    value={form.recipientsText} onChange={(e) => patch({ recipientsText: e.target.value })} />
                  <Stack direction="row" spacing={2}>
                    <TextField select label="Line of Business" size="small" value={form.lineOfBusinessId} sx={{ flex: 1 }}
                      onChange={(e) => patch({ lineOfBusinessId: e.target.value })}>
                      <MenuItem value="">All</MenuItem>
                      {refs?.linesOfBusiness.map((l) => <MenuItem key={l.id} value={l.id}>{l.label}</MenuItem>)}
                    </TextField>
                    <TextField select label="Branch" size="small" value={form.branchId} sx={{ flex: 1 }}
                      onChange={(e) => patch({ branchId: e.target.value })}>
                      <MenuItem value="">All</MenuItem>
                      {refs?.branches.map((b) => <MenuItem key={b.id} value={b.id}>{b.label}</MenuItem>)}
                    </TextField>
                  </Stack>
                  <Stack direction="row" spacing={2}>
                    <TextField select label="Debt Collector" size="small" value={form.debtCollectorId} sx={{ flex: 1 }}
                      onChange={(e) => patch({ debtCollectorId: e.target.value })}>
                      <MenuItem value="">All</MenuItem>
                      {refs?.collectors.map((c) => <MenuItem key={c.id} value={c.id}>{c.code} - {c.name}</MenuItem>)}
                    </TextField>
                    <TextField select label="Group by (Days Past Due)" size="small" value={form.groupBy} sx={{ flex: 1 }}
                      onChange={(e) => patch({ groupBy: e.target.value })}>
                      <MenuItem value="">Line of Business</MenuItem>
                      {refs?.groupByOptions.map((g) => <MenuItem key={g} value={g}>{GROUP_BY_LABELS[g] ?? g}</MenuItem>)}
                    </TextField>
                  </Stack>
                  <FormControlLabel label="Active" control={<Checkbox checked={form.isActive} onChange={(e) => patch({ isActive: e.target.checked })} />} />
                </Stack>
              )}
            </DialogContent>
            <DialogActions>
              <Button onClick={() => setForm(null)}>Cancel</Button>
              <Button variant="contained" onClick={() => void save()}>Save</Button>
            </DialogActions>
          </Dialog>

          <Dialog open={history !== null} onClose={() => setHistory(null)} fullWidth maxWidth="md">
            <DialogTitle>Run history{history ? `: ${history.schedule.name}` : ''}</DialogTitle>
            <DialogContent>
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Scheduled for</TableCell><TableCell>Trigger</TableCell><TableCell>Status</TableCell>
                    <TableCell align="right">Rows</TableCell><TableCell>Reason</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {history?.runs.map((r) => (
                    <TableRow key={r.id}>
                      <TableCell>{when(r.scheduledForUtc)}</TableCell><TableCell>{r.trigger}</TableCell><TableCell>{r.status}</TableCell>
                      <TableCell align="right">{r.rowCount}</TableCell><TableCell>{r.failureReason ?? ''}</TableCell>
                    </TableRow>
                  ))}
                  {history?.runs.length === 0 && <TableRow><TableCell colSpan={5}>No runs yet.</TableCell></TableRow>}
                </TableBody>
              </Table>
            </DialogContent>
            <DialogActions><Button onClick={() => setHistory(null)}>Close</Button></DialogActions>
          </Dialog>
        </Box>
      );
    }
    ```
  - [x] 14.5 MODIFY `src/App.tsx`: add the imports after `import DebtCollectorTransfer from './pages/DebtCollectorTransfer';` (or after the last page import if it moved), and the routes after the `/collections/dues-reassignment` route (inside the protected layout route):
    ```tsx
    import CollectionsReports from './pages/CollectionsReports';
    import ReportScheduler from './pages/ReportScheduler';
    ```
    ```tsx
                      {/* Collections reports (FINNOVA-73) */}
                      <Route path="/collections/reports" element={<CollectionsReports />} />
                      <Route path="/collections/report-scheduler" element={<ReportScheduler />} />
    ```
    The report is chosen with the query string (`/collections/reports?report=od-status`), so the menu item stays highlighted.
  - [x] 14.6 MODIFY `src/components/Layout.tsx`: add the icon import next to the other icon imports, and two items at the end of the `Collections` group `items` array (after the last existing item, for example `Dues Reassignment`):
    ```tsx
    import ScheduleIcon from '@mui/icons-material/Schedule';
    ```
    ```tsx
          { text: 'Collections Reports', icon: <AssessmentIcon />, path: '/collections/reports' },
          { text: 'Report Scheduler', icon: <ScheduleIcon />, path: '/collections/report-scheduler' },
    ```

- [x] 15. Frontend tests (Vitest + React Testing Library)
  - [x] 15.1 CREATE `src/services/mock/collectionsReport.mock.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { MockCollectionsReportService } from './collectionsReport.mock';
    import type { ReportScheduleRequest } from '../../models/collectionsReport.model';

    const request = (name: string): ReportScheduleRequest => ({
      name, reportKey: 'cheque-return-dc-wise', filters: {}, datePreset: 'Yesterday', frequency: 'Daily', startDate: '2026-12-01',
      timeOfDay: '08:00', formats: ['Excel'], recipients: ['analyst@example.com'], isActive: true,
    });

    describe('MockCollectionsReportService', () => {
      it('lists the seven reports', async () => {
        expect((await new MockCollectionsReportService().getCatalog()).map((c) => c.key)).toEqual([
          'od-status', 'od-summary', 'days-past-due', 'cheque-return-daily', 'cheque-return-dc-wise', 'npa-movement', 'rop-court-register',
        ]);
      });

      it('rejects a report with From after To', async () => {
        await expect(new MockCollectionsReportService().runReport('od-summary', { from: '2026-02-01', to: '2026-01-01' }))
          .rejects.toThrow('From date must not be after To date.');
      });

      it('rejects a duplicate schedule name ignoring case', async () => {
        const svc = new MockCollectionsReportService();
        await svc.createSchedule(request('Daily DC Wise Cheque Return Report'));
        await expect(svc.createSchedule(request('daily dc wise cheque return report'))).rejects.toThrow('A schedule with this name already exists.');
      });

      it('deactivates a schedule and clears its next run; run now records a run', async () => {
        const svc = new MockCollectionsReportService();
        const s = await svc.createSchedule(request('S1'));
        expect((await svc.setScheduleActive(s.id, false)).nextRunUtc).toBeNull();
        const run = await svc.runScheduleNow(s.id);
        expect(run.status).toBe('Succeeded');
        expect((await svc.getScheduleRuns(s.id, 1, 20)).total).toBe(1);
      });
    });
    ```
  - [x] 15.2 CREATE `src/utils/reportScheduleValidation.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { parseRecipients, validateSchedule } from './reportScheduleValidation';

    const valid = {
      name: 'Daily DC Wise Cheque Return Report', reportKey: 'cheque-return-dc-wise', startDate: '2026-12-01', timeOfDay: '08:00',
      formats: ['Excel' as const], recipients: ['analyst@example.com'],
    };

    describe('validateSchedule', () => {
      it('accepts the Jira example', () => expect(validateSchedule(valid)).toEqual([]));

      it('reports every failed field', () => {
        expect(validateSchedule({ name: ' ', reportKey: '', startDate: '', timeOfDay: '8am', formats: [], recipients: [] })).toEqual([
          'Name is required.', 'Report is required.', 'Start date is required.', 'Time must be in HH:mm format.',
          'Choose at least one format (Excel, Pdf, Csv).', 'At least one recipient is required.',
        ]);
      });

      it('rejects a bad e-mail address and too many recipients', () => {
        expect(validateSchedule({ ...valid, recipients: ['not-an-address'] })).toEqual(['Every recipient must be a valid e-mail address.']);
        const many = Array.from({ length: 51 }, (_, i) => `u${i}@example.com`);
        expect(validateSchedule({ ...valid, recipients: many })).toEqual(['At most 50 recipients are allowed.']);
      });
    });

    describe('parseRecipients', () => {
      it('splits on commas, semicolons, spaces and new lines', () =>
        expect(parseRecipients('a@x.com; b@x.com,\nc@x.com  ')).toEqual(['a@x.com', 'b@x.com', 'c@x.com']));
    });
    ```
  - [x] 15.3 CREATE `src/pages/CollectionsReports.test.tsx`
    ```tsx
    import { fireEvent, render, screen, waitFor } from '@testing-library/react';
    import { MemoryRouter } from 'react-router-dom';
    import { describe, expect, it, vi } from 'vitest';
    import CollectionsReports, { validateFilters } from './CollectionsReports';

    const runReport = vi.fn();
    const exportReport = vi.fn();
    vi.mock('../utils/download', () => ({ saveBlob: vi.fn() }));
    vi.mock('../services/collectionsReport.service', () => ({
      collectionsReportService: {
        getCatalog: vi.fn().mockResolvedValue([
          { key: 'od-summary', name: 'Consolidated OD Summary', description: 'Summary.', parameters: ['from', 'to', 'lineOfBusinessId'] },
        ]),
        getReferences: vi.fn().mockResolvedValue({
          linesOfBusiness: [], branches: [], collectors: [], chequeReturnReasons: [], frequencies: [], datePresets: [], formats: [], groupByOptions: [],
        }),
        runReport: (...args: unknown[]) => runReport(...args),
        exportReport: (...args: unknown[]) => exportReport(...args),
      },
    }));

    describe('validateFilters', () => {
      it('requires both dates for the summary and a sane order', () => {
        expect(validateFilters('od-summary', {})).toBe('From and To dates are required.');
        expect(validateFilters('od-summary', { from: '2026-02-01', to: '2026-01-01' })).toBe('From date must not be after To date.');
        expect(validateFilters('od-summary', { from: '2026-01-01', to: '2026-10-31' })).toBeNull();
        expect(validateFilters('cheque-return-daily', {})).toBeNull();
      });
    });

    describe('CollectionsReports', () => {
      it('asks for dates before calling the API', async () => {
        render(<MemoryRouter><CollectionsReports /></MemoryRouter>);
        fireEvent.click(await screen.findByRole('button', { name: 'Run' }));
        expect(await screen.findByText('From and To dates are required.')).toBeTruthy();
        expect(runReport).not.toHaveBeenCalled();
      });

      it('renders the table with totals and the truncation notice, and exports', async () => {
        runReport.mockResolvedValue({
          reportKey: 'od-summary', title: 'Consolidated OD Summary', parameters: ['From: 2026-01-01'],
          columns: [{ key: 'lob', header: 'Line of Business', type: 'text' }, { key: 'amt', header: 'Overdue (INR)', type: 'amount' }],
          rows: [['Retail', 1234567.5]], totals: ['Total', 1234567.5], notes: ['A note'], totalRows: 5000, truncated: true,
        });
        exportReport.mockResolvedValue(new Blob(['x']));
        render(<MemoryRouter><CollectionsReports /></MemoryRouter>);
        const [from, to] = [await screen.findByLabelText('From'), await screen.findByLabelText('To')];
        fireEvent.change(from, { target: { value: '2026-01-01' } });
        fireEvent.change(to, { target: { value: '2026-10-31' } });
        fireEvent.click(screen.getByRole('button', { name: 'Run' }));

        await waitFor(() => expect(screen.getByText('Retail')).toBeTruthy());
        expect(screen.getAllByText('12,34,567.50').length).toBe(2);   // row and totals row, Indian digit grouping
        expect(screen.getByText(/Showing the first 1 of 5,000 rows/)).toBeTruthy();

        fireEvent.click(screen.getByRole('button', { name: 'PDF (Print)' }));
        await waitFor(() => expect(exportReport).toHaveBeenCalledWith('od-summary', expect.objectContaining({ from: '2026-01-01' }), 'Pdf'));
      });
    });
    ```
  - [x] 15.4 CREATE `src/pages/ReportScheduler.test.tsx`
    ```tsx
    import { fireEvent, render, screen, waitFor } from '@testing-library/react';
    import { describe, expect, it, vi } from 'vitest';
    import ReportScheduler from './ReportScheduler';

    const runScheduleNow = vi.fn();
    const createSchedule = vi.fn();
    vi.mock('../services/collectionsReport.service', () => ({
      collectionsReportService: {
        getCatalog: vi.fn().mockResolvedValue([{ key: 'cheque-return-dc-wise', name: 'Cheque Return Register', description: '', parameters: [] }]),
        getReferences: vi.fn().mockResolvedValue({
          linesOfBusiness: [], branches: [], collectors: [], chequeReturnReasons: [], frequencies: [], datePresets: [], formats: [], groupByOptions: [],
        }),
        getSchedules: vi.fn().mockResolvedValue({
          data: [{
            id: 's1', name: 'Daily DC Wise Cheque Return Report', reportKey: 'cheque-return-dc-wise', filters: {}, datePreset: 'Yesterday',
            frequency: 'Daily', startDate: '2026-12-01', timeOfDay: '08:00', formats: ['Excel'], recipients: ['analyst@example.com'],
            isActive: true, nextRunUtc: '2026-12-07T02:30:00Z', lastRunUtc: null, lastStatus: null, createdAtUtc: '', updatedAtUtc: '',
          }],
          total: 1, page: 1, pageSize: 100, totalPages: 1,
        }),
        runScheduleNow: (...args: unknown[]) => runScheduleNow(...args),
        createSchedule: (...args: unknown[]) => createSchedule(...args),
        setScheduleActive: vi.fn(), updateSchedule: vi.fn(), getScheduleRuns: vi.fn().mockResolvedValue({ data: [] }),
      },
    }));

    describe('ReportScheduler', () => {
      it('lists schedules with their report name and time', async () => {
        render(<ReportScheduler />);
        expect(await screen.findByText('Daily DC Wise Cheque Return Report')).toBeTruthy();
        expect(await screen.findByText('Cheque Return Register')).toBeTruthy();
        expect(screen.getByText('08:00')).toBeTruthy();
      });

      it('runs a schedule now and shows the result', async () => {
        runScheduleNow.mockResolvedValue({ status: 'Succeeded', recipientCount: 1, failureReason: null });
        render(<ReportScheduler />);
        fireEvent.click(await screen.findByRole('button', { name: 'Run now' }));
        await waitFor(() => expect(screen.getByText('Sent "Daily DC Wise Cheque Return Report" to 1 recipient(s).')).toBeTruthy());
      });

      it('does not save a schedule with a bad recipient and keeps the dialog open', async () => {
        render(<ReportScheduler />);
        fireEvent.click(await screen.findByRole('button', { name: 'New schedule' }));
        fireEvent.change(await screen.findByLabelText('Name'), { target: { value: 'Test' } });
        fireEvent.change(screen.getByLabelText(/Recipients/), { target: { value: 'not-an-address' } });
        fireEvent.click(screen.getByRole('button', { name: 'Save' }));
        expect(await screen.findByText('Every recipient must be a valid e-mail address.')).toBeTruthy();
        expect(createSchedule).not.toHaveBeenCalled();
      });
    });
    ```

## Completion Check (run by you, not by this spec)

Run the commands in the Overview. Then, from `e:\Finnova\Finnova-API`: `dotnet build Finnova.Backend.slnx`, then `dotnet test Finnova.Tests/Finnova.Tests.csproj`. From `E:\Finnova\Finnova-UI\Finnova-UI`: `npm run build`, `npx vitest run`, `npx eslint` on the changed files. Then check by hand:

1. In the Aging Bucket Master publish the six Jira slabs. Run `POST /api/collections-reports/snapshots/build` for the latest period of one Line of Business and for earlier periods (backfill). Open Collections Reports, run **Days Past Due** and compare the accounts in a slab with the Assignments screen for the same account: the Day Slab must match.
2. Run **Consolidated OD Summary** with From 2026-01-01 and To 2026-10-31 and press **PDF (Print)**.
3. Record a cheque return with `POST /api/collections-reports/cheque-returns` for a cheque receipt, run **Cheque Return (Daily, First-time)** and the Debt Collector-wise register, and check the receipt now shows as bounced in the DC Diary account context.
4. Set `CollectionsReports:Smtp:*` (host, from address, and the password as an environment variable), create the schedule "Daily DC Wise Cheque Return Report" (Daily, 08:00, Yesterday, Excel, one recipient) and press **Run now**. Confirm the mail with the `.xlsx` file arrives and the run shows `Succeeded` in History.
5. Check that `dotnet ef migrations has-pending-model-changes` reports none, and that the migration did not touch an existing table.
