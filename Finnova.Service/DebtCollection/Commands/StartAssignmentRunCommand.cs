using FluentValidation;
using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.AgingBucket.Resolution;
using Finnova.Service.DebtCollection.Engine;
using Finnova.Service.DemandProcessing.Ports;
using Finnova.Service.Mappers;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Finnova.Service.DebtCollection.Commands;

public sealed record StartAssignmentRunCommand(
    Guid LineOfBusinessId, int? PeriodYear, int? PeriodMonth, Guid? BranchId, bool DryRun,
    string? IdempotencyKey, AssignmentRunTrigger Trigger, string ActorId, string CorrelationId)
    : IRequest<AssignmentRunResultResponse>;

public class StartAssignmentRunCommandValidator : AbstractValidator<StartAssignmentRunCommand>
{
    public StartAssignmentRunCommandValidator()
    {
        RuleFor(x => x.LineOfBusinessId).NotEmpty().WithMessage("Line of Business is required.");
        RuleFor(x => x.PeriodYear).InclusiveBetween(2000, 2100).When(x => x.PeriodYear.HasValue)
            .WithMessage("Period year is invalid.");
        RuleFor(x => x.PeriodMonth).InclusiveBetween(1, 12).When(x => x.PeriodMonth.HasValue)
            .WithMessage("Period month must be from 1 to 12.");
        RuleFor(x => x).Must(x => x.PeriodYear.HasValue == x.PeriodMonth.HasValue)
            .WithMessage("Period year and month must be supplied together.");
        RuleFor(x => x.IdempotencyKey).MaximumLength(200).WithMessage("Idempotency key must not exceed 200 characters.");
        RuleFor(x => x.ActorId).NotEmpty();
    }
}

public sealed class StartAssignmentRunCommandHandler(
    IAgingBucketRepository agingRepository,
    IOverdueAccountSource source,
    IDebtCollectionRepository repository,
    ILineOfBusinessReferencePort lobPort,
    IBranchReferencePort branchPort,
    IClock clock,
    IOptions<DebtCollectionOptions> options,
    ILogger<StartAssignmentRunCommandHandler> logger,
    ILocationRegionPort? regions = null)
    : IRequestHandler<StartAssignmentRunCommand, AssignmentRunResultResponse>
{
    private static readonly DebtCollectorAllocationEngine Engine = new();
    private static readonly TimeZoneInfo BusinessZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    public async Task<AssignmentRunResultResponse> Handle(StartAssignmentRunCommand request, CancellationToken ct)
    {
        var opt = options.Value;
        var now = clock.UtcNow;

        if (!await lobPort.ExistsActiveAsync(request.LineOfBusinessId, ct))
            throw new DebtCollectionValidationException("Line of Business was not found or is inactive.");
        if (request.BranchId is { } branchId && !await branchPort.ExistsActiveAsync(branchId, ct))
            throw new DebtCollectionValidationException("Branch was not found or is inactive.");

        // Idempotent replay (R5.6). A Failed or stale Running run is retried on the same row.
        var key = request.IdempotencyKey ?? $"manual:{Guid.NewGuid():N}";
        DebtCollectorAssignmentRun? run = null;
        if (!request.DryRun)
        {
            var existing = await repository.GetRunByKeyAsync(key, ct);
            if (existing is not null)
            {
                var stale = existing.Status == AssignmentRunStatus.Running
                            && existing.StartedAtUtc < now.AddMinutes(-opt.StaleRunMinutes);
                if (existing.Status != AssignmentRunStatus.Failed && !stale)
                    return new AssignmentRunResultResponse(existing.ToResponse(), new());
                run = existing;
            }
        }

        var buckets = AgingBucketResolver.From(await agingRepository.GetAllCurrentAsync(ct));
        if (buckets.IsEmpty)
            throw new DebtCollectionConflictException("Aging buckets are not configured. Publish an Aging Bucket configuration first.");

        var period = request.PeriodYear is { } y && request.PeriodMonth is { } m
            ? await source.FindCompletedAsync(request.LineOfBusinessId, y, m, ct)
            : await source.GetLatestCompletedAsync(request.LineOfBusinessId, ct);
        if (period is null)
            throw new DebtCollectionNotFoundException("No completed Demand run was found for the Line of Business and period.");

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, BusinessZone));
        var accounts = await source.ReadAsync(period, request.BranchId, today, ct);

        // Region of each account comes from the Location Master tree (Branch -> Region ancestor).
        IReadOnlyDictionary<Guid, Guid> regionOf = regions is null
            ? new Dictionary<Guid, Guid>()
            : await regions.GetBranchRegionMapAsync(ct);
        accounts = accounts
            .Select(a => a with { RegionId = regionOf.TryGetValue(a.BranchId, out var rg) ? rg : null })
            .ToList();

        var collectors = await repository.GetActiveCollectorsAsync(ct);
        var collectorMap = collectors.ToDictionary(c => c.Id);
        var activeIds = collectors.Select(c => c.Id).ToHashSet();

        // A rule's blank LOB or Branch comes from the collector (master R7.2); a conflicting rule is skipped (R7.3).
        var rules = new List<AllocationRuleView>();
        foreach (var r in await repository.GetActiveRulesAsync(ct))
        {
            if (!collectorMap.TryGetValue(r.DebtCollectorId, out var c)) continue;
            if (r.LineOfBusinessId is { } rl && c.LineOfBusinessId is { } cl && rl != cl) continue;
            if (r.BranchId is { } rb && c.BranchId is { } cb && rb != cb) continue;
            if (r.RegionId is { } rr && c.BranchId is { } cbr && (!regionOf.TryGetValue(cbr, out var cr) || cr != rr)) continue;
            rules.Add(new AllocationRuleView(r.Id, r.Code, r.DebtCollectorId, r.DaySlabCode, r.Severity,
                r.LineOfBusinessId ?? c.LineOfBusinessId, r.BranchId ?? c.BranchId, r.Priority, r.MaxActiveAccounts, r.RegionId));
        }

        var currentEntities = await repository.GetActiveAssignmentsAsync(request.LineOfBusinessId, request.BranchId, ct);
        var currentByAccount = currentEntities.ToDictionary(x => x.AccountId);
        var views = currentEntities.ToDictionary(x => x.AccountId, x => new CurrentAssignmentView(
            x.Id, x.AccountId, x.DebtCollectorId, x.Source, x.DaySlabCode,
            OverdueAgeCalculator.PeriodIndex(x.DemandPeriodYear, x.DemandPeriodMonth)));
        var load = await repository.GetActiveLoadByCollectorAsync(ct);

        var decisions = Engine.Decide(accounts, buckets, rules, views, activeIds, load);
        var releases = period.IsFullyCompleted
            ? Engine.DecideReleases(views.Values, accounts.Select(a => a.AccountId).ToHashSet(),
                OverdueAgeCalculator.PeriodIndex(period.Year, period.Month))
            : Array.Empty<ReleaseDecision>();

        var isRetry = run is not null;
        run ??= new DebtCollectorAssignmentRun();
        Fill(run, request, period, buckets.MaxVersion, key, now, today);
        SetCounts(run, accounts.Count, decisions, releases.Count);
        run.Status = run.Unassigned > 0 ? AssignmentRunStatus.CompletedWithExceptions : AssignmentRunStatus.Completed;

        if (request.DryRun)
        {
            run.CompletedAtUtc = clock.UtcNow;
            var shown = decisions
                .OrderBy(d => d.Action == AssignmentAction.Unchanged)
                .Take(opt.DryRunDecisionLimit)
                .Select(d => d.ToResponse(collectorMap)).ToList();
            return new AssignmentRunResultResponse(run.ToResponse(dryRun: true), shown);
        }

        // Register the run first (own commit) so the unique key blocks a concurrent duplicate (R5.9).
        var finalStatus = run.Status;
        run.Status = AssignmentRunStatus.Running;
        if (isRetry)
            await repository.SaveChangesAsync(ct);
        else if (!await repository.TryAddRunAsync(run, ct))
            return new AssignmentRunResultResponse((await repository.GetRunByKeyAsync(key, ct) ?? run).ToResponse(), new());

        try
        {
            await using var tx = await repository.BeginTransactionAsync(ct);
            await ApplyAsync(run, request.ActorId, now, period, buckets.MaxVersion, decisions, releases,
                currentByAccount, Math.Max(100, opt.BatchSize), ct);
            run.Status = finalStatus;
            run.CompletedAtUtc = clock.UtcNow;
            await repository.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Debt collector assignment run {RunId} failed (correlation {CorrelationId}).",
                run.Id, request.CorrelationId);
            await repository.MarkRunFailedAsync(run.Id,
                "Assignment run failed. See the server log for the correlation id.", ct);
            throw;
        }

        var elapsed = clock.UtcNow - now;
        if (elapsed.TotalMinutes > opt.SlowRunWarnMinutes)
            logger.LogWarning("Assignment run {RunId} took {Minutes:F1} min; reports are due by next afternoon.",
                run.Id, elapsed.TotalMinutes);

        return new AssignmentRunResultResponse(run.ToResponse(), new());
    }

    private static void Fill(DebtCollectorAssignmentRun run, StartAssignmentRunCommand request,
        DemandPeriodRef period, int bucketVersion, string key, DateTime now, DateOnly asOf)
    {
        run.IdempotencyKey = key;
        run.Trigger = request.Trigger;
        run.LineOfBusinessId = request.LineOfBusinessId;
        run.BranchId = request.BranchId;
        run.PeriodYear = period.Year;
        run.PeriodMonth = period.Month;
        run.AsOfDate = asOf;
        run.DemandSourceKey = period.SourceKey;
        run.BucketConfigVersion = bucketVersion;
        run.ActorId = request.ActorId;
        run.CorrelationId = request.CorrelationId;
        run.StartedAtUtc = now;
        run.CompletedAtUtc = null;
        run.FailureReason = null;
    }

    private static void SetCounts(DebtCollectorAssignmentRun run, int evaluated,
        IReadOnlyList<AllocationDecision> decisions, int released)
    {
        run.Evaluated = evaluated;
        run.Assigned = decisions.Count(d => d.Action == AssignmentAction.Assigned);
        run.Reassigned = decisions.Count(d => d.Action == AssignmentAction.Reassigned);
        run.Unchanged = decisions.Count(d => d.Action == AssignmentAction.Unchanged);
        run.Unassigned = decisions.Count(d => d.Action == AssignmentAction.Unassigned);
        run.Released = released;
    }

    private async Task ApplyAsync(
        DebtCollectorAssignmentRun run, string actor, DateTime now, DemandPeriodRef period, int bucketVersion,
        IReadOnlyList<AllocationDecision> decisions, IReadOnlyList<ReleaseDecision> releases,
        IReadOnlyDictionary<Guid, DebtCollectorAssignment> currentByAccount, int batchSize, CancellationToken ct)
    {
        var pending = 0;
        async Task FlushAsync(bool force = false)
        {
            if (pending >= batchSize || (force && pending > 0))
            {
                await repository.SaveChangesAsync(ct);
                pending = 0;
            }
        }

        // Phase 1: close old assignments and refresh unchanged ones. Saved before any insert so the
        // unique filtered index never sees two Active rows for one account.
        foreach (var d in decisions)
        {
            if (d.PreviousAssignmentId is null) continue;
            var old = currentByAccount[d.Account.AccountId];
            switch (d.Action)
            {
                case AssignmentAction.Reassigned:
                    old.Status = AssignmentStatus.Superseded; old.ReleasedAtUtc = now; break;
                case AssignmentAction.Unassigned:
                    old.Status = AssignmentStatus.Released; old.ReleasedAtUtc = now; break;
                case AssignmentAction.Unchanged:
                    Refresh(old, d, period); break;
            }
            pending++;
            await FlushAsync();
        }

        foreach (var r in releases)
        {
            var old = currentByAccount[r.AccountId];
            old.Status = AssignmentStatus.Released;
            old.ReleasedAtUtc = now;
            repository.AddHistory(History(run.Id, actor, now, old.Id, r.AccountId, r.DebtCollectorId, null,
                AssignmentAction.Released, AssignmentReasonCodes.NoLongerOverdue, old.DaySlabCode, old.OverdueDays));
            pending += 2;
            await FlushAsync();
        }
        await FlushAsync(force: true);

        // Phase 2: new assignments and history rows.
        foreach (var d in decisions)
        {
            switch (d.Action)
            {
                case AssignmentAction.Assigned:
                case AssignmentAction.Reassigned:
                    var a = new DebtCollectorAssignment
                    {
                        AccountId = d.Account.AccountId, CustomerId = d.Account.CustomerId,
                        BranchId = d.Account.BranchId, LineOfBusinessId = d.Account.LineOfBusinessId,
                        DebtCollectorId = d.DebtCollectorId!.Value, DaySlabCode = d.DaySlabCode!,
                        Severity = d.Severity!.Value, OverdueDays = d.Account.OverdueDays,
                        OverdueAmount = d.Account.OverdueAmount, DemandPeriodYear = period.Year,
                        DemandPeriodMonth = period.Month, Status = AssignmentStatus.Active,
                        Source = AssignmentSource.Auto, RuleId = d.RuleId, AssignmentRunId = run.Id,
                        BucketConfigVersion = bucketVersion, AssignedAtUtc = now, AssignedBy = actor,
                    };
                    repository.AddAssignment(a);
                    repository.AddHistory(History(run.Id, actor, now, a.Id, a.AccountId,
                        d.PreviousDebtCollectorId, a.DebtCollectorId, d.Action, d.ReasonCode, a.DaySlabCode, a.OverdueDays));
                    pending += 2;
                    break;
                case AssignmentAction.Unassigned:
                    repository.AddHistory(History(run.Id, actor, now, null, d.Account.AccountId,
                        d.PreviousDebtCollectorId, null, AssignmentAction.Unassigned, d.ReasonCode,
                        d.DaySlabCode, d.Account.OverdueDays));
                    pending++;
                    break;
            }
            await FlushAsync();
        }
        await FlushAsync(force: true);
    }

    private static void Refresh(DebtCollectorAssignment a, AllocationDecision d, DemandPeriodRef period)
    {
        if (d.DaySlabCode is null || d.Severity is null || d.ConfigVersion is null) return;
        a.DaySlabCode = d.DaySlabCode;
        a.Severity = d.Severity.Value;
        a.OverdueDays = d.Account.OverdueDays;
        a.OverdueAmount = d.Account.OverdueAmount;
        a.DemandPeriodYear = period.Year;
        a.DemandPeriodMonth = period.Month;
        a.BucketConfigVersion = d.ConfigVersion.Value;
    }

    private static DebtCollectorAssignmentHistory History(
        Guid runId, string actor, DateTime now, Guid? assignmentId, Guid accountId,
        Guid? previous, Guid? next, AssignmentAction action, string reason, string? slab, int? days) => new()
    {
        RunId = runId, ActorId = actor, OccurredAtUtc = now, AssignmentId = assignmentId, AccountId = accountId,
        PreviousDebtCollectorId = previous, NewDebtCollectorId = next, Action = action,
        Source = AssignmentSource.Auto, ReasonCode = reason, DaySlabCode = slab, OverdueDays = days,
    };
}
