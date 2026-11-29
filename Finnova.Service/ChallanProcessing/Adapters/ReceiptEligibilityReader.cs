using Finnova.Models.Contracts.ChallanProcessing;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Service.ChallanProcessing.Ports;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Service.ChallanProcessing.Adapters;

public sealed class ReceiptEligibilityReader(FinnovaDbContext db) : IReceiptEligibilityReader
{
    private IQueryable<Receipt> BuildQuery(ChallanListingRequest request, IReadOnlyCollection<Guid>? ids)
    {
        var query = db.Receipts.AsNoTracking().Include(x => x.Cheque).Include(x => x.BankTransfer).AsQueryable()
            .Where(x => x.LineOfBusinessId == request.LineOfBusinessId
                && x.BranchId == request.BranchId
                // Bank-transfer receipts carry the authoritative deposit-bank account.
                // Cash and cheque receipts are assigned to the selected deposit bank by the challan.
                && (x.BankTransfer == null || x.BankTransfer.FaBankAccountId == request.DepositBankId)
                && !x.IsCancelled
                && !x.IsBounced
                && !x.IsChallaned
                && x.Status != ReceiptStatus.Revoked);

        if (ids is not null) query = query.Where(x => ids.Contains(x.Id));
        if (!string.Equals(request.ReceiptType, "All", StringComparison.OrdinalIgnoreCase))
        {
            var mode = request.ReceiptType.ToUpperInvariant() switch
            {
                "CASH" => ReceiptMode.Cash,
                "CHEQUE" => ReceiptMode.Cheque,
                "PDC" => ReceiptMode.BankTransfer,
                _ => (ReceiptMode?)null
            };
            if (mode is null) return query.Where(_ => false);
            query = query.Where(x => x.Mode == mode.Value);
        }

        if (!string.Equals(request.InstrumentType, "All", StringComparison.OrdinalIgnoreCase))
        {
            // Receipt stores the instrument detail only for cheque instruments. The current
            // FINNOVA-61 model has no separate instrument-type column, so non-cheque requests
            // fail closed instead of returning an unclassified instrument.
            if (string.Equals(request.InstrumentType, "Local", StringComparison.OrdinalIgnoreCase))
                query = query.Where(x => x.Mode == ReceiptMode.Cheque && x.Cheque != null);
            else
                query = query.Where(_ => false);
        }

        var cutoff = request.ChallanDate.ToDateTime(TimeOnly.MinValue);
        query = request.PastReceipts
            ? query.Where(x => x.CreatedAtUtc < cutoff)
            : query.Where(x => x.CreatedAtUtc <= cutoff.AddDays(1).AddTicks(-1));
        return query;
    }

    public async Task<(IReadOnlyList<ReceiptForChallan> Items, int Total)> ListAsync(ChallanListingRequest request, CancellationToken ct)
    {
        var receipts = await BuildQuery(request, null)
            .OrderBy(x => x.Cheque != null ? x.Cheque.InstrumentDate : x.DocDate)
            .ThenBy(x => x.DocNo).ThenBy(x => x.Id)
            .ToListAsync(ct);
        var mapped = receipts.Select(Map).ToArray();
        return (mapped, mapped.Length);
    }

    public async Task<IReadOnlyList<ReceiptForChallan>> GetForGenerationAsync(IReadOnlyCollection<Guid> receiptIds, ChallanListingRequest context, CancellationToken ct)
        => (await BuildQuery(context, receiptIds).ToListAsync(ct)).Select(Map).ToArray();

    private static ReceiptForChallan Map(Receipt x) => new(
        x.Id,
        x.Cheque?.InstrumentDate ?? x.DocDate,
        DateOnly.FromDateTime(x.CreatedAtUtc),
        x.DocNo,
        x.CustomerCode,
        x.CustomerName,
        x.Cheque?.DraweeBankCode,
        x.BranchName,
        x.DocAmount,
        x.Mode == ReceiptMode.Cash ? "Cash" : x.Mode == ReceiptMode.Cheque ? "Cheque" : "PDC",
        x.Cheque is null ? null : "Local",
        true,
        x.IsCancelled,
        x.IsBounced,
        x.IsChallaned)
    { LineOfBusinessId = x.LineOfBusinessId, BranchId = x.BranchId };
}

public sealed class ReceiptLockBoundary(FinnovaDbContext db) : IReceiptLockBoundary
{
    public async Task MarkChallanedAsync(IReadOnlyCollection<Guid> receiptIds, Guid challanId, CancellationToken ct)
    {
        var rows = await db.Receipts.Where(x => receiptIds.Contains(x.Id)).ToListAsync(ct);
        if (rows.Count != receiptIds.Count || rows.Any(x => x.IsCancelled || x.IsBounced || x.IsChallaned))
            throw new ChallanProcessingConflictException("One or more selected receipts are no longer eligible.");
        foreach (var receipt in rows)
        {
            receipt.IsChallaned = true;
            receipt.ChallanId = challanId;
            receipt.UpdatedAtUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
    }
}

public sealed class ChallanNumberSource : IChallanNumberSource
{
    public Task<string> AllocateAsync(Guid branchId, DateOnly challanDate, CancellationToken ct) => Task.FromResult($"CHL-{branchId.ToString("N")[..6].ToUpperInvariant()}-{challanDate:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}");
}

public sealed class CompanyContextAdapter(FinnovaDbContext db) : ICompanyContext
{
    public async Task<Guid> GetCompanyIdAsync(Guid branchId, CancellationToken ct) => await db.Receipts.AsNoTracking().Where(x => x.BranchId == branchId).Select(x => x.CompanyId).FirstOrDefaultAsync(ct);
}

public sealed class JveStatusReader(FinnovaDbContext db) : IJveStatusReader
{
    public async Task<(ChallanPostingStatus Status, Guid? JournalId, string? FailureCode, string? FailureMessage)> GetAsync(Guid requestId, CancellationToken ct)
    {
        var inbox = await db.JvPostingInboxes.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == requestId, ct);
        if (inbox is null) throw new ChallanProcessingNotFoundException("The JVE request was not found.");
        var status = inbox.Status switch
        {
            JvPostingStatus.Posted => ChallanPostingStatus.Posted,
            JvPostingStatus.Processing => ChallanPostingStatus.Processing,
            JvPostingStatus.DeadLetter or JvPostingStatus.Cancelled => ChallanPostingStatus.Failed,
            _ => ChallanPostingStatus.Ready
        };
        return (status, null, status == ChallanPostingStatus.Failed ? "ERR-JVE-FAILED" : null, status == ChallanPostingStatus.Failed ? "JVE rejected the posting request." : null);
    }
}
