using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.AgingBucket;

public sealed record AgingDaySlabDto(string Code, string? Description, int FromDay, int ToDay, BucketCategory Category);
public sealed record AgingValueSlabDto(ValueSeverity Severity, long FromValue, long? ToValue);

public sealed record PublishAgingBucketRequest(
    Guid? LineOfBusinessId,
    Guid? BranchId,
    List<AgingDaySlabDto>? DaySlabs,
    List<AgingValueSlabDto>? ValueSlabs,
    int? ExpectedVersion,
    string? Remarks);

public sealed record AgingDaySlabResponse(
    Guid Id, string Code, string Description, string Label, int FromDay, int ToDay,
    BucketCategory Category, string CategoryDescription);

public sealed record AgingValueSlabResponse(Guid Id, ValueSeverity Severity, long FromValue, long? ToValue);

public sealed record AgingBucketConfigResponse(
    Guid Id, Guid? LineOfBusinessId, Guid? BranchId, int VersionNumber, bool IsCurrent, string? Remarks,
    string CreatedBy, DateTime CreatedAtUtc,
    List<AgingDaySlabResponse> DaySlabs, List<AgingValueSlabResponse> ValueSlabs);

public sealed record AgingBucketVersionSummary(
    Guid Id, Guid? LineOfBusinessId, Guid? BranchId, int VersionNumber, bool IsCurrent, string? Remarks,
    string CreatedBy, DateTime CreatedAtUtc, int DaySlabCount);

/// <summary>Scope mode in force, for the UI to show only the LOB/Branch fields it needs.</summary>
public sealed record AgingBucketSettingsResponse(string ScopeMode);
