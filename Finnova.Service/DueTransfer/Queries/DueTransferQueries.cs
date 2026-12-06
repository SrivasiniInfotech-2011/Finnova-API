using FluentValidation;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DueTransfer;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectorMaster.Rules;
using Finnova.Service.DueTransfer.Mappers;
using MediatR;

namespace Finnova.Service.DueTransfer.Queries;

// ---------- Candidates ----------
public sealed record GetTransferCandidatesQuery(
    Guid LineOfBusinessId, Guid? BranchId, Guid DebtCollectorId, int Page, int PageSize)
    : IRequest<TransferCandidatesResponse>;

public class GetTransferCandidatesQueryValidator : AbstractValidator<GetTransferCandidatesQuery>
{
    public GetTransferCandidatesQueryValidator()
    {
        RuleFor(x => x.LineOfBusinessId).NotEmpty().WithMessage("Line of Business is required.");
        RuleFor(x => x.DebtCollectorId).NotEmpty().WithMessage("Debt Collector is required.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public class GetTransferCandidatesQueryHandler(
    IDebtCollectorTransferRepository transfers, IDebtCollectionRepository collections, IOverdueAccountSource source)
    : IRequestHandler<GetTransferCandidatesQuery, TransferCandidatesResponse>
{
    public async Task<TransferCandidatesResponse> Handle(GetTransferCandidatesQuery q, CancellationToken ct)
    {
        var collector = await collections.GetCollectorAsync(q.DebtCollectorId, ct)
            ?? throw new DueTransferNotFoundException("Debt Collector was not found.");
        var period = await source.GetLatestCompletedAsync(q.LineOfBusinessId, ct)
            ?? throw new DueTransferNotFoundException("No completed Demand run was found for the Line of Business.");

        var (items, total, sum) = await transfers.SearchCandidatesAsync(
            q.LineOfBusinessId, q.BranchId, q.DebtCollectorId, period.Year, period.Month, q.Page, q.PageSize, ct);
        var displays = await transfers.GetAccountDisplaysAsync(period.RevisionIds, items.Select(i => i.AccountId).ToList(), ct);

        return new TransferCandidatesResponse(
            q.LineOfBusinessId, q.BranchId, collector.Id, collector.Code, collector.Name, period.Year, period.Month,
            total, sum,
            items.Select(i => new TransferCandidate(
                i.AccountId, displays.GetValueOrDefault(i.AccountId), i.BranchId, i.DaySlabCode, i.Severity,
                i.OverdueDays, i.OverdueAmount, i.Source.ToString(), i.CategoryOverride)).ToList(),
            q.Page, q.PageSize, (int)Math.Ceiling(total / (double)q.PageSize));
    }
}

// ---------- Eligible target collectors ----------
public sealed record GetEligibleTargetsQuery(Guid LineOfBusinessId, Guid? BranchId, Guid? ExcludeDebtCollectorId)
    : IRequest<List<TransferTargetOption>>;

public class GetEligibleTargetsQueryHandler(IDebtCollectionRepository collections)
    : IRequestHandler<GetEligibleTargetsQuery, List<TransferTargetOption>>
{
    public async Task<List<TransferTargetOption>> Handle(GetEligibleTargetsQuery q, CancellationToken ct)
    {
        var active = await collections.GetActiveCollectorsAsync(ct);
        return active
            .Where(c => c.Id != q.ExcludeDebtCollectorId)
            // A collector is eligible when it covers the filter. A blank Branch filter checks the LOB only.
            .Where(c => (c.LineOfBusinessId is null || c.LineOfBusinessId == q.LineOfBusinessId)
                        && (q.BranchId is null ? true : DebtCollectorScope.Covers(c.LineOfBusinessId, c.BranchId, q.LineOfBusinessId, q.BranchId.Value)))
            .Select(c => new TransferTargetOption(c.Id, c.Code, c.Name)).ToList();
    }
}

// ---------- History ----------
public sealed record GetTransfersPagedQuery(
    Guid? LineOfBusinessId, Guid? BranchId, Guid? FromDebtCollectorId, Guid? ToDebtCollectorId,
    DateOnly? FromDate, DateOnly? ToDate, int Page, int PageSize) : IRequest<PaginatedResponse<TransferResponse>>;

public class GetTransfersPagedQueryValidator : AbstractValidator<GetTransfersPagedQuery>
{
    public GetTransfersPagedQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x).Must(x => x.FromDate is null || x.ToDate is null || x.FromDate <= x.ToDate)
            .WithMessage("From date must not be after To date.");
    }
}

