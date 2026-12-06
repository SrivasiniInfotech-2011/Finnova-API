namespace Finnova.Service.DebtCollection;

public sealed class DebtCollectionOptions
{
    public const string SectionName = "DebtCollection:AutoAssignment";

    /// <summary>When false the worker does nothing. Manual runs still work.</summary>
    public bool Enabled { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 300;
    /// <summary>A Running run older than this is treated as dead and retried.</summary>
    public int StaleRunMinutes { get; set; } = 30;
    public int BatchSize { get; set; } = 1000;
    public int DryRunDecisionLimit { get; set; } = 500;
    /// <summary>
    /// The worker starts a period's run only on a business day AFTER the Demand Run Date and not before
    /// this local (Asia/Kolkata) time, so Days Past Due and assignment reports are ready by the afternoon.
    /// </summary>
    public string StartAfterLocalTime { get; set; } = "01:00";
    /// <summary>A run longer than this logs a warning.</summary>
    public int SlowRunWarnMinutes { get; set; } = 30;
    /// <summary>Location Master level that is the "Region" (1 = top node). Branches sit at level 5.</summary>
    public int RegionLevel { get; set; } = 1;
}
