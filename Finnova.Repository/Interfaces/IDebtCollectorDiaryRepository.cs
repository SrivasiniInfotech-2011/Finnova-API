using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Repository.Interfaces;

public enum RemarkListMode { Inbox, Outbox, Query }

/// <summary>Every list is filtered by the visibility rule for <see cref="Actor"/> inside the query.</summary>
public sealed record RemarkFilter(
    Guid Actor, RemarkListMode Mode, string? AccountNumber, string? DiaryNumber, string? CustomerName,
    DateOnly? FromDate, DateOnly? ToDate, bool PendingOnly, Guid? AccountId = null);

public sealed record DemandPeriodRow(
    int PeriodYear, int PeriodMonth, decimal CurrentDue, decimal Arrears, decimal Odi, decimal OtherCharges,
    decimal TotalCharges, decimal TotalDemand);

public sealed record ReceiptCredit(DateOnly Date, string DocNo, string Component, decimal Amount);

public interface IDebtCollectorDiaryRepository
{
    Task<LoanAccount?> GetAccountAsync(Guid accountId, CancellationToken ct);
    Task<DebtCollectorMaster?> GetCollectorByUserAsync(Guid userId, CancellationToken ct);
    Task<bool> IsAssignedToCollectorAsync(Guid accountId, Guid collectorId, CancellationToken ct);
    Task<List<DiaryAccountOption>> SearchAccountsAsync(string? search, Guid? branchId, Guid? collectorId, int take, CancellationToken ct);
    Task<DiaryAccountContext?> GetAccountContextAsync(Guid accountId, CancellationToken ct);

    Task<List<IdName>> GetBranchesAsync(CancellationToken ct);
    Task<bool> BranchExistsAsync(Guid branchId, CancellationToken ct);
    Task<List<DiaryUserOption>> GetUsersForBranchAsync(Guid branchId, CancellationToken ct);
    Task<bool> IsUserEligibleForBranchAsync(Guid userId, Guid branchId, CancellationToken ct);
    Task<Dictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<Dictionary<Guid, string>> GetBranchNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    Task<DebtCollectorDiary?> GetDiaryByAccountAsync(Guid accountId, CancellationToken ct);
    Task<DebtCollectorDiary?> GetDiaryAsync(Guid diaryId, CancellationToken ct);
    /// <summary>Inserts a new diary. Returns false when a diary for the account already exists (lost a race).</summary>
    Task<bool> TryAddDiaryAsync(DebtCollectorDiary diary, CancellationToken ct);

    Task<DebtCollectorRemark?> GetRemarkByKeyAsync(Guid sender, string idempotencyKey, CancellationToken ct);
    /// <summary>Tracked, with its diary.</summary>
    Task<DebtCollectorRemark?> GetRemarkAsync(Guid remarkId, CancellationToken ct);

    /// <summary>
    /// Allocates the next sequence of the diary (retrying on a concurrent allocation), saves the remark, its event and the
    /// optional parent change in one transaction. Sets Sequence and ReferenceNumber on <paramref name="remark"/>.
    /// </summary>
    Task AppendRemarkAsync(
        Guid diaryId, DebtCollectorRemark remark, DebtCollectorRemarkEvent ev,
        DebtCollectorRemark? parent, DebtCollectorRemarkEvent? parentEvent, CancellationToken ct);

    /// <summary>Makes the next save fail with a concurrency exception when the stored row version differs from <paramref name="version"/>.</summary>
    void SetExpectedRowVersion(DebtCollectorRemark remark, byte[] version);
    void AddEdit(DebtCollectorRemarkEdit edit);
    Task<Dictionary<Guid, int>> GetEditCountsAsync(IReadOnlyCollection<Guid> remarkIds, CancellationToken ct);
    Task<Dictionary<Guid, int>> GetImageCountsAsync(IReadOnlyCollection<Guid> remarkIds, CancellationToken ct);
    Task<List<DebtCollectorRemarkEdit>> GetEditsAsync(Guid remarkId, CancellationToken ct);
    /// <summary>Images of the remark that are not deleted, oldest first.</summary>
    Task<List<DebtCollectorRemarkImage>> GetImagesAsync(Guid remarkId, CancellationToken ct);
    /// <summary>Tracked image of the remark that is not deleted.</summary>
    Task<DebtCollectorRemarkImage?> GetImageAsync(Guid remarkId, Guid imageId, CancellationToken ct);
    void AddImage(DebtCollectorRemarkImage image);

    Task SaveAsync(CancellationToken ct);
    void AddEvent(DebtCollectorRemarkEvent ev);

    Task<(List<DebtCollectorRemark> Items, int Total)> SearchRemarksAsync(RemarkFilter filter, int page, int pageSize, CancellationToken ct);
    Task<List<DebtCollectorRemark>> GetVisibleRemarksOfDiaryAsync(Guid diaryId, Guid actor, CancellationToken ct);
    Task<List<DebtCollectorRemarkEvent>> GetEventsAsync(Guid remarkId, CancellationToken ct);

    Task<List<DemandPeriodRow>> GetDemandRowsAsync(Guid accountId, int take, CancellationToken ct);
    Task<List<ReceiptCredit>> GetReceiptCreditsAsync(Guid accountId, CancellationToken ct);
}
