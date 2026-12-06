using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.DemandProcessing.Ports;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Service.CollectorDiary.Commands;

public sealed record EditRemarkCommand(Guid RemarkId, EditRemarkRequest Request, Guid ActorUserId) : IRequest<RemarkResponse>;

/// <summary>
/// The author edits own remark (type, sub-type, comments, visibility, next action date) while its task is not closed (A18).
/// Each edit writes one immutable <see cref="DebtCollectorRemarkEdit"/>; the reference number never changes. A stale row
/// version gives 409.
/// </summary>
public sealed class EditRemarkCommandHandler(IDebtCollectorDiaryRepository repo, IClock clock, ILookupReferencePort lookups)
    : IRequestHandler<EditRemarkCommand, RemarkResponse>
{
    public async Task<RemarkResponse> Handle(EditRemarkCommand cmd, CancellationToken ct)
    {
        var r = cmd.Request;
        var actor = cmd.ActorUserId;
        var today = DiaryClock.Today(clock);

        var remark = await DiaryMapper.GetVisibleAsync(repo, cmd.RemarkId, actor, ct);
        await DiaryMapper.EnsureAuthorMayChangeAsync(repo, remark, actor, ct);

        // ---- concurrency ----
        if (string.IsNullOrWhiteSpace(r.RowVersion)) throw new DebtCollectorDiaryValidationException("RowVersion is required.");
        byte[] version;
        try { version = Convert.FromBase64String(r.RowVersion); }
        catch (FormatException) { throw new DebtCollectorDiaryValidationException("RowVersion is not valid."); }
        if (!version.AsSpan().SequenceEqual(remark.RowVersion))
            throw new DebtCollectorDiaryConflictException("The remark was changed by someone else. Reload it and edit again.");

        // ---- fields (same rules as create) ----
        var comments = (r.Comments ?? string.Empty).Trim();
        if (comments.Length == 0) throw new DebtCollectorDiaryValidationException("Comments are required.");
        if (comments.Length > DiaryRules.MaxComments)
            throw new DebtCollectorDiaryValidationException($"Comments must not exceed {DiaryRules.MaxComments} characters.");
        if (!Enum.IsDefined(r.Visibility)) throw new DebtCollectorDiaryValidationException("Visibility is invalid.");

        var typeChanged = r.RemarkType != remark.RemarkType || r.RemarkSubType != remark.RemarkSubType;
        if (typeChanged && !DiaryCatalog.IsListed(await DiaryCatalog.LoadAsync(lookups, ct), r.RemarkType, r.RemarkSubType))
            throw new DebtCollectorDiaryValidationException(CreateRemarkCommandHandler.TypeMessage);

        // The date must be in the future when it is changed (A18); an unchanged, now overdue date does not block a comment edit.
        if (r.NextActionDate != remark.NextActionDate
            && DiaryRules.ValidateNextActionDate(remark.ActionType, r.NextActionDate, today) is { } dateError)
            throw new DebtCollectorDiaryValidationException(dateError);

        // ---- diff ----
        var before = DiaryRules.Snapshot(remark.RemarkType, remark.RemarkSubType, remark.Comments, remark.Visibility, remark.NextActionDate);
        var after = DiaryRules.Snapshot(r.RemarkType, r.RemarkSubType, comments, r.Visibility, r.NextActionDate);
        var (oldValues, newValues) = DiaryRules.Diff(before, after);
        if (newValues.Count == 0) return (await DiaryMapper.MapAsync(repo, new[] { remark }, today, ct))[0];

        var now = clock.UtcNow;
        remark.RemarkType = r.RemarkType;
        remark.RemarkSubType = r.RemarkSubType;
        remark.Comments = comments;
        remark.Visibility = r.Visibility;
        remark.NextActionDate = r.NextActionDate;
        remark.UpdatedAtUtc = now;
        repo.SetExpectedRowVersion(remark, version);
        repo.AddEdit(new DebtCollectorRemarkEdit
        {
            RemarkId = remark.Id, DiaryId = remark.DiaryId, EditorUserId = actor, EditedAtUtc = now,
            OldValuesJson = DiaryEditJson.Write(oldValues), NewValuesJson = DiaryEditJson.Write(newValues),
        });
        try { await repo.SaveAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new DebtCollectorDiaryConflictException("The remark was changed by someone else. Reload it and edit again.");
        }
        return (await DiaryMapper.MapAsync(repo, new[] { remark }, today, ct))[0];
    }
}
