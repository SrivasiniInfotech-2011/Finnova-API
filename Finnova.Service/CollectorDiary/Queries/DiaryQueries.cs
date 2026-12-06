using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.DemandProcessing.Ports;
using MediatR;

namespace Finnova.Service.CollectorDiary.Queries;

public sealed record GetDiaryReferencesQuery(Guid ActorUserId) : IRequest<DiaryReferencesResponse>;
public sealed record SearchDiaryAccountsQuery(Guid ActorUserId, string? Search, Guid? BranchId) : IRequest<List<DiaryAccountOption>>;
public sealed record GetDiaryAccountContextQuery(Guid AccountId) : IRequest<DiaryAccountContext>;
public sealed record GetDiaryUsersQuery(Guid BranchId) : IRequest<List<DiaryUserOption>>;
public sealed record SearchRemarksQuery(
    Guid ActorUserId, RemarkListMode Mode, string? AccountNumber, string? DiaryNumber, string? CustomerName,
    DateOnly? FromDate, DateOnly? ToDate, bool PendingOnly, Guid? AccountId, int Page, int PageSize)
    : IRequest<PaginatedResponse<RemarkResponse>>;
public sealed record GetRemarkDetailQuery(Guid RemarkId, Guid ActorUserId) : IRequest<RemarkDetailResponse>;
public sealed record GetDiaryDetailQuery(Guid DiaryId, Guid ActorUserId) : IRequest<DiaryDetailResponse>;
public sealed record GetOdiQuery(Guid AccountId) : IRequest<OdiResponse>;
public sealed record GetSoaQuery(Guid AccountId) : IRequest<SoaResponse>;

public sealed class GetDiaryReferencesQueryHandler(IDebtCollectorDiaryRepository repo, IClock clock, ILookupReferencePort lookups)
    : IRequestHandler<GetDiaryReferencesQuery, DiaryReferencesResponse>
{
    public async Task<DiaryReferencesResponse> Handle(GetDiaryReferencesQuery q, CancellationToken ct)
    {
        var names = await repo.GetUserNamesAsync(new[] { q.ActorUserId }, ct);
        var collector = await repo.GetCollectorByUserAsync(q.ActorUserId, ct);
        return new DiaryReferencesResponse(
            await DiaryCatalog.LoadAsync(lookups, ct),
            await repo.GetBranchesAsync(ct),
            new DiaryCurrentUser(q.ActorUserId, names.GetValueOrDefault(q.ActorUserId, "Current user"), collector is not null, collector?.Id),
            DiaryClock.Today(clock));
    }
}

public sealed class SearchDiaryAccountsQueryHandler(IDebtCollectorDiaryRepository repo)
    : IRequestHandler<SearchDiaryAccountsQuery, List<DiaryAccountOption>>
{
    public async Task<List<DiaryAccountOption>> Handle(SearchDiaryAccountsQuery q, CancellationToken ct)
    {
        var collector = await repo.GetCollectorByUserAsync(q.ActorUserId, ct);
        return await repo.SearchAccountsAsync(q.Search, q.BranchId, collector?.Id, 25, ct);
    }
}

public sealed class GetDiaryAccountContextQueryHandler(IDebtCollectorDiaryRepository repo)
    : IRequestHandler<GetDiaryAccountContextQuery, DiaryAccountContext>
{
    public async Task<DiaryAccountContext> Handle(GetDiaryAccountContextQuery q, CancellationToken ct)
        => await repo.GetAccountContextAsync(q.AccountId, ct) ?? throw new DebtCollectorDiaryNotFoundException("The account was not found.");
}

public sealed class GetDiaryUsersQueryHandler(IDebtCollectorDiaryRepository repo)
    : IRequestHandler<GetDiaryUsersQuery, List<DiaryUserOption>>
{
    public Task<List<DiaryUserOption>> Handle(GetDiaryUsersQuery q, CancellationToken ct) => repo.GetUsersForBranchAsync(q.BranchId, ct);
}

