using Finnova.Models.Contracts.ReceiptAuthorization;
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.ReceiptAuthorization.Mappers;

public static class ReceiptAuthorizationMapper
{
    public static ReceiptPrintEligibilityResponse Print(Guid receiptId, bool allowed, string code, string reason, Guid? requestId, Guid? journalId, bool preview = false)
        => new(receiptId, allowed, code, reason, requestId, journalId, preview);

    public static ReceiptAuthorizationDecisionResponse Decision(Guid receiptId, AuthorizationDecision decision, PostingStatus posting, string actor, DateTime atUtc, string version, Guid clientRequestId, Guid? requestId, Guid? journalId, string? message)
        => new(receiptId, decision, posting, actor, atUtc, version, clientRequestId, requestId, journalId, message, false);
}