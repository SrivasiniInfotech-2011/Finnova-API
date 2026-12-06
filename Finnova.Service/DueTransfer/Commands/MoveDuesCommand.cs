using FluentValidation;
using Finnova.Models.Contracts.DueTransfer;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.DemandProcessing.Ports;
using Finnova.Service.DueTransfer.Mappers;
using MediatR;

namespace Finnova.Service.DueTransfer.Commands;

public sealed record MoveDuesCommand(
    Guid LineOfBusinessId, Guid? BranchId, Guid FromDebtCollectorId, Guid? ToDebtCollectorId, BucketCategory? ToCategory,
    bool SelectAll, IReadOnlyList<Guid>? AccountIds, string? Remarks, string? IdempotencyKey,
    string ActorId, string CorrelationId) : IRequest<TransferDetailResponse>;

public class MoveDuesCommandValidator : AbstractValidator<MoveDuesCommand>
{
    public const int MaxAccounts = 10_000;

    public MoveDuesCommandValidator()
    {
        RuleFor(x => x.LineOfBusinessId).NotEmpty().WithMessage("Line of Business is required.");
        RuleFor(x => x.FromDebtCollectorId).NotEmpty().WithMessage("Source Debt Collector is required.");
        RuleFor(x => x).Must(x => x.ToDebtCollectorId.HasValue != x.ToCategory.HasValue)
            .WithMessage("Choose either a new Debt Collector or a new Category, not both and not neither.");
        RuleFor(x => x.ToCategory).IsInEnum().When(x => x.ToCategory.HasValue).WithMessage("Category is invalid.");
        RuleFor(x => x.Remarks).NotEmpty().WithMessage("Remarks are required.")
            .MaximumLength(500).WithMessage("Remarks must not exceed 500 characters.");
        RuleFor(x => x).Must(x => x.SelectAll || (x.AccountIds is { Count: > 0 }))
            .WithMessage("Select at least one account, or select all.");
        RuleFor(x => x.AccountIds).Must(ids => ids is null || ids.Count <= MaxAccounts)
            .WithMessage($"At most {MaxAccounts} accounts can be moved at once.");
        RuleFor(x => x.IdempotencyKey).MaximumLength(200);
        RuleFor(x => x.ActorId).NotEmpty();
    }
}

