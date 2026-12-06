using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.DebtCollectorDiary;

public sealed record IdName(Guid Id, string Name);

public sealed record RemarkSubTypeOption(string Code, string Label);

/// <summary>A remark type and its sub-types, both read from Lookup Master (module Collections).</summary>
public sealed record RemarkTypeOption(string Code, string Label, List<RemarkSubTypeOption> SubTypes);

public sealed record DiaryCurrentUser(Guid Id, string Name, bool IsCollector, Guid? CollectorId);

public sealed record DiaryReferencesResponse(
    List<RemarkTypeOption> RemarkTypes, List<IdName> Branches, DiaryCurrentUser CurrentUser, DateOnly BusinessDate);

public sealed record DiaryUserOption(Guid Id, string UserCode, string Name);

public sealed record DiaryAccountOption(
    Guid Id, string AccountNumber, string CustomerName, Guid? BranchId, string? BranchName,
    Guid? LineOfBusinessId, string? LineOfBusinessName, bool AssignedToMe);

public sealed record ChequeReturnItem(string InstrumentNo, DateOnly InstrumentDate, string DraweeBankName, decimal Amount, string ReceiptDocNo);

public sealed record DiaryAccountContext(
    Guid AccountId, string AccountNumber, string CustomerName, Guid? BranchId, string? BranchName,
    Guid? LineOfBusinessId, string? LineOfBusinessName, string AccountStatus,
    Guid? DiaryId, string? DiaryNumber, int RemarkCount, int PendingCount,
    string? CollectorCode, string? CollectorName, List<ChequeReturnItem> ChequeReturns);

public sealed record CreateRemarkRequest(
    Guid AccountId, string RemarkType, string RemarkSubType, string Comments, RemarkActionType ActionType,
    RemarkVisibility Visibility, Guid? AssignedBranchId, Guid? AssignedUserId,
    DateOnly? NextActionStartDate, DateOnly? NextActionEndDate, DateOnly? NextActionDate,
    string? ChequeNumber, Guid? ParentRemarkId);

public sealed record CloseRemarkRequest(string? Comments);

/// <summary>Author edit of own remark. <paramref name="RowVersion"/> is the value returned with the remark (base64).</summary>
public sealed record EditRemarkRequest(
    string RemarkType, string RemarkSubType, string Comments, RemarkVisibility Visibility, DateOnly? NextActionDate, string RowVersion);

public sealed record RemarkResponse(
    Guid Id, Guid DiaryId, string DiaryNumber, int Sequence, string ReferenceNumber,
    Guid AccountId, string AccountNumber, string CustomerName,
    string RemarkType, string RemarkSubType, string Comments, RemarkActionType ActionType, RemarkVisibility Visibility,
    Guid SenderUserId, string SenderName, Guid? AssignedBranchId, string? AssignedBranchName,
    Guid? AssignedUserId, string? AssignedUserName,
    DateOnly? NextActionStartDate, DateOnly? NextActionEndDate, DateOnly? NextActionDate,
    string? ChequeNumber, Guid? ParentRemarkId, RemarkTaskStatus TaskStatus,
    DateTime CreatedAtUtc, DateTime? ClosedAtUtc, bool IsOverdue,
    string RowVersion, int EditCount, int ImageCount);

public sealed record RemarkEventResponse(
    Guid Id, RemarkEventType EventType, Guid ActorUserId, string ActorName, string? ToUserName, string? Note, DateTime OccurredAtUtc);

public sealed record RemarkEditResponse(
    Guid Id, Guid EditorUserId, string EditorName, DateTime EditedAtUtc,
    Dictionary<string, string?> OldValues, Dictionary<string, string?> NewValues);

public sealed record RemarkImageResponse(
    Guid Id, string FileName, string ContentType, long SizeBytes, Guid UploadedByUserId, string UploadedByName, DateTime UploadedAtUtc);

public sealed record RemarkDetailResponse(
    RemarkResponse Remark, List<RemarkEventResponse> Events, List<RemarkEditResponse> Edits, List<RemarkImageResponse> Images,
    bool CanEdit);

public sealed record DiaryDetailResponse(
    Guid Id, string DiaryNumber, Guid AccountId, string AccountNumber, string CustomerName,
    DateTime CreatedAtUtc, List<RemarkResponse> Remarks);

/// <summary>ODI = Overdue Interest per Demand period, read from the stored Demand rows.</summary>
public sealed record OdiPeriodRow(
    int PeriodYear, int PeriodMonth, decimal CurrentDue, decimal Arrears, decimal Odi, decimal OtherCharges, decimal TotalDemand);

public sealed record OdiResponse(
    Guid AccountId, string AccountNumber, string CustomerName, string Source, decimal LatestOdi,
    int? LatestPeriodYear, int? LatestPeriodMonth, List<OdiPeriodRow> Rows);

public sealed record SoaLine(DateOnly Date, string Type, string Reference, string Description, decimal Debit, decimal Credit, decimal Balance);

public sealed record SoaResponse(
    Guid AccountId, string AccountNumber, string CustomerName, string Source,
    decimal TotalDebit, decimal TotalCredit, decimal ClosingBalance, List<SoaLine> Lines);
