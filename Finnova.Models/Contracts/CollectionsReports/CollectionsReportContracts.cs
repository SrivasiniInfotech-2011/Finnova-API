using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.CollectionsReports;

// ---- Report table (shared by every report, export, and screen) ----

/// <summary>All dates are Asia/Kolkata business dates. A null date means "use the report default".</summary>
public sealed record ReportFilters(
    DateOnly? From = null, DateOnly? To = null, DateOnly? AsOn = null,
    Guid? LineOfBusinessId = null, Guid? BranchId = null, Guid? DebtCollectorId = null, string? GroupBy = null);

/// <summary>Type is one of text, integer, count (summed in totals), amount (summed in totals), date.</summary>
public sealed record ReportColumn(string Key, string Header, string Type);

public sealed record ReportTable(
    string ReportKey, string Title, IReadOnlyList<string> Parameters, IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<object?[]> Rows, object?[]? Totals, IReadOnlyList<string> Notes, int TotalRows, bool Truncated);

public sealed record ReportCatalogItem(string Key, string Name, string Description, IReadOnlyList<string> Parameters);

public sealed record ReportFileResult(byte[] Content, string ContentType, string FileName);

public sealed record TextOption(string Code, string Label);

public sealed record ReportReferencesResponse(
    IReadOnlyList<ReferenceOption> LinesOfBusiness, IReadOnlyList<ReferenceOption> Branches,
    IReadOnlyList<CollectorOption> Collectors, IReadOnlyList<TextOption> ChequeReturnReasons,
    IReadOnlyList<string> Frequencies, IReadOnlyList<string> DatePresets, IReadOnlyList<string> Formats,
    IReadOnlyList<string> GroupByOptions);

// ---- Snapshot ----

public sealed record BuildSnapshotRequest(Guid LineOfBusinessId, int? PeriodYear, int? PeriodMonth);

public sealed record SnapshotBuildResponse(
    Guid LineOfBusinessId, int PeriodYear, int PeriodMonth, string Outcome, int AccountCount,
    decimal TotalOverdue, DateOnly AsOfDate);

// ---- Cheque return ----

public sealed record RecordChequeReturnRequest(Guid ReceiptId, DateOnly ReturnDate, string ReasonCode, string? Remarks);

public sealed record ChequeReturnResponse(
    Guid Id, Guid ReceiptId, string ReceiptDocNo, Guid AccountId, string AccountNumber, string InstrumentNo,
    DateOnly ReturnDate, string ReasonCode, int ReturnSequence, bool IsFirstTimeReturn, Guid? DebtCollectorId, decimal Amount);

// ---- Schedules ----

public sealed record ReportScheduleRequest(
    string Name, string ReportKey, ReportFilters Filters, ReportDatePreset DatePreset, ReportFrequency Frequency,
    DateOnly StartDate, string TimeOfDay, IReadOnlyList<string> Formats, bool IsActive = true);

public sealed record ReportScheduleResponse(
    Guid Id, string Name, string ReportKey, ReportFilters Filters, ReportDatePreset DatePreset, ReportFrequency Frequency,
    DateOnly StartDate, string TimeOfDay, IReadOnlyList<string> Formats, bool IsActive,
    DateTime? NextRunUtc, DateTime? LastRunUtc, string? LastStatus, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

public sealed record ReportScheduleRunResponse(
    Guid Id, Guid ScheduleId, DateTime ScheduledForUtc, string Trigger, string Status, DateTime StartedAtUtc,
    DateTime? CompletedAtUtc, int RowCount, string Formats, string? FailureReason, string Actor,
    IReadOnlyList<ReportRunFileInfo> Files);

/// <summary>A stored file of a run. Download: GET schedules/{id}/runs/{runId}/files/{format}.</summary>
public sealed record ReportRunFileInfo(string Format, string FileName, long SizeBytes);

// ---- Source rows (shared by the repository and the report code) ----

public sealed record OdRow(
    Guid AccountId, Guid BranchId, Guid LineOfBusinessId, string AccountNumber, string CustomerName,
    DateOnly OverdueSince, decimal CurrentDue, decimal OverdueAmount, decimal Odi, decimal OtherCharges,
    DateOnly SnapshotAsOf, int PeriodYear, int PeriodMonth);

public sealed record DemandAccountExtras(
    Guid AccountId, string AccountNumber, string CustomerName, decimal CurrentDue, decimal Odi, decimal OtherCharges);

/// <summary>Display names by id. Branch and collector names read "CODE - Name".</summary>
public sealed record ReportNames(
    IReadOnlyDictionary<Guid, string> LinesOfBusiness, IReadOnlyDictionary<Guid, string> Branches,
    IReadOnlyDictionary<Guid, string> Collectors);
