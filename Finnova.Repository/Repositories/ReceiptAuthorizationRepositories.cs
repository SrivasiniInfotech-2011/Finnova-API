using Finnova.Models.Contracts.ReceiptAuthorization;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public sealed class ReceiptAuthorizationRepository(FinnovaDbContext db) : IReceiptAuthorizationRepository
{
    public async Task<(IReadOnlyList<ReceiptAuthorizationListItemResponse> Items, int TotalCount)> GetReviewPageAsync(
        ReceiptAuthorizationReviewFilter filter, string actorId, CancellationToken cancellationToken)
    {
        var query = db.Receipts.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(filter.ReceiptType) && Enum.TryParse<ReceiptType>(filter.ReceiptType, true, out var receiptType))
            query = query.Where(x => x.ReceiptType == receiptType);
        if (!string.IsNullOrWhiteSpace(filter.ReceiptMode) && Enum.TryParse<ReceiptMode>(filter.ReceiptMode, true, out var mode))
            query = query.Where(x => x.Mode == mode);
        if (filter.CollectionBranchId.HasValue) query = query.Where(x => x.BranchId == filter.CollectionBranchId.Value);
        if (!string.IsNullOrWhiteSpace(filter.CustomerCode)) query = query.Where(x => x.CustomerCode == filter.CustomerCode);
        if (!string.IsNullOrWhiteSpace(filter.DocumentNumber)) query = query.Where(x => x.DocNo == filter.DocumentNumber);
        if (filter.DocDateFrom.HasValue) query = query.Where(x => x.DocDate >= filter.DocDateFrom.Value);
        if (filter.DocDateTo.HasValue) query = query.Where(x => x.DocDate <= filter.DocDateTo.Value);
        if (!string.IsNullOrWhiteSpace(filter.MakerUserId)) query = query.Where(x => x.CreatedBy == filter.MakerUserId);
        if (filter.AuthorizationDecision.HasValue) query = query.Where(x => x.AuthorizationDecision == filter.AuthorizationDecision.Value);
        if (filter.PostingStatus.HasValue) query = query.Where(x => x.PostingStatus == filter.PostingStatus.Value);

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.DocDate).ThenByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((Math.Max(filter.Page, 1) - 1) * Math.Max(filter.PageSize, 1)).Take(Math.Min(Math.Max(filter.PageSize, 1), 100))
            .Select(x => new ReceiptAuthorizationListItemResponse(
                x.Id, x.DocNo, x.DocDate, x.CreatedBy, x.CustomerCode, x.BranchCode, x.DocAmount,
                x.ReceiptType.ToString(), x.Mode.ToString(), x.AuthorizationDecision, x.PostingStatus, Version(x.RowVersion)))
            .ToListAsync(cancellationToken);
        return (rows, total);
    }

    public Task<Receipt?> GetForDecisionAsync(Guid receiptId, CancellationToken cancellationToken) =>
        Detail().FirstOrDefaultAsync(x => x.Id == receiptId, cancellationToken);

    public async Task<ReceiptAuthorizationReviewResponse?> GetReviewAsync(Guid receiptId, string actorId, CancellationToken cancellationToken)
    {
        var receipt = await Detail().FirstOrDefaultAsync(x => x.Id == receiptId, cancellationToken);
        if (receipt is null) return null;
        var audit = await db.ReceiptAuthorizationAuditEntries.AsNoTracking().Where(x => x.ReceiptId == receiptId)
            .OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id)
            .Select(x => new ReceiptAuthorizationAuditEntryResponse(x.Id, x.EntryKind, x.PriorAuthorizationDecision,
                x.NewAuthorizationDecision, x.PriorPostingStatus, x.NewPostingStatus, x.MakerUserId, x.CheckerUserId,
                x.OccurredAtUtc, x.CorrelationId, x.PostingRequestId, x.CanonicalJournalId, x.SafeOutcomeCode, x.Reason, x.ChangeSummary))
            .ToListAsync(cancellationToken);
        var lines = receipt.Lines.OrderBy(x => x.LineNo).Select(x => new ReceiptAuthorizationLineResponse(
            x.Id, x.LineNo, x.LoanAccountId, x.PrimeAccountNo, x.ComponentCode, x.Amount,
            Guid.Empty, "Unresolved", ReceiptBranchRelationship.InterBranch)).ToArray();
        var print = new ReceiptPrintEligibilityResponse(receipt.Id, false, "AUTHORIZATION_REQUIRED",
            "Regular printing is unavailable until the receipt is authorized.", receipt.PostingRequestId, receipt.CanonicalJournalId, false);
        return new ReceiptAuthorizationReviewResponse(receipt.Id, receipt.DocNo, receipt.DocDate, receipt.ValueDate,
            receipt.ReceiptType.ToString(), receipt.Mode.ToString(), receipt.CurrencyCode, receipt.DocAmount, receipt.CustomerCode,
            receipt.CustomerName, receipt.CreatedBy, receipt.BranchCode, receipt.AuthorizationDecision, receipt.PostingStatus,
            receipt.AuthorizationRequired, receipt.AuthorizationRuleId, receipt.AuthorizationRuleVersion, Version(receipt.RowVersion),
            lines, audit, print);
    }

    public Task<int> CompareAndSetDecisionAsync(Guid receiptId, string expectedVersion, AuthorizationDecision expectedDecision,
        PostingStatus expectedPostingStatus, AuthorizationDecision newDecision, PostingStatus newPostingStatus, CancellationToken cancellationToken)
    {
        var version = VersionBytes(expectedVersion);
        return db.Receipts.Where(x => x.Id == receiptId && x.AuthorizationDecision == expectedDecision &&
                x.PostingStatus == expectedPostingStatus && x.RowVersion == version)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.AuthorizationDecision, newDecision)
                .SetProperty(x => x.PostingStatus, newPostingStatus)
                .SetProperty(x => x.Status, newDecision == AuthorizationDecision.Authorized ? ReceiptStatus.Authorized : ReceiptStatus.Revoked)
                .SetProperty(x => x.UpdatedAtUtc, DateTime.UtcNow), cancellationToken);
    }

    private IQueryable<Receipt> Detail() => db.Receipts.AsNoTracking().AsSplitQuery().Include(x => x.Lines);
    internal static string Version(byte[] value) => value.Length == 0 ? string.Empty : Convert.ToBase64String(value);
    internal static byte[] VersionBytes(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Array.Empty<byte>();
        try { return Convert.FromBase64String(value); } catch (FormatException) { return System.Text.Encoding.UTF8.GetBytes(value); }
    }
}

