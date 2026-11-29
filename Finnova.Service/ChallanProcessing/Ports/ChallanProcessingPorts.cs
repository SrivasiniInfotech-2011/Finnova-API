using System.Security.Claims;
using Finnova.Models.Contracts.ChallanProcessing;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.ChallanProcessing.Ports;

public sealed record ReceiptForChallan(Guid ReceiptId, DateOnly InstrumentDate, DateOnly CreatedDate, string ReceiptNumber, string EntityCustomerCode, string EntityCustomerName, string? DraweeBank, string Location, decimal AmountInr, string ReceiptType, string? InstrumentType, bool IsActive, bool IsCancelled, bool IsBounced, bool IsChallaned)
{
    public Guid LineOfBusinessId { get; init; }
    public Guid BranchId { get; init; }
}
public sealed record ChallanPrintDocument(byte[] Content, string ContentType, string FileName);
public sealed record ChallanPrintModel(string ChallanNumber, DateOnly ChallanDate, string LineOfBusiness, string Branch, string DepositBank, IReadOnlyList<ChallanPrintRow> Rows, decimal TotalAmountInr, string ChallanStatus, string PostingStatus);
public sealed record ChallanPrintRow(string ReceiptNumber, string EntityCustomerCode, string EntityCustomerName, string? DraweeBank, string Location, DateOnly InstrumentDate, decimal AmountInr);
public sealed record ChallanPostingPayload(Challan Challan, IReadOnlyList<ChallanReceipt> Receipts, string RuleKey, ClaimsPrincipal Caller);
public sealed record JveAcceptedResult(Guid RequestId, string Status, bool ExistingEquivalentRequest);

public interface IChallanLookupReader
{
    Task<IReadOnlyList<LookupOption>> GetLinesOfBusinessAsync(CancellationToken ct);
    Task<IReadOnlyList<LookupOption>> GetBranchesAsync(Guid lineOfBusinessId, CancellationToken ct);
    Task<IReadOnlyList<LookupOption>> GetDepositBanksAsync(Guid lineOfBusinessId, Guid branchId, CancellationToken ct);
}
public interface IReceiptEligibilityReader
{
    Task<(IReadOnlyList<ReceiptForChallan> Items, int Total)> ListAsync(ChallanListingRequest request, CancellationToken ct);
    Task<IReadOnlyList<ReceiptForChallan>> GetForGenerationAsync(IReadOnlyCollection<Guid> receiptIds, ChallanListingRequest context, CancellationToken ct);
}
public interface IReceiptLockBoundary { Task MarkChallanedAsync(IReadOnlyCollection<Guid> receiptIds, Guid challanId, CancellationToken ct); }
public interface IChallanNumberSource { Task<string> AllocateAsync(Guid branchId, DateOnly challanDate, CancellationToken ct); }
public interface ICompanyContext { Task<Guid> GetCompanyIdAsync(Guid branchId, CancellationToken ct); }
public interface IJveStatusReader { Task<(ChallanPostingStatus Status, Guid? JournalId, string? FailureCode, string? FailureMessage)> GetAsync(Guid requestId, CancellationToken ct); }
public interface IJveChallanSubmissionAdapter { Task<JveAcceptedResult> SubmitApprovedAsync(ChallanPostingPayload payload, CancellationToken ct); Task<(ChallanPostingStatus Status, Guid? JournalId, string? FailureCode, string? FailureMessage)> GetStatusAsync(Guid requestId, CancellationToken ct); }
public interface IPayInSlipRenderer { Task<ChallanPrintDocument> RenderAsync(ChallanPrintModel model, CancellationToken ct); }
