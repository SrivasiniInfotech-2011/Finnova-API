using System.Security.Claims;
using System.Text.Json;
using Finnova.Models.Contracts.ChallanProcessing;
using Finnova.Models.Contracts.ChallanRuleSets;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.ChallanProcessing.Domain;
using Finnova.Service.ChallanProcessing.Ports;
using Finnova.Service.ChallanRuleSet.Adapters;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Service.ChallanProcessing;

public sealed class ChallanProcessingService(
    IReceiptEligibilityReader receipts,
    IReceiptLockBoundary receiptLock,
    IReceiptChallanRoutingAdapter routingBoundary,    IChallanNumberSource numbers,
    IJveChallanSubmissionAdapter jve,
    IChallanProcessingRepository repository,
    IChallanAuditWriter audit,
    IChallanGenerationUnitOfWork unitOfWork,
    IChallanLookupReader lookups,
    IPayInSlipRenderer renderer)
{
    public Task<IReadOnlyList<LookupOption>> GetLinesOfBusinessAsync(CancellationToken ct) => lookups.GetLinesOfBusinessAsync(ct);
    public Task<IReadOnlyList<LookupOption>> GetBranchesAsync(Guid lobId, CancellationToken ct) => lookups.GetBranchesAsync(lobId, ct);
    public Task<IReadOnlyList<LookupOption>> GetDepositBanksAsync(Guid lobId, Guid branchId, CancellationToken ct) => lookups.GetDepositBanksAsync(lobId, branchId, ct);

    public async Task<ChallanListingResponse> ListAsync(ChallanListingRequest request, ClaimsPrincipal caller, string correlationId, CancellationToken ct)
    {
        ValidateListing(request);
        EnsureScope(caller, request.LineOfBusinessId, request.BranchId);
        var result = await receipts.ListAsync(request, ct);
        var page = ChallanRules.OrderAndPage(result.Items, request);
        var rows = page.Select(x => new EligibleReceiptRow(x.ReceiptId, x.InstrumentDate, x.ReceiptNumber, x.EntityCustomerCode, x.EntityCustomerName, x.DraweeBank, x.Location, x.AmountInr, x.ReceiptType, x.InstrumentType, true)).ToArray();
        await audit.AppendAsync(new ChallanAuditEntry { EventType = "ListingViewed", CorrelationId = correlationId, SafeDetailsJson = JsonSerializer.Serialize(new { request.LineOfBusinessId, request.BranchId, Count = result.Total }) }, ct);
        return new ChallanListingResponse(rows, request.Page < 1 ? 1 : request.Page, request.PageSize is < 1 or > 100 ? 10 : request.PageSize, result.Total, correlationId);
    }

    public async Task<GenerateChallanResponse> GenerateAsync(GenerateChallanRequest request, ClaimsPrincipal caller, string correlationId, CancellationToken ct)
    {
        ValidateGeneration(request);
        EnsureScope(caller, request.LineOfBusinessId, request.BranchId);
        var fingerprint = ChallanRules.Fingerprint(request);
        var actor = caller.FindFirstValue(ClaimTypes.NameIdentifier) ?? caller.FindFirstValue("sub")
            ?? throw new ChallanProcessingAuthorizationException("Cashier identity is required.");
        var context = new ChallanListingRequest(request.LineOfBusinessId, request.BranchId, request.ChallanDate, request.DepositBankId, request.ReceiptType, request.InstrumentType, request.PastReceipts, 1, 100);
        Challan challan;
        try
        {
            challan = await unitOfWork.ExecuteAsync(async transactionCt =>
            {
                // This read is inside the serializable transaction. The unique key below is
                // the final atomic claim for concurrent callers using the same idempotency key.
                var prior = await repository.FindIdempotencyAsync(request.IdempotencyKey, transactionCt);
                if (prior is not null)
                {
                    if (!string.Equals(prior.Fingerprint, fingerprint, StringComparison.Ordinal))
                        throw new ChallanProcessingConflictException("The Idempotency_Key is already used for different challan data.");
                    return await repository.GetAsync(prior.ChallanId, transactionCt)
                        ?? throw new ChallanProcessingNotFoundException("The original Challan was not found.");
                }

                var selected = (await receipts.GetForGenerationAsync(request.ReceiptIds.OrderBy(x => x).ToArray(), context, transactionCt)).OrderBy(x => x.ReceiptId).ToArray();
                var missing = request.ReceiptIds.Except(selected.Select(x => x.ReceiptId)).ToArray();
                var invalid = selected.Where(x => !ChallanRules.IsEligible(x, context)).Select(x => x.ReceiptId).ToArray();
                if (missing.Length > 0 || invalid.Length > 0)
                    throw new ChallanProcessingConflictException($"Receipt selection changed before commit: {string.Join(",", missing.Concat(invalid))}.");

                var memberships = new List<ChallanReceipt>();
                foreach (var receipt in selected)
                {
                    var route = await routingBoundary.ResolveAndPersistSnapshotAsync(receipt.ReceiptId, new ChallanRoutingResolveRequest(request.LineOfBusinessId, request.BranchId, request.DepositBankId, receipt.DraweeBank ?? string.Empty, request.ChallanDate, correlationId), transactionCt);
                    memberships.Add(new ChallanReceipt
                    {
                        ReceiptId = receipt.ReceiptId,
                        AmountInr = decimal.Round(receipt.AmountInr, 2, MidpointRounding.ToEven),
                        InstrumentDate = receipt.InstrumentDate,
                        ReceiptNumberSnapshot = receipt.ReceiptNumber,
                        EntityCustomerCodeSnapshot = receipt.EntityCustomerCode,
                        EntityCustomerNameSnapshot = receipt.EntityCustomerName,
                        DraweeBankSnapshot = receipt.DraweeBank,
                        LocationSnapshot = receipt.Location,
                        RoutingSnapshot = new RoutingSnapshot
                        {
                            RuleSetId = route.ChallanRuleSetId, RuleVersion = route.RuleVersion, MatchedDraweeBankKey = route.MatchedDraweeBankKey,
                            UsedOthers = route.UsedOthers, DepositBankAccountId = route.DepositBankAccountId, DepositBankCode = route.DepositBankCode,
                            DepositBankName = route.DepositBankName, AccountNumberSnapshot = route.AccountNumber, DepositBankBranch = route.DepositBankBranch,
                            MicrCode = route.MicrCode, GlCode = route.GlCode, SlCode = route.SlCode, DraweeBankClearingGlReference = route.GlCode,
                            ResolvedAtUtc = route.ResolvedAtUtc, CorrelationId = route.CorrelationId
                        }
                    });
                }
                var result = new Challan
                {
                    Id = Guid.NewGuid(), ChallanNumber = await numbers.AllocateAsync(request.BranchId, request.ChallanDate, transactionCt),
                    LineOfBusinessId = request.LineOfBusinessId, BranchId = request.BranchId, DepositBankId = request.DepositBankId,
                    DepositBankNameSnapshot = memberships.FirstOrDefault()?.RoutingSnapshot.DepositBankName ?? string.Empty,
                    ChallanDate = request.ChallanDate, TotalAmountInr = ChallanRules.CalculateTotal(selected), SelectedReceiptCount = memberships.Count,
                    Status = ChallanStatus.PostingPending, PostingStatus = ChallanPostingStatus.Ready, CreatedByUserId = actor, Receipts = memberships
                };
                await receiptLock.MarkChallanedAsync(request.ReceiptIds.OrderBy(x => x).ToArray(), result.Id, transactionCt);
                await repository.CommitGenerationAsync(result, new ChallanGenerationIdempotency { Key = request.IdempotencyKey, Fingerprint = fingerprint, ChallanId = result.Id }, transactionCt);
                await audit.AppendAsync(new ChallanAuditEntry { ChallanId = result.Id, EventType = "ChallanCommitted", ActorId = actor, CorrelationId = correlationId }, transactionCt);
                return result;
            }, ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is not null)
        {
            throw new ChallanProcessingConflictException("Another request already generated a Challan for the selected receipts.");
        }

        // A replay returns the committed record and must not submit a second JVE request.
        if (challan.JveRequestId is not null || challan.Status is ChallanStatus.Approved or ChallanStatus.PostingFailed)
            return ToResponse(challan, correlationId);
        try
        {
            foreach (var receipt in challan.Receipts)
                await routingBoundary.EnsureSnapshotBeforePostingAsync(receipt.ReceiptId, ct);
            var accepted = await jve.SubmitApprovedAsync(new ChallanPostingPayload(challan, challan.Receipts.ToArray(), "Collections.ChallanPayInSlip", caller), ct);
            await repository.MarkJveAcceptedAsync(challan.Id, accepted.RequestId, accepted.Status, ct);
            return ToResponse(await repository.GetAsync(challan.Id, ct) ?? challan, correlationId);
        }
        catch
        {
            await repository.MarkJveFailedAsync(challan.Id, "ERR-CHL-JVE-SUBMISSION", "JVE submission failed; the Challan remains locked for controlled recovery.", ct);
            await audit.AppendAsync(new ChallanAuditEntry { ChallanId = challan.Id, EventType = "JveSubmissionFailed", ActorId = actor, CorrelationId = correlationId, SafeDetailsJson = "{\"code\":\"ERR-CHL-JVE-SUBMISSION\"}" }, ct);
            throw new ChallanProcessingDependencyException($"JVE submission failed. Correlation ID: {correlationId}");
        }
    }

    public async Task<GenerateChallanResponse> RetryAsync(Guid challanId, ClaimsPrincipal caller, string correlationId, CancellationToken ct)
    {
        if (!caller.IsInRole("Operations") && !caller.HasClaim("permission", "collections.challan.recover"))
            throw new ChallanProcessingAuthorizationException("Operations authorization is required for Challan recovery.");
        var challan = await repository.GetAsync(challanId, ct) ?? throw new ChallanProcessingNotFoundException("Challan was not found.");
        EnsureScope(caller, challan.LineOfBusinessId, challan.BranchId);
        if (challan.JveRequestId is not null) return ToResponse(challan, correlationId);
        if (challan.Status != ChallanStatus.PostingFailed) throw new ChallanProcessingConflictException("Only a failed Challan can be recovered.");
        var claimId = Guid.NewGuid();
        var claimed = await repository.TryClaimJveSubmissionAsync(challanId, claimId, DateTime.UtcNow, DateTime.UtcNow.AddMinutes(2), ct);
        if (!claimed)
        {
            var current = await repository.GetAsync(challanId, ct);
            if (current?.JveRequestId is not null) return ToResponse(current, correlationId);
            throw new ChallanProcessingConflictException("Challan recovery is already in progress.");
        }
        challan = await repository.GetAsync(challanId, ct) ?? throw new ChallanProcessingNotFoundException("Challan was not found.");
        try
        {
            foreach (var receipt in challan.Receipts)
                await routingBoundary.EnsureSnapshotBeforePostingAsync(receipt.ReceiptId, ct);
            var accepted = await jve.SubmitApprovedAsync(new ChallanPostingPayload(challan, challan.Receipts.ToArray(), "Collections.ChallanPayInSlip", caller), ct);
            await repository.MarkJveAcceptedAsync(challan.Id, accepted.RequestId, accepted.Status, ct);
            return ToResponse(await repository.GetAsync(challan.Id, ct) ?? challan, correlationId);
        }
        catch (ChallanProcessingException)
        {
            await repository.MarkJveFailedAsync(challan.Id, "ERR-CHL-JVE-SUBMISSION", "JVE submission failed; the Challan remains locked for controlled recovery.", ct);
            throw;
        }
        catch
        {
            await repository.MarkJveFailedAsync(challan.Id, "ERR-CHL-JVE-SUBMISSION", "JVE submission failed; the Challan remains locked for controlled recovery.", ct);
            throw new ChallanProcessingDependencyException($"JVE submission failed. Correlation ID: {correlationId}");
        }
    }

    public async Task<ChallanStatusResponse> GetStatusAsync(Guid challanId, ClaimsPrincipal caller, CancellationToken ct)
    {
        var challan = await repository.GetAsync(challanId, ct) ?? throw new ChallanProcessingNotFoundException("Challan was not found.");
        EnsureScope(caller, challan.LineOfBusinessId, challan.BranchId);
        if (challan.JveRequestId is Guid requestId)
        {
            var result = await jve.GetStatusAsync(requestId, ct);
            await repository.SetPostingResultAsync(challanId, result.Status, result.JournalId, result.FailureCode, result.FailureMessage, ct);
            challan.PostingStatus = result.Status; challan.JournalId = result.JournalId; challan.PostingFailureCode = result.FailureCode; challan.PostingFailureMessage = result.FailureMessage;
        }
        return new(challan.Id, challan.ChallanNumber, challan.Status.ToString(), challan.PostingStatus.ToString(), challan.JveRequestId, challan.JournalId, challan.PostingFailureCode, challan.PostingFailureMessage, challan.UpdatedAtUtc);
    }

    public async Task<ChallanPrintDocument> PrintAsync(Guid challanId, ClaimsPrincipal caller, CancellationToken ct)
    {
        var challan = await repository.GetAsync(challanId, ct) ?? throw new ChallanProcessingNotFoundException("Challan was not found.");
        EnsureScope(caller, challan.LineOfBusinessId, challan.BranchId);
        if (!ChallanStatusRules.CanPrint(challan.Status, challan.PostingStatus)) throw new ChallanProcessingConflictException("The Challan is not approved for printing.");
        return await renderer.RenderAsync(new ChallanPrintModel(challan.ChallanNumber, challan.ChallanDate, challan.LineOfBusinessId.ToString(), challan.BranchId.ToString(), challan.DepositBankNameSnapshot, challan.Receipts.Select(x => new ChallanPrintRow(x.ReceiptNumberSnapshot, x.EntityCustomerCodeSnapshot, x.EntityCustomerNameSnapshot, x.DraweeBankSnapshot, x.LocationSnapshot, x.InstrumentDate, x.AmountInr)).ToArray(), challan.TotalAmountInr, challan.Status.ToString(), challan.PostingStatus.ToString()), ct);
    }

    private static void ValidateListing(ChallanListingRequest request) { if (request.LineOfBusinessId == Guid.Empty || request.BranchId == Guid.Empty || request.DepositBankId == Guid.Empty || request.ChallanDate == default) throw new ChallanProcessingValidationException("Line of Business, Branch, Date, and Deposit Bank are required."); }
    private static void ValidateGeneration(GenerateChallanRequest request) { ValidateListing(new ChallanListingRequest(request.LineOfBusinessId, request.BranchId, request.ChallanDate, request.DepositBankId, request.ReceiptType, request.InstrumentType, request.PastReceipts, 1, 100)); ChallanRules.EnsureValidSelection(request.ReceiptIds); if (string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw new ChallanProcessingValidationException("Idempotency_Key is required."); }
    private static GenerateChallanResponse ToResponse(Challan c, string correlationId) => new(c.Id, c.ChallanNumber, c.SelectedReceiptCount, c.TotalAmountInr, c.Status.ToString(), c.PostingStatus.ToString(), c.JveRequestId, c.JournalId, correlationId);

    private static void EnsureScope(ClaimsPrincipal caller, Guid lobId, Guid branchId)
    {
        var lob = caller.FindFirstValue("line_of_business_id") ?? caller.FindFirstValue("lob_id");
        var branch = caller.FindFirstValue("branch_id");
        if (caller.IsInRole("Operations") || caller.IsInRole("SystemAdmin")) return;
        if (lob is null || branch is null)
            throw new ChallanProcessingAuthorizationException("Line of Business and Branch scope claims are required.");
        if (!Guid.TryParse(lob, out var allowedLob) || allowedLob != lobId) throw new ChallanProcessingAuthorizationException("The caller is outside the requested Line of Business scope.");
        if (!Guid.TryParse(branch, out var allowedBranch) || allowedBranch != branchId) throw new ChallanProcessingAuthorizationException("The caller is outside the requested Branch scope.");
    }
}