public sealed class ReceiptAuthorizationRequestRepository(FinnovaDbContext db) : IReceiptAuthorizationRequestRepository
{
    public Task<ReceiptAuthorizationRequest?> GetByClientRequestIdAsync(Guid clientRequestId, CancellationToken cancellationToken) =>
        db.ReceiptAuthorizationRequests.FirstOrDefaultAsync(x => x.ClientRequestId == clientRequestId, cancellationToken);
    public void Add(ReceiptAuthorizationRequest request) => db.ReceiptAuthorizationRequests.Add(request);
}

public sealed class ReceiptAuthorizationAuditRepository(FinnovaDbContext db) : IReceiptAuthorizationAuditRepository
{
    public void Add(ReceiptAuthorizationAuditEntry entry) => db.ReceiptAuthorizationAuditEntries.Add(entry);
    public async Task<IReadOnlyList<ReceiptAuthorizationAuditEntryResponse>> GetByReceiptIdAsync(Guid receiptId, CancellationToken cancellationToken) =>
        await db.ReceiptAuthorizationAuditEntries.AsNoTracking().Where(x => x.ReceiptId == receiptId)
            .OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id)
            .Select(x => new ReceiptAuthorizationAuditEntryResponse(x.Id, x.EntryKind, x.PriorAuthorizationDecision, x.NewAuthorizationDecision,
                x.PriorPostingStatus, x.NewPostingStatus, x.MakerUserId, x.CheckerUserId, x.OccurredAtUtc, x.CorrelationId,
                x.PostingRequestId, x.CanonicalJournalId, x.SafeOutcomeCode, x.Reason, x.ChangeSummary)).ToListAsync(cancellationToken);
    public async Task<ReceiptTraceResponse?> GetTraceAsync(Guid receiptId, string actorId, CancellationToken cancellationToken)
    {
        var receipt = await db.Receipts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == receiptId, cancellationToken);
        if (receipt is null) return null;
        var audit = await GetByReceiptIdAsync(receiptId, cancellationToken);
        return new ReceiptTraceResponse(receiptId, audit, receipt.PostingRequestId, receipt.CanonicalJournalId, receipt.PostingStatus,
            receipt.AuthorizationDecision == AuthorizationDecision.Authorized && receipt.PostingStatus == PostingStatus.Posted && receipt.CanonicalJournalId.HasValue);
    }
}

public sealed class ReceiptPostingReconciliationRepository(FinnovaDbContext db) : IReceiptPostingReconciliationRepository
{
    public Task<Receipt?> GetForReconciliationAsync(Guid receiptId, CancellationToken cancellationToken) =>
        db.Receipts.FirstOrDefaultAsync(x => x.Id == receiptId, cancellationToken);

    public Task<int> ApplyStatusCompareAndSetAsync(Guid receiptId, Guid postingRequestId, string receiptVersionOrHash,
        string payloadHash, PostingStatus expected, PostingStatus next, Guid? canonicalJournalId, string? safeOutcomeCode,
        string? recoveryReference, CancellationToken cancellationToken)
    {
        var version = ReceiptAuthorizationRepository.VersionBytes(receiptVersionOrHash);
        var query = db.Receipts.Where(x => x.Id == receiptId && x.PostingRequestId == postingRequestId &&
            x.PostingPayloadHash == payloadHash && x.PostingStatus == expected &&
            (x.RowVersion == version || x.PostingPayloadHash == receiptVersionOrHash));
        return query.ExecuteUpdateAsync(update => update.SetProperty(x => x.PostingStatus, next)
            .SetProperty(x => x.CanonicalJournalId, canonicalJournalId)
            .SetProperty(x => x.PostingFailureCode, safeOutcomeCode)
            .SetProperty(x => x.PostingRecoveryReference, recoveryReference)
            .SetProperty(x => x.PostingUpdatedAtUtc, DateTime.UtcNow)
            .SetProperty(x => x.UpdatedAtUtc, DateTime.UtcNow), cancellationToken);
    }
}
