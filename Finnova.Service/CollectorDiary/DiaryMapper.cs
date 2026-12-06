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
        var ids = items.Select(r => r.Id).ToList();
        var edits = await repo.GetEditCountsAsync(ids, ct);
        var images = await repo.GetImageCountsAsync(ids, ct);
        return items.Select(r => Map(r, users, branches, today, edits.GetValueOrDefault(r.Id), images.GetValueOrDefault(r.Id))).ToList();
    }

    public static RemarkResponse Map(
        DebtCollectorRemark r, IReadOnlyDictionary<Guid, string> users, IReadOnlyDictionary<Guid, string> branches, DateOnly today,
        int editCount = 0, int imageCount = 0)
        => new(
            r.Id, r.DiaryId, r.Diary.DiaryNumber, r.Sequence, r.ReferenceNumber, r.AccountId, r.Diary.AccountNumber, r.Diary.CustomerName,
            r.RemarkType, r.RemarkSubType, r.Comments, r.ActionType, r.Visibility,
            r.SenderUserId, users.GetValueOrDefault(r.SenderUserId, "Unknown user"),
            r.AssignedBranchId, r.AssignedBranchId is { } b ? branches.GetValueOrDefault(b) : null,
            r.AssignedUserId, r.AssignedUserId is { } u ? users.GetValueOrDefault(u, "Unknown user") : null,
            r.NextActionStartDate, r.NextActionEndDate, r.NextActionDate, r.ChequeNumber, r.ParentRemarkId, r.TaskStatus,
            r.CreatedAtUtc, r.ClosedAtUtc,
            r.TaskStatus == RemarkTaskStatus.Pending && r.NextActionDate is { } d && d < today,
            Convert.ToBase64String(r.RowVersion ?? Array.Empty<byte>()), editCount, imageCount);

    public static RemarkImageResponse MapImage(DebtCollectorRemarkImage i, IReadOnlyDictionary<Guid, string> users)
        => new(i.Id, i.FileName, i.ContentType, i.SizeBytes, i.UploadedByUserId,
            users.GetValueOrDefault(i.UploadedByUserId, "Unknown user"), i.UploadedAtUtc);

    /// <summary>Loads a remark the actor may see, or throws NotFound (also for a hidden confidential remark).</summary>
    public static async Task<DebtCollectorRemark> GetVisibleAsync(
        IDebtCollectorDiaryRepository repo, Guid remarkId, Guid actor, CancellationToken ct)
    {
        var r = await repo.GetRemarkAsync(remarkId, ct);
        if (r is null || !Finnova.Models.Domain.ValueObjects.DiaryRules.CanView(r.Visibility, r.SenderUserId, r.AssignedUserId, actor))
            throw new DebtCollectorDiaryNotFoundException("The remark was not found.");
        return r;
    }

    /// <summary>A collector may write only for accounts with an active assignment to them (FRS 12.4.1); other users are not restricted.</summary>
    public static async Task EnsureCollectorMayWriteAsync(IDebtCollectorDiaryRepository repo, Guid accountId, Guid actor, CancellationToken ct)
    {
        var collector = await repo.GetCollectorByUserAsync(actor, ct);
        if (collector is not null && !await repo.IsAssignedToCollectorAsync(accountId, collector.Id, ct))
            throw new DebtCollectorDiaryForbiddenException("The account is not assigned to you.");
    }

    /// <summary>
    /// Checks that <paramref name="actor"/> may change the remark or its images: the author only (403), while the task is not
    /// closed (409), and, for a remark that is not a reply, only for an account still assigned to a collector author (403).
    /// </summary>
    public static async Task EnsureAuthorMayChangeAsync(
        IDebtCollectorDiaryRepository repo, DebtCollectorRemark remark, Guid actor, CancellationToken ct)
    {
        if (remark.SenderUserId != actor)
            throw new DebtCollectorDiaryForbiddenException("Only the author of a remark can change it.");
        if (!Finnova.Models.Domain.ValueObjects.DiaryRules.IsEditableStatus(remark.TaskStatus))
            throw new DebtCollectorDiaryConflictException("The task is closed, so the remark can no longer be changed.");
        if (remark.ParentRemarkId is null) await EnsureCollectorMayWriteAsync(repo, remark.AccountId, actor, ct);
    }
}

internal static class DiaryEditJson
{
    public static string Write(Dictionary<string, string?> values) => System.Text.Json.JsonSerializer.Serialize(values);

    public static Dictionary<string, string?> Read(string json)
    {
        try { return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string?>>(json) ?? new(); }
        catch (System.Text.Json.JsonException) { return new(); }
    }
}
