using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

public sealed class Challan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ChallanNumber { get; set; } = string.Empty;
    public Guid LineOfBusinessId { get; set; }
    public Guid BranchId { get; set; }
    public Guid DepositBankId { get; set; }
    public string DepositBankNameSnapshot { get; set; } = string.Empty;
    public DateOnly ChallanDate { get; set; }
    public decimal TotalAmountInr { get; set; }
    public int SelectedReceiptCount { get; set; }
    public ChallanStatus Status { get; set; }
    public ChallanPostingStatus PostingStatus { get; set; }
    public Guid? JveRequestId { get; set; }
    public Guid? JveSubmissionClaimId { get; set; }
    public DateTime? JveSubmissionClaimExpiresAtUtc { get; set; }
    public Guid? JournalId { get; set; }
    public string? PostingFailureCode { get; set; }
    public string? PostingFailureMessage { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public ICollection<ChallanReceipt> Receipts { get; set; } = new List<ChallanReceipt>();
}

public sealed class ChallanReceipt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChallanId { get; set; }
    public Guid ReceiptId { get; set; }
    public decimal AmountInr { get; set; }
    public DateOnly InstrumentDate { get; set; }
    public string ReceiptNumberSnapshot { get; set; } = string.Empty;
    public string EntityCustomerCodeSnapshot { get; set; } = string.Empty;
    public string EntityCustomerNameSnapshot { get; set; } = string.Empty;
    public string? DraweeBankSnapshot { get; set; }
    public string LocationSnapshot { get; set; } = string.Empty;
    public RoutingSnapshot RoutingSnapshot { get; set; } = null!;
}

public sealed class RoutingSnapshot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChallanReceiptId { get; set; }
    public Guid RuleSetId { get; set; }
    public long RuleVersion { get; set; }
    public string MatchedDraweeBankKey { get; set; } = string.Empty;
    public bool UsedOthers { get; set; }
    public Guid DepositBankAccountId { get; set; }
    public string DepositBankCode { get; set; } = string.Empty;
    public string DepositBankName { get; set; } = string.Empty;
    public string AccountNumberSnapshot { get; set; } = string.Empty;
    public string? DepositBankBranch { get; set; }
    public string? MicrCode { get; set; }
    public string? GlCode { get; set; }
    public string? SlCode { get; set; }
    public string? DraweeBankClearingGlReference { get; set; }
    public DateTime ResolvedAtUtc { get; set; } = DateTime.UtcNow;
    public string CorrelationId { get; set; } = string.Empty;
}

public sealed class ChallanAuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ChallanId { get; set; }
    public Guid? ReceiptId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public string? SafeDetailsJson { get; set; }
}

public sealed class ChallanGenerationIdempotency
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Operation { get; set; } = "Generate";
    public string Key { get; set; } = string.Empty;
    public string Fingerprint { get; set; } = string.Empty;
    public Guid ChallanId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