public sealed class SearchRemarksQueryHandler(IDebtCollectorDiaryRepository repo, IClock clock)
    : IRequestHandler<SearchRemarksQuery, PaginatedResponse<RemarkResponse>>
{
    public async Task<PaginatedResponse<RemarkResponse>> Handle(SearchRemarksQuery q, CancellationToken ct)
    {
        if (q.Page < 1 || q.PageSize is < 1 or > 200) throw new DebtCollectorDiaryValidationException("Page must be 1 or more and page size 1 to 200.");
        if (q.FromDate is { } f && q.ToDate is { } t && t < f) throw new DebtCollectorDiaryValidationException("The end date must not be before the start date.");
        if (q.Mode == RemarkListMode.Query
            && string.IsNullOrWhiteSpace(q.AccountNumber) && string.IsNullOrWhiteSpace(q.DiaryNumber)
            && string.IsNullOrWhiteSpace(q.CustomerName) && q.AccountId is null)
            throw new DebtCollectorDiaryValidationException("Enter an Account number, Diary number or Customer name to search.");

        var (items, total) = await repo.SearchRemarksAsync(
            new RemarkFilter(q.ActorUserId, q.Mode, q.AccountNumber, q.DiaryNumber, q.CustomerName, q.FromDate, q.ToDate, q.PendingOnly, q.AccountId),
            q.Page, q.PageSize, ct);
        var data = await DiaryMapper.MapAsync(repo, items, DiaryClock.Today(clock), ct);
        return new PaginatedResponse<RemarkResponse>(data, total, q.Page, q.PageSize, (int)Math.Ceiling(total / (double)q.PageSize));
    }
}

public sealed class GetRemarkDetailQueryHandler(IDebtCollectorDiaryRepository repo, IClock clock)
    : IRequestHandler<GetRemarkDetailQuery, RemarkDetailResponse>
{
    public async Task<RemarkDetailResponse> Handle(GetRemarkDetailQuery q, CancellationToken ct)
    {
        var remark = await DiaryMapper.GetVisibleAsync(repo, q.RemarkId, q.ActorUserId, ct);
        var events = await repo.GetEventsAsync(remark.Id, ct);
        var edits = await repo.GetEditsAsync(remark.Id, ct);
        var images = await repo.GetImagesAsync(remark.Id, ct);
        var names = await repo.GetUserNamesAsync(
            events.SelectMany(e => new[] { e.ActorUserId, e.ToUserId ?? Guid.Empty })
                .Concat(edits.Select(e => e.EditorUserId)).Concat(images.Select(i => i.UploadedByUserId))
                .Where(x => x != Guid.Empty).ToList(), ct);
        var mapped = (await DiaryMapper.MapAsync(repo, new[] { remark }, DiaryClock.Today(clock), ct))[0];
        return new RemarkDetailResponse(mapped, events.Select(e => new RemarkEventResponse(
            e.Id, e.EventType, e.ActorUserId, names.GetValueOrDefault(e.ActorUserId, "Unknown user"),
            e.ToUserId is { } to ? names.GetValueOrDefault(to, "Unknown user") : null, e.Note, e.OccurredAtUtc)).ToList(),
            edits.Select(e => new RemarkEditResponse(
                e.Id, e.EditorUserId, names.GetValueOrDefault(e.EditorUserId, "Unknown user"), e.EditedAtUtc,
                DiaryEditJson.Read(e.OldValuesJson), DiaryEditJson.Read(e.NewValuesJson))).ToList(),
            images.Select(i => DiaryMapper.MapImage(i, names)).ToList(),
            DiaryRules.CanEdit(remark.SenderUserId, q.ActorUserId, remark.TaskStatus));
    }
}

public sealed class GetDiaryDetailQueryHandler(IDebtCollectorDiaryRepository repo, IClock clock)
    : IRequestHandler<GetDiaryDetailQuery, DiaryDetailResponse>
{
    public async Task<DiaryDetailResponse> Handle(GetDiaryDetailQuery q, CancellationToken ct)
    {
        var diary = await repo.GetDiaryAsync(q.DiaryId, ct) ?? throw new DebtCollectorDiaryNotFoundException("The diary was not found.");
        var remarks = await repo.GetVisibleRemarksOfDiaryAsync(diary.Id, q.ActorUserId, ct);
        return new DiaryDetailResponse(
            diary.Id, diary.DiaryNumber, diary.AccountId, diary.AccountNumber, diary.CustomerName, diary.CreatedAtUtc,
            await DiaryMapper.MapAsync(repo, remarks, DiaryClock.Today(clock), ct));
    }
}

