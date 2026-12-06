using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.DemandProcessing.Ports;
using Finnova.Service.DocumentNumberControl.Commands.IssueNumber;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Service.CollectorDiary.Commands;

public sealed record CreateRemarkCommand(CreateRemarkRequest Request, Guid ActorUserId, string? IdempotencyKey)
    : IRequest<RemarkResponse>;

public sealed record CloseRemarkCommand(Guid RemarkId, string? Comments, Guid ActorUserId) : IRequest<RemarkResponse>;

public sealed class CreateRemarkCommandHandler(
    IDebtCollectorDiaryRepository repo, IMediator mediator, IClock clock)
    : IRequestHandler<CreateRemarkCommand, RemarkResponse>
{
    public const string DiaryDocumentType = "DebtCollectorDiary";

    public async Task<RemarkResponse> Handle(CreateRemarkCommand cmd, CancellationToken ct)
    {
        var r = cmd.Request;
        var actor = cmd.ActorUserId;
        var today = DiaryClock.Today(clock);
        var key = string.IsNullOrWhiteSpace(cmd.IdempotencyKey) ? null : cmd.IdempotencyKey.Trim();
        if (key is { Length: > 100 }) throw new DebtCollectorDiaryValidationException("Idempotency-Key must not exceed 100 characters.");

        if (key is not null && await repo.GetRemarkByKeyAsync(actor, key, ct) is { } stored)
            return await MapOneAsync(stored, today, ct);

        // ---- field validation ----
        var comments = (r.Comments ?? string.Empty).Trim();
        if (comments.Length == 0) throw new DebtCollectorDiaryValidationException("Comments are required.");
        if (comments.Length > DiaryRules.MaxComments)
            throw new DebtCollectorDiaryValidationException($"Comments must not exceed {DiaryRules.MaxComments} characters.");
        if (!DiaryRules.IsValidType(r.RemarkType, r.RemarkSubType))
            throw new DebtCollectorDiaryValidationException("Remarks Type and Sub-Type are required and must be a listed combination.");
        if (!Enum.IsDefined(r.ActionType)) throw new DebtCollectorDiaryValidationException("Action is invalid.");
        if (!Enum.IsDefined(r.Visibility)) throw new DebtCollectorDiaryValidationException("Visibility is invalid.");
        if (DiaryRules.ValidateNextActionDate(r.ActionType, r.NextActionDate, today) is { } dateError)
            throw new DebtCollectorDiaryValidationException(dateError);
        if (DiaryRules.ValidateStartEnd(r.NextActionStartDate, r.NextActionEndDate, today) is { } rangeError)
            throw new DebtCollectorDiaryValidationException(rangeError);

        // ---- account ----
        var account = await repo.GetAccountAsync(r.AccountId, ct)
            ?? throw new DebtCollectorDiaryNotFoundException("The account was not found.");
        if (account.Status != AccountStatus.Active) throw new DebtCollectorDiaryValidationException("The account must be active.");

        // ---- parent (reply / reassign / self follow-up of an inbox task) ----
        DebtCollectorRemark? parent = null;
        if (r.ParentRemarkId is { } pid)
        {
            parent = await DiaryMapper.GetVisibleAsync(repo, pid, actor, ct);
            if (parent.AccountId != account.Id) throw new DebtCollectorDiaryValidationException("The remark belongs to a different account.");
            if (parent.AssignedUserId != actor) throw new DebtCollectorDiaryForbiddenException("Only the assigned user can act on this remark.");
            if (r.ActionType != RemarkActionType.RemarksOnly && parent.TaskStatus != RemarkTaskStatus.Pending)
                throw new DebtCollectorDiaryConflictException("The remark is no longer pending.");
        }
        else
        {
            // A collector records remarks only for the accounts assigned to them (FRS 12.4.1). Other users are not restricted.
            var collector = await repo.GetCollectorByUserAsync(actor, ct);
            if (collector is not null && !await repo.IsAssignedToCollectorAsync(account.Id, collector.Id, ct))
                throw new DebtCollectorDiaryForbiddenException("The account is not assigned to you.");
        }

        // ---- assignment ----
        Guid? assignedUser = null, assignedBranch = null;
        if (r.ActionType == RemarkActionType.AssignCall)
        {
            if (r.AssignedBranchId is not { } br || r.AssignedUserId is not { } us)
                throw new DebtCollectorDiaryValidationException("Branch and User are required for Assign Call.");
            if (!await repo.BranchExistsAsync(br, ct)) throw new DebtCollectorDiaryValidationException("The branch was not found or is inactive.");
            if (!await repo.IsUserEligibleForBranchAsync(us, br, ct))
                throw new DebtCollectorDiaryValidationException("The user is not active or has no access to the selected branch.");
            assignedBranch = br;
            assignedUser = us;
        }
        else if (r.ActionType == RemarkActionType.SelfFollowUp)
        {
            assignedUser = actor;                       // FRS 12.6: the system selects the logged-in user
        }

        // ---- cheque ----
        var cheque = string.IsNullOrWhiteSpace(r.ChequeNumber) ? null : r.ChequeNumber.Trim();
        if (cheque is not null)
        {
            var ctx = await repo.GetAccountContextAsync(account.Id, ct);
            if (ctx is null || !ctx.ChequeReturns.Any(c => c.InstrumentNo == cheque))
                throw new DebtCollectorDiaryValidationException("The cheque is not a returned cheque of this account.");
        }

        // ---- diary (one per account) ----
        var diary = await repo.GetDiaryByAccountAsync(account.Id, ct) ?? await CreateDiaryAsync(account, actor, ct);

        var now = clock.UtcNow;
        var remark = new DebtCollectorRemark
        {
            DiaryId = diary.Id, AccountId = account.Id, RemarkType = r.RemarkType, RemarkSubType = r.RemarkSubType,
            Comments = comments, ActionType = r.ActionType, Visibility = r.Visibility, SenderUserId = actor,
            AssignedBranchId = assignedBranch, AssignedUserId = assignedUser,
            NextActionStartDate = r.NextActionStartDate, NextActionEndDate = r.NextActionEndDate, NextActionDate = r.NextActionDate,
            ChequeNumber = cheque, ParentRemarkId = parent?.Id, IdempotencyKey = key,
            TaskStatus = r.ActionType == RemarkActionType.RemarksOnly ? RemarkTaskStatus.None : RemarkTaskStatus.Pending,
            CreatedAtUtc = now, UpdatedAtUtc = now,
        };
        var ev = new DebtCollectorRemarkEvent { EventType = RemarkEventType.Created, ActorUserId = actor, ToUserId = assignedUser, OccurredAtUtc = now };

        DebtCollectorRemarkEvent? parentEvent = null;
        if (parent is not null)
        {
            var reassign = r.ActionType != RemarkActionType.RemarksOnly;
            if (reassign)
            {
                parent.TaskStatus = RemarkTaskStatus.Reassigned;
                parent.ClosedAtUtc = now;
                parent.ClosedByUserId = actor;
            }
            parent.UpdatedAtUtc = now;
            parentEvent = new DebtCollectorRemarkEvent
            {
                RemarkId = parent.Id, DiaryId = diary.Id, ActorUserId = actor, OccurredAtUtc = now,
                EventType = reassign ? RemarkEventType.Reassigned : RemarkEventType.Replied,
                FromUserId = parent.AssignedUserId, ToUserId = reassign ? assignedUser : null,
            };
        }

        try
        {
            await repo.AppendRemarkAsync(diary.Id, remark, ev, parent, parentEvent, ct);
        }
        catch (DbUpdateException)
        {
            // A concurrent request with the same Idempotency-Key may have won; return its remark.
            var winner = key is null ? null : await repo.GetRemarkByKeyAsync(actor, key, ct);
            if (winner is not null) return await MapOneAsync(winner, today, ct);
            throw new DebtCollectorDiaryConflictException("The remark could not be saved because of a concurrent change. Try again.");
        }

        return await MapOneAsync((await repo.GetRemarkAsync(remark.Id, ct))!, today, ct);
    }

    private async Task<RemarkResponse> MapOneAsync(DebtCollectorRemark remark, DateOnly today, CancellationToken ct)
        => (await DiaryMapper.MapAsync(repo, new[] { remark }, today, ct))[0];

    private async Task<DebtCollectorDiary> CreateDiaryAsync(LoanAccount account, Guid actor, CancellationToken ct)
    {
        if (account.LineOfBusinessId is not { } lob || account.BranchId is not { } branch)
            throw new DebtCollectorDiaryValidationException("The account has no Line of Business or Branch.");

        string number;
        try
        {
            number = (await mediator.Send(new IssueNumberCommand(
                DiaryDocumentType, NumberScope.Global, null, actor.ToString(), lob, branch, UseFallback: true), ct)).Number;
        }
        catch (Exception ex) when (ex is NumberingSchemeNotFoundException or NumberingSchemeInactiveException
                                      or NumberingSchemeValidationException or NumberSequenceExhaustedException)
        {
            throw new DebtCollectorDiaryNumberingException(
                $"No usable Document Number Control scheme is configured for {DiaryDocumentType}. Ask an administrator to configure one.");
        }

        var diary = new DebtCollectorDiary
        {
            DiaryNumber = number, AccountId = account.Id, AccountNumber = account.AccountNumber,
            CustomerName = account.CustomerNameSnapshot ?? account.AccountName,
            BranchId = account.BranchId, LineOfBusinessId = account.LineOfBusinessId, CreatedByUserId = actor,
        };
        // Lost the race to another first remark: use the winner's diary (one DNC number may be skipped, a gap is allowed).
        return await repo.TryAddDiaryAsync(diary, ct) ? diary : (await repo.GetDiaryByAccountAsync(account.Id, ct))!;
    }
}

