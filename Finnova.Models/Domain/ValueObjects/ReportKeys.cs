namespace Finnova.Models.Domain.ValueObjects;

public static class ReportKeys
{
    public const string OdStatus = "od-status";
    public const string OdSummary = "od-summary";
    public const string DaysPastDue = "days-past-due";
    public const string ChequeReturnDaily = "cheque-return-daily";
    public const string ChequeReturnDcWise = "cheque-return-dc-wise";
    public const string NpaMovement = "npa-movement";

    public static readonly IReadOnlyList<string> All = new[]
    {
        OdStatus, OdSummary, DaysPastDue, ChequeReturnDaily, ChequeReturnDcWise, NpaMovement
    };

    /// <summary>Reports that read the Overdue Snapshot (the scheduler waits for it).</summary>
    public static readonly IReadOnlyList<string> SnapshotBased = new[] { OdStatus, OdSummary, DaysPastDue, NpaMovement };
}
