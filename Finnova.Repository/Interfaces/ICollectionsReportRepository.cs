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
    /// <summary>Stages the generated files of a run; saved by SaveChangesAsync.</summary>
    void AddRunFiles(IEnumerable<ReportScheduleRunFile> files);
    Task<IReadOnlyDictionary<Guid, List<ReportRunFileInfo>>> GetRunFileInfosAsync(IReadOnlyCollection<Guid> runIds, CancellationToken ct);
    Task<ReportScheduleRunFile?> GetRunFileAsync(Guid scheduleId, Guid runId, Finnova.Models.Domain.Enums.ReportFormats format, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