/// <summary>Assumption A5: no ODI engine exists, so the ODI modal shows the stored Demand rows (latest 12 monthly periods).</summary>
public sealed class GetOdiQueryHandler(IDebtCollectorDiaryRepository repo)
    : IRequestHandler<GetOdiQuery, OdiResponse>
{
    public async Task<OdiResponse> Handle(GetOdiQuery q, CancellationToken ct)
    {
        var a = await repo.GetAccountAsync(q.AccountId, ct) ?? throw new DebtCollectorDiaryNotFoundException("The account was not found.");
        var rows = await repo.GetDemandRowsAsync(a.Id, 12, ct);
        var latest = rows.FirstOrDefault();
        return new OdiResponse(
            a.Id, a.AccountNumber, a.CustomerNameSnapshot ?? a.AccountName,
            "Monthly Demand rows (Overdue Interest as computed by Demand Processing)",
            latest?.Odi ?? 0m, latest?.PeriodYear, latest?.PeriodMonth,
            rows.Select(x => new OdiPeriodRow(x.PeriodYear, x.PeriodMonth, x.CurrentDue, x.Arrears, x.Odi, x.OtherCharges, x.TotalDemand)).ToList());
    }
}

/// <summary>Assumption A6: no ledger statement exists, so SOA is built from Demand rows (debits) and receipts (credits).</summary>
public sealed class GetSoaQueryHandler(IDebtCollectorDiaryRepository repo)
    : IRequestHandler<GetSoaQuery, SoaResponse>
{
    public async Task<SoaResponse> Handle(GetSoaQuery q, CancellationToken ct)
    {
        var a = await repo.GetAccountAsync(q.AccountId, ct) ?? throw new DebtCollectorDiaryNotFoundException("The account was not found.");
        var demands = (await repo.GetDemandRowsAsync(a.Id, 12, ct)).OrderBy(d => d.PeriodYear).ThenBy(d => d.PeriodMonth).ToList();
        var credits = await repo.GetReceiptCreditsAsync(a.Id, ct);

        var entries = new List<(DateOnly Date, int Order, string Type, string Reference, string Description, decimal Debit, decimal Credit)>();
        foreach (var d in demands)
        {
            var date = new DateOnly(d.PeriodYear, d.PeriodMonth, 1);
            var period = $"{d.PeriodYear}-{d.PeriodMonth:00}";
            if (d.CurrentDue != 0) entries.Add((date, 0, "Demand", period, "Instalment due", d.CurrentDue, 0m));
            if (d.TotalCharges != 0) entries.Add((date, 1, "Charges", period, "Overdue interest and other charges", d.TotalCharges, 0m));
        }
        var from = demands.Count > 0 ? new DateOnly(demands[0].PeriodYear, demands[0].PeriodMonth, 1) : DateOnly.MinValue;
        foreach (var c in credits.Where(c => c.Date >= from))
            entries.Add((c.Date, 2, "Receipt", c.DocNo, $"Receipt - {c.Component}", 0m, c.Amount));

        decimal balance = 0m;
        var lines = new List<SoaLine>();
        foreach (var e in entries.OrderBy(e => e.Date).ThenBy(e => e.Order).ThenBy(e => e.Reference, StringComparer.Ordinal))
        {
            balance += e.Debit - e.Credit;
            lines.Add(new SoaLine(e.Date, e.Type, e.Reference, e.Description, e.Debit, e.Credit, balance));
        }
        return new SoaResponse(
            a.Id, a.AccountNumber, a.CustomerNameSnapshot ?? a.AccountName,
            "Demand rows (debits) and receipts that are not cancelled, revoked or bounced (credits); not a ledger statement",
            lines.Sum(l => l.Debit), lines.Sum(l => l.Credit), balance, lines);
    }
}
