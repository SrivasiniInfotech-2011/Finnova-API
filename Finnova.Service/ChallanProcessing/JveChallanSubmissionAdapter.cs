using System.Security.Claims;
using System.Text.Json;
using Finnova.Models.Contracts.JVPosting;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Service.ChallanProcessing.Ports;
using Finnova.Service.JVPosting;

namespace Finnova.Service.ChallanProcessing;

public sealed class JveChallanSubmissionAdapter(
    JvPostingSubmissionService service,
    ICompanyContext companyContext,
    IJveStatusReader statusReader) : IJveChallanSubmissionAdapter
{
    public async Task<JveAcceptedResult> SubmitApprovedAsync(ChallanPostingPayload payload, CancellationToken ct)
    {
        var userId = payload.Caller.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var initiatingUserId))
            throw new ChallanProcessingAuthorizationException("Cashier identity is required for JVE submission.");
        var companyId = await companyContext.GetCompanyIdAsync(payload.Challan.BranchId, ct);
        var data = JsonSerializer.SerializeToElement(new
        {
            challanId = payload.Challan.Id,
            challanNo = payload.Challan.ChallanNumber,
            receiptIds = payload.Receipts.Select(x => x.ReceiptId).ToArray(),
            totalAmountInr = payload.Challan.TotalAmountInr,
            lineOfBusinessId = payload.Challan.LineOfBusinessId,
            branchId = payload.Challan.BranchId,
            challanDate = payload.Challan.ChallanDate,
            depositBankId = payload.Challan.DepositBankId,
            accountingIntent = "Dr Drawee Bank Clearing / Cr Cashier Account",
            routingSnapshots = payload.Receipts.Select(x => new
            {
                x.ReceiptId,
                x.RoutingSnapshot.RuleSetId,
                x.RoutingSnapshot.RuleVersion,
                x.RoutingSnapshot.MatchedDraweeBankKey,
                x.RoutingSnapshot.UsedOthers,
                x.RoutingSnapshot.DepositBankAccountId,
                x.RoutingSnapshot.DepositBankCode,
                x.RoutingSnapshot.DepositBankName,
                x.RoutingSnapshot.AccountNumberSnapshot,
                x.RoutingSnapshot.DraweeBankClearingGlReference,
                depositBankBranch = x.RoutingSnapshot.DepositBankBranch,
                micrCode = x.RoutingSnapshot.MicrCode,
                glCode = x.RoutingSnapshot.GlCode,
                slCode = x.RoutingSnapshot.SlCode,
                resolvedAtUtc = x.RoutingSnapshot.ResolvedAtUtc,
                correlationId = x.RoutingSnapshot.CorrelationId
            }).ToArray()
        });
        var request = new JvPostingSubmissionRequest(payload.Challan.Id, "Collections", null, payload.RuleKey, companyId, payload.Challan.BranchId, payload.Challan.ChallanDate, payload.Challan.ChallanDate, "INR", $"Bank Deposit Challan {payload.Challan.ChallanNumber}", data, "Person", initiatingUserId, null);
        var result = await service.SubmitAsync(request, payload.Caller, ct);
        return new JveAcceptedResult(result.RequestId, result.Status, result.ExistingEquivalentRequest);
    }

    public Task<(ChallanPostingStatus Status, Guid? JournalId, string? FailureCode, string? FailureMessage)> GetStatusAsync(Guid requestId, CancellationToken ct)
        => statusReader.GetAsync(requestId, ct);
}