using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

/// <summary>
/// One diary per loan account (FINNOVA-70). The diary number comes from Document Number Control
/// (document type "DebtCollectorDiary"); remark references are "{DiaryNumber}-{Sequence:000}". Table "debt_collector_diaries".
/// </summary>
public class DebtCollectorDiary
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DiaryNumber { get; set; } = string.Empty;       // max 100, unique, DNC
    public Guid AccountId { get; set; }                           // LoanAccount.Id, unique (one diary per account)
    public string AccountNumber { get; set; } = string.Empty;     // snapshot, max 100
    public string CustomerName { get; set; } = string.Empty;      // snapshot, max 300
    public Guid? BranchId { get; set; }
    public Guid? LineOfBusinessId { get; set; }
    public int LastRemarkSequence { get; set; }                   // last used remark number; advanced under the row version
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public List<DebtCollectorRemark> Remarks { get; set; } = new();
}

/// <summary>One remark in a diary trail. Its author may edit it while the task is not closed (every edit is kept in <see cref="DebtCollectorRemarkEdit"/>). Table "debt_collector_remarks".</summary>
public class DebtCollectorRemark
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DiaryId { get; set; }
    public int Sequence { get; set; }                             // 1-based within the diary
    public string ReferenceNumber { get; set; } = string.Empty;   // "{DiaryNumber}-{Sequence:000}", unique
    public Guid AccountId { get; set; }
    public string RemarkType { get; set; } = string.Empty;        // max 30 (CRS, Collections, Delinquency, General)
    public string RemarkSubType { get; set; } = string.Empty;     // max 30
    public string Comments { get; set; } = string.Empty;          // max 500
    public RemarkActionType ActionType { get; set; }
    public RemarkVisibility Visibility { get; set; }
    public Guid SenderUserId { get; set; }                        // UserAccount.Id
    public Guid? AssignedBranchId { get; set; }                   // Location.Id
    public Guid? AssignedUserId { get; set; }                     // UserAccount.Id (self for SelfFollowUp)
    public DateOnly? NextActionStartDate { get; set; }
    public DateOnly? NextActionEndDate { get; set; }
    public DateOnly? NextActionDate { get; set; }
    public string? ChequeNumber { get; set; }                     // max 20, optional cheque return reference
    public Guid? ParentRemarkId { get; set; }
    public RemarkTaskStatus TaskStatus { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public string? IdempotencyKey { get; set; }                   // max 100, unique per sender when set
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();   // optimistic concurrency token for edits (409 on a stale version)
    public DebtCollectorDiary Diary { get; set; } = null!;
}

/// <summary>Append-only lifecycle trail of a remark (create, reassign, close, reply). Table "debt_collector_remark_events".</summary>
public class DebtCollectorRemarkEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RemarkId { get; set; }
    public Guid DiaryId { get; set; }
    public RemarkEventType EventType { get; set; }
    public Guid ActorUserId { get; set; }
    public Guid? FromUserId { get; set; }
    public Guid? ToUserId { get; set; }
    public string? Note { get; set; }                             // max 500
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Immutable history row written for each edit of a remark: only the fields that changed, as JSON objects of
/// field name to text value (old and new). Never updated or deleted. Table "debt_collector_remark_edits".
/// </summary>
public class DebtCollectorRemarkEdit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RemarkId { get; set; }
    public Guid DiaryId { get; set; }
    public Guid EditorUserId { get; set; }
    public string OldValuesJson { get; set; } = "{}";
    public string NewValuesJson { get; set; } = "{}";
    public DateTime EditedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Image (jpg or png) attached to a remark. The bytes live in blob storage; the row keeps metadata and the storage key
/// only. Deleting is a soft delete (the blob is kept). Table "debt_collector_remark_images".
/// </summary>
public class DebtCollectorRemarkImage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RemarkId { get; set; }
    public Guid DiaryId { get; set; }
    public string FileName { get; set; } = string.Empty;          // sanitised display name, max 200
    public string ContentType { get; set; } = string.Empty;       // image/jpeg or image/png, max 50
    public long SizeBytes { get; set; }
    public string StorageKey { get; set; } = string.Empty;        // key inside the diary image container, max 300
    public string ContentHash { get; set; } = string.Empty;       // SHA-256, lower-case hex, 64
    public Guid UploadedByUserId { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public Guid? DeletedByUserId { get; set; }
}
