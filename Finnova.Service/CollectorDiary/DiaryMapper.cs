using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.DemandProcessing.Ports;

namespace Finnova.Service.CollectorDiary;

internal static class DiaryClock
{
    private static readonly TimeZoneInfo BusinessZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    /// <summary>The India business date.</summary>
    public static DateOnly Today(IClock clock)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(clock.UtcNow, BusinessZone));
}

internal static class DiaryMapper
{
    public static async Task<List<RemarkResponse>> MapAsync(
        IDebtCollectorDiaryRepository repo, IReadOnlyCollection<DebtCollectorRemark> items, DateOnly today, CancellationToken ct)
    {
        var userIds = items.SelectMany(r => new[] { r.SenderUserId, r.AssignedUserId ?? Guid.Empty }).Where(x => x != Guid.Empty).ToList();
        var branchIds = items.Where(r => r.AssignedBranchId.HasValue).Select(r => r.AssignedBranchId!.Value).ToList();
        var users = await repo.GetUserNamesAsync(userIds, ct);
        var branches = await repo.GetBranchNamesAsync(branchIds, ct);
        return items.Select(r => Map(r, users, branches, today)).ToList();
    }

    public static RemarkResponse Map(
        DebtCollectorRemark r, IReadOnlyDictionary<Guid, string> users, IReadOnlyDictionary<Guid, string> branches, DateOnly today)
        => new(
            r.Id, r.DiaryId, r.Diary.DiaryNumber, r.Sequence, r.ReferenceNumber, r.AccountId, r.Diary.AccountNumber, r.Diary.CustomerName,
            r.RemarkType, r.RemarkSubType, r.Comments, r.ActionType, r.Visibility,
            r.SenderUserId, users.GetValueOrDefault(r.SenderUserId, "Unknown user"),
            r.AssignedBranchId, r.AssignedBranchId is { } b ? branches.GetValueOrDefault(b) : null,
            r.AssignedUserId, r.AssignedUserId is { } u ? users.GetValueOrDefault(u, "Unknown user") : null,
            r.NextActionStartDate, r.NextActionEndDate, r.NextActionDate, r.ChequeNumber, r.ParentRemarkId, r.TaskStatus,
            r.CreatedAtUtc, r.ClosedAtUtc,
            r.TaskStatus == RemarkTaskStatus.Pending && r.NextActionDate is { } d && d < today);

    /// <summary>Loads a remark the actor may see, or throws NotFound (also for a hidden confidential remark).</summary>
    public static async Task<DebtCollectorRemark> GetVisibleAsync(
        IDebtCollectorDiaryRepository repo, Guid remarkId, Guid actor, CancellationToken ct)
    {
        var r = await repo.GetRemarkAsync(remarkId, ct);
        if (r is null || !Finnova.Models.Domain.ValueObjects.DiaryRules.CanView(r.Visibility, r.SenderUserId, r.AssignedUserId, actor))
            throw new DebtCollectorDiaryNotFoundException("The remark was not found.");
        return r;
    }
}
