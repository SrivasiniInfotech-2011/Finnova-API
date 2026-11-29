using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Finnova.Models.Contracts.ChallanProcessing;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Service.ChallanProcessing.Ports;

namespace Finnova.Service.ChallanProcessing.Domain;

public static class ChallanRules
{
    public static bool IsEligible(ReceiptForChallan receipt, ChallanListingRequest request)
    {
        var receiptTypeMatches = string.Equals(request.ReceiptType, "All", StringComparison.OrdinalIgnoreCase)
            || string.Equals(receipt.ReceiptType, request.ReceiptType, StringComparison.OrdinalIgnoreCase);
        var instrumentMatches = string.Equals(request.InstrumentType, "All", StringComparison.OrdinalIgnoreCase)
            || string.Equals(receipt.InstrumentType, request.InstrumentType, StringComparison.OrdinalIgnoreCase);
        var dateMatches = request.PastReceipts
            ? receipt.CreatedDate < request.ChallanDate
            : receipt.CreatedDate <= request.ChallanDate;
        return receipt.IsActive
            && !receipt.IsCancelled
            && !receipt.IsBounced
            && !receipt.IsChallaned
            && receiptTypeMatches
            && instrumentMatches
            && dateMatches;
    }

    public static IReadOnlyList<ReceiptForChallan> OrderAndPage(
        IEnumerable<ReceiptForChallan> receipts,
        ChallanListingRequest request)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var size = request.PageSize is < 1 or > 100 ? 10 : request.PageSize;
        return receipts
            .OrderBy(x => x.InstrumentDate)
            .ThenBy(x => x.ReceiptNumber)
            .ThenBy(x => x.ReceiptId)
            .Skip((page - 1) * size)
            .Take(size)
            .ToArray();
    }

    public static decimal CalculateTotal(IEnumerable<ReceiptForChallan> selected)
        => decimal.Round(selected.Sum(x => x.AmountInr), 2, MidpointRounding.ToEven);

    public static void EnsureValidSelection(IReadOnlyCollection<Guid> receiptIds)
    {
        if (receiptIds.Count == 0)
            throw new ChallanProcessingValidationException("No receipt was selected.");
        if (receiptIds.Distinct().Count() != receiptIds.Count)
            throw new ChallanProcessingValidationException("Duplicate receipts cannot be selected.");
    }

    public static void EnsureTransition(ChallanStatus current, ChallanStatus target)
    {
        var allowed = current switch
        {
            ChallanStatus.Draft => target == ChallanStatus.PostingPending,
            ChallanStatus.PostingPending => target is ChallanStatus.Approved or ChallanStatus.PostingFailed,
            ChallanStatus.Approved => target == ChallanStatus.Approved,
            ChallanStatus.PostingFailed => target is ChallanStatus.PostingFailed or ChallanStatus.Approved,
            _ => false
        };
        if (!allowed)
            throw new InvalidOperationException($"ERR-CHL-INVALID-STATUS:{current}:{target}");
    }

    public static string Fingerprint(GenerateChallanRequest request)
    {
        var canonical = JsonSerializer.Serialize(new
        {
            request.LineOfBusinessId,
            request.BranchId,
            request.ChallanDate,
            request.DepositBankId,
            request.ReceiptType,
            request.InstrumentType,
            request.PastReceipts,
            ReceiptIds = request.ReceiptIds.OrderBy(x => x).ToArray()
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}