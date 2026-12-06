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
    public string? FailureReason { get; set; }                     // max 300, safe text
    public string Actor { get; set; } = string.Empty;              // max 100
}

/// <summary>A file generated by a schedule run, kept for download. Table "report_schedule_run_files".</summary>
public class ReportScheduleRunFile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RunId { get; set; }
    public ReportFormats Format { get; set; }                      // one flag: Excel, Pdf or Csv
    public string FileName { get; set; } = string.Empty;           // max 200
    public string ContentType { get; set; } = string.Empty;        // max 100
    public long SizeBytes { get; set; }
    public byte[] Content { get; set; } = Array.Empty<byte>();
}