public sealed class CloseRemarkCommandHandler(IDebtCollectorDiaryRepository repo, IClock clock)
    : IRequestHandler<CloseRemarkCommand, RemarkResponse>
{
    public async Task<RemarkResponse> Handle(CloseRemarkCommand cmd, CancellationToken ct)
    {
        var note = string.IsNullOrWhiteSpace(cmd.Comments) ? null : cmd.Comments.Trim();
        if (note is { Length: > DiaryRules.MaxComments })
            throw new DebtCollectorDiaryValidationException($"Comments must not exceed {DiaryRules.MaxComments} characters.");

        var remark = await DiaryMapper.GetVisibleAsync(repo, cmd.RemarkId, cmd.ActorUserId, ct);
        if (remark.AssignedUserId != cmd.ActorUserId && remark.SenderUserId != cmd.ActorUserId)
            throw new DebtCollectorDiaryForbiddenException("Only the assigned user or the sender can close this call.");
        if (remark.TaskStatus != RemarkTaskStatus.Pending)
            throw new DebtCollectorDiaryConflictException("The remark is not pending.");

        var now = clock.UtcNow;
        remark.TaskStatus = RemarkTaskStatus.Closed;
        remark.ClosedAtUtc = now;
        remark.ClosedByUserId = cmd.ActorUserId;
        remark.UpdatedAtUtc = now;
        repo.AddEvent(new DebtCollectorRemarkEvent
        {
            RemarkId = remark.Id, DiaryId = remark.DiaryId, EventType = RemarkEventType.Closed,
            ActorUserId = cmd.ActorUserId, FromUserId = remark.AssignedUserId, Note = note, OccurredAtUtc = now,
        });
        await repo.SaveAsync(ct);
        return (await DiaryMapper.MapAsync(repo, new[] { remark }, DiaryClock.Today(clock), ct))[0];
    }
}
