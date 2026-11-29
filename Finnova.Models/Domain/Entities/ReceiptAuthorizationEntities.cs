using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

public sealed class ReceiptAuthorizationRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientRequestId { get; set; }
    public Guid ReceiptId { get; set; }
    public ReceiptAuthorizationAction Action { get; set; }
    public string ExpectedVersion { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string OutcomeStatus { get; set; } = string.Empty;
    public AuthorizationDecision AuthorizationDecision { get; set; }
    public PostingStatus PostingStatus { get; set; }
    public Guid? PostingRequestId { get; set; }
    public Guid? AuditEntryId { get; set; }
    public string ResponseSnapshotJson { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public sealed class ReceiptAuthorizationAuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReceiptId { get; set; }
    public ReceiptAuthorizationAuditKind EntryKind { get; set; }
    public AuthorizationDecision? PriorAuthorizationDecision { get; set; }
    public AuthorizationDecision? NewAuthorizationDecision { get; set; }
    public PostingStatus? PriorPostingStatus { get; set; }
    public PostingStatus? NewPostingStatus { get; set; }
    public string MakerUserId { get; set; } = string.Empty;
    public string? CheckerUserId { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public string ExpectedVersion { get; set; } = string.Empty;
    public Guid? ClientRequestId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public Guid? PostingRequestId { get; set; }
    public Guid? CanonicalJournalId { get; set; }
    public string? SafeOutcomeCode { get; set; }
    public string? Reason { get; set; }
    public string ChangeSummary { get; set; } = string.Empty;
}