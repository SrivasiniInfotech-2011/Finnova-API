namespace Finnova.Models.Contracts.ChallanProcessing;

public sealed record LookupOption(Guid Id, string DisplayName);
public sealed record ChallanListingRequest(Guid LineOfBusinessId, Guid BranchId, DateOnly ChallanDate, Guid DepositBankId, string ReceiptType, string InstrumentType, bool PastReceipts, int Page, int PageSize);
public sealed record EligibleReceiptRow(Guid ReceiptId, DateOnly InstrumentDate, string ReceiptNumber, string EntityCustomerCode, string EntityCustomerName, string? DraweeBank, string Location, decimal AmountInr, string ReceiptType, string? InstrumentType, bool IsEligible);
public sealed record ChallanListingResponse(IReadOnlyList<EligibleReceiptRow> Items, int Page, int PageSize, int TotalCount, string CorrelationId);
public sealed record GenerateChallanRequest(Guid LineOfBusinessId, Guid BranchId, DateOnly ChallanDate, Guid DepositBankId, string ReceiptType, string InstrumentType, bool PastReceipts, IReadOnlyList<Guid> ReceiptIds, string IdempotencyKey);
public sealed record GenerateChallanResponse(Guid ChallanId, string ChallanNumber, int SelectedReceiptCount, decimal TotalAmountInr, string ChallanStatus, string PostingStatus, Guid? JveRequestId, Guid? JournalId, string CorrelationId);
public sealed record ChallanStatusResponse(Guid ChallanId, string ChallanNumber, string ChallanStatus, string PostingStatus, Guid? JveRequestId, Guid? JournalId, string? PostingFailureCode, string? PostingFailureMessage, DateTime UpdatedAtUtc);