public class GetTransfersPagedQueryHandler(IDebtCollectorTransferRepository transfers, IDebtCollectionRepository collections)
    : IRequestHandler<GetTransfersPagedQuery, PaginatedResponse<TransferResponse>>
{
    public async Task<PaginatedResponse<TransferResponse>> Handle(GetTransfersPagedQuery q, CancellationToken ct)
    {
        // Dates are business dates (Asia/Kolkata, UTC+05:30, no daylight saving).
        DateTime? from = q.FromDate?.ToDateTime(TimeOnly.MinValue).AddHours(-5.5);
        DateTime? to = q.ToDate?.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-5.5);
        var (items, total) = await transfers.SearchAsync(
            new TransferFilter(q.LineOfBusinessId, q.BranchId, q.FromDebtCollectorId, q.ToDebtCollectorId, from, to),
            q.Page, q.PageSize, ct);
        var map = await collections.GetCollectorsByIdsAsync(
            items.SelectMany(i => new[] { i.FromDebtCollectorId, i.ToDebtCollectorId ?? Guid.Empty }).Where(x => x != Guid.Empty), ct);
        return new PaginatedResponse<TransferResponse>(
            items.Select(i => i.ToResponse(map)).ToList(), total, q.Page, q.PageSize,
            (int)Math.Ceiling(total / (double)q.PageSize));
    }
}

public sealed record GetTransferByIdQuery(Guid Id) : IRequest<TransferDetailResponse>;

public class GetTransferByIdQueryHandler(
    IDebtCollectorTransferRepository transfers, IDebtCollectionRepository collections, IOverdueAccountSource source)
    : IRequestHandler<GetTransferByIdQuery, TransferDetailResponse>
{
    public async Task<TransferDetailResponse> Handle(GetTransferByIdQuery q, CancellationToken ct)
    {
        var t = await transfers.GetAsync(q.Id, ct) ?? throw new DueTransferNotFoundException($"Transfer '{q.Id}' was not found.");
        var history = await transfers.GetHistoryAsync(t.Id, ct);
        var ids = history.SelectMany(h => new[] { h.PreviousDebtCollectorId, h.NewDebtCollectorId })
            .Append(t.FromDebtCollectorId).Append(t.ToDebtCollectorId)
            .Where(x => x.HasValue).Select(x => x!.Value).ToList();
        var map = await collections.GetCollectorsByIdsAsync(ids, ct);
        var period = await source.FindCompletedAsync(t.LineOfBusinessId, t.DemandPeriodYear, t.DemandPeriodMonth, ct);
        var displays = period is null
            ? new Dictionary<Guid, string>()
            : await transfers.GetAccountDisplaysAsync(period.RevisionIds, history.Select(h => h.AccountId).ToList(), ct);

        string? Code(Guid? id) => id is { } g && map.TryGetValue(g, out var c) ? c.Code : null;
        return new TransferDetailResponse(t.ToResponse(map), history.Select(h => new TransferLineResponse(
            h.AccountId, displays.GetValueOrDefault(h.AccountId), Code(h.PreviousDebtCollectorId), Code(h.NewDebtCollectorId),
            h.DaySlabCode, h.OverdueDays, h.OverdueAmount, h.ReasonCode)).ToList());
    }
}
