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
    /// <summary>A generated schedule file above this size fails the run.</summary>
    public int MaxFileMegabytes { get; set; } = 20;
}