public sealed class MoveDuesCommandHandler(
    IDebtCollectorTransferRepository transfers,
    IDebtCollectionRepository collectionRepository,
    IOverdueAccountSource source,
    IAgingBucketRepository agingRepository,
    ILineOfBusinessReferencePort lobPort,
    IBranchReferencePort branchPort,
    IClock clock,
    ILocationRegionPort? regions = null)
    : IRequestHandler<MoveDuesCommand, TransferDetailResponse>
{
    private static readonly TimeZoneInfo BusinessZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
    private const int BatchSize = 1000;

    public async Task<TransferDetailResponse> Handle(MoveDuesCommand request, CancellationToken ct)
    {
        if (!await lobPort.ExistsActiveAsync(request.LineOfBusinessId, ct))
            throw new DueTransferValidationException("Line of Business was not found or is inactive.");
        if (request.BranchId is { } br && !await branchPort.ExistsActiveAsync(br, ct))
            throw new DueTransferValidationException("Branch was not found or is inactive.");

        var key = request.IdempotencyKey ?? $"transfer:{Guid.NewGuid():N}";
        if (await transfers.GetByKeyAsync(key, ct) is { } stored)
            return await BuildDetailAsync(stored, ct);

        var from = await collectionRepository.GetCollectorAsync(request.FromDebtCollectorId, ct)
            ?? throw new DueTransferValidationException("Source Debt Collector was not found.");

        var period = await source.GetLatestCompletedAsync(request.LineOfBusinessId, ct)
            ?? throw new DueTransferNotFoundException("No completed Demand run was found for the Line of Business.");

        var now = clock.UtcNow;
        var effective = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, BusinessZone));

        IReadOnlyDictionary<string, BucketCategory> slabCategory = new Dictionary<string, BucketCategory>();
        if (request.ToCategory is not null)
        {
            var configs = await agingRepository.GetAllCurrentAsync(ct);
            if (configs.Count == 0)
                throw new DueTransferConflictException("Aging buckets are not configured. Publish an Aging Bucket configuration first.");
            slabCategory = Finnova.Service.AgingBucket.Resolution.AgingBucketResolver.From(configs).CategoryByCode();
        }

        await using var tx = await collectionRepository.BeginTransactionAsync(ct);

        // Re-read inside the transaction so a concurrent assignment run cannot slip past the check (R4.2).
        var ids = request.SelectAll ? null : request.AccountIds!.Distinct().ToList();
        var assignments = await transfers.GetActiveForTransferAsync(
            request.LineOfBusinessId, request.BranchId, request.FromDebtCollectorId, period.Year, period.Month, ids, ct);
        if (assignments.Count == 0)
            throw new DueTransferConflictException("No dues of this Debt Collector were found in the latest Demand period.");
        if (ids is not null && assignments.Count != ids.Count)
            throw new DueTransferConflictException(
                "Some selected accounts are no longer assigned to this Debt Collector. Reload the list and try again.");
        if (assignments.Count > MoveDuesCommandValidator.MaxAccounts)
            throw new DueTransferValidationException($"At most {MoveDuesCommandValidator.MaxAccounts} accounts can be moved at once.");

        var regionOf = regions is null ? new Dictionary<Guid, Guid>() : (IReadOnlyDictionary<Guid, Guid>)await regions.GetBranchRegionMapAsync(ct);
        var accounts = assignments.Select(a => new TransferAccount(
            a.Id, a.AccountId, a.LineOfBusinessId, a.BranchId,
            regionOf.TryGetValue(a.BranchId, out var rg) ? rg : null, a.DebtCollectorId, a.DaySlabCode, a.OverdueAmount)).ToList();

        var activeCollectors = (await collectionRepository.GetActiveCollectorsAsync(ct))
            .ToDictionary(c => c.Id, c => new TransferCollector(c.Id, c.LineOfBusinessId, c.BranchId));

        TransferPlan plan;
        if (request.ToDebtCollectorId is { } toId)
        {
            plan = ManualTransferPlanner.PlanToCollector(accounts, toId, activeCollectors);
        }
        else
        {
            var rules = (await collectionRepository.GetActiveRulesAsync(ct))
                .Select(r => new TransferRule(r.Id, r.Code, r.DebtCollectorId, r.DaySlabCode,
                    r.LineOfBusinessId, r.BranchId, r.RegionId, r.Priority)).ToList();
            var load = await collectionRepository.GetActiveLoadByCollectorAsync(ct);
            plan = ManualTransferPlanner.PlanToCategory(accounts, request.ToCategory!.Value, rules, slabCategory, activeCollectors, load);
        }

        if (!plan.IsValid)
        {
            var message = string.Join(" ", plan.Errors);
            throw plan.CategoryNotPossible ? new DueTransferConflictException(message) : new DueTransferValidationException(message);
        }

        var header = new DebtCollectorDueTransfer
        {
            IdempotencyKey = key, LineOfBusinessId = request.LineOfBusinessId, BranchId = request.BranchId,
            FromDebtCollectorId = request.FromDebtCollectorId, ToDebtCollectorId = request.ToDebtCollectorId,
            ToCategory = request.ToCategory, DemandPeriodYear = period.Year, DemandPeriodMonth = period.Month,
            EffectiveDate = effective, Remarks = request.Remarks!.Trim(), AccountCount = plan.Moves.Count,
            TotalAmount = assignments.Sum(a => a.OverdueAmount), ActorId = request.ActorId,
            CorrelationId = request.CorrelationId, CreatedAtUtc = now,
        };
        if (!await transfers.TryAddAsync(header, ct))
        {
            // A concurrent request with the same key won. Roll back ours (no commit) and return the stored one.
            return await BuildDetailAsync((await transfers.GetByKeyAsync(key, ct))!, ct);
        }

        await ApplyAsync(header, plan, assignments, request, now, effective, ct);
        await tx.CommitAsync(ct);

        return await BuildDetailAsync(header, ct);
    }

    private async Task ApplyAsync(
        DebtCollectorDueTransfer header, TransferPlan plan, List<DebtCollectorAssignment> assignments,
        MoveDuesCommand request, DateTime now, DateOnly effective, CancellationToken ct)
    {
        var byId = assignments.ToDictionary(a => a.Id);
        var pending = 0;
        async Task FlushAsync(bool force = false)
        {
            if (pending >= BatchSize || (force && pending > 0))
            {
                await collectionRepository.SaveChangesAsync(ct);
                pending = 0;
            }
        }

        // Phase 1: close the old assignments first so the unique filtered index never sees two Active rows.
        foreach (var m in plan.Moves)
        {
            var old = byId[m.Account.AssignmentId];
            old.Status = AssignmentStatus.Superseded;
            old.ReleasedAtUtc = now;
            pending++;
            await FlushAsync();
        }
        await FlushAsync(force: true);

        // Phase 2: new Manual assignments and history rows.
        foreach (var m in plan.Moves)
        {
            var old = byId[m.Account.AssignmentId];
            var fresh = new DebtCollectorAssignment
            {
                AccountId = old.AccountId, CustomerId = old.CustomerId, BranchId = old.BranchId,
                LineOfBusinessId = old.LineOfBusinessId, DebtCollectorId = m.ToCollectorId,
                DaySlabCode = old.DaySlabCode, Severity = old.Severity, OverdueDays = old.OverdueDays,
                OverdueAmount = old.OverdueAmount, DemandPeriodYear = old.DemandPeriodYear,
                DemandPeriodMonth = old.DemandPeriodMonth, Status = AssignmentStatus.Active,
                Source = AssignmentSource.Manual, RuleId = m.RuleId, AssignmentRunId = null,
                BucketConfigVersion = old.BucketConfigVersion, AssignedAtUtc = now, AssignedBy = request.ActorId,
                CategoryOverride = request.ToCategory ?? old.CategoryOverride,
            };
            collectionRepository.AddAssignment(fresh);
            collectionRepository.AddHistory(new DebtCollectorAssignmentHistory
            {
                AssignmentId = fresh.Id, AccountId = fresh.AccountId,
                PreviousDebtCollectorId = old.DebtCollectorId, NewDebtCollectorId = m.ToCollectorId,
                Action = AssignmentAction.ManualReassigned, Source = AssignmentSource.Manual,
                ReasonCode = m.ReasonCode, Remarks = header.Remarks, RunId = null, ActorId = request.ActorId,
                OccurredAtUtc = now, DaySlabCode = fresh.DaySlabCode, OverdueDays = fresh.OverdueDays,
                TransferId = header.Id, EffectiveDate = effective, OverdueAmount = fresh.OverdueAmount,
            });
            pending += 2;
            await FlushAsync();
        }
        await FlushAsync(force: true);
    }

    private async Task<TransferDetailResponse> BuildDetailAsync(DebtCollectorDueTransfer t, CancellationToken ct)
    {
        var history = await transfers.GetHistoryAsync(t.Id, ct);
        var collectorIds = history.SelectMany(h => new[] { h.PreviousDebtCollectorId, h.NewDebtCollectorId })
            .Append(t.FromDebtCollectorId).Append(t.ToDebtCollectorId)
            .Where(x => x.HasValue).Select(x => x!.Value).ToList();
        var collectors = await collectionRepository.GetCollectorsByIdsAsync(collectorIds, ct);

        var period = await source.FindCompletedAsync(t.LineOfBusinessId, t.DemandPeriodYear, t.DemandPeriodMonth, ct);
        var displays = period is null
            ? new Dictionary<Guid, string>()
            : await transfers.GetAccountDisplaysAsync(period.RevisionIds, history.Select(h => h.AccountId).ToList(), ct);

        string? Code(Guid? id) => id is { } g && collectors.TryGetValue(g, out var c) ? c.Code : null;
        var lines = history.Select(h => new TransferLineResponse(
            h.AccountId, displays.GetValueOrDefault(h.AccountId), Code(h.PreviousDebtCollectorId), Code(h.NewDebtCollectorId),
            h.DaySlabCode, h.OverdueDays, h.OverdueAmount, h.ReasonCode)).ToList();
        return new TransferDetailResponse(t.ToResponse(collectors), lines);
    }
}
