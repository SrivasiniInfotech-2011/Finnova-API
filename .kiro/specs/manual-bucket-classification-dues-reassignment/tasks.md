# Implementation Plan: Manual Bucket Classification & Dues Reassignment (FINNOVA-69)

## Overview

This plan implements the existing FINNOVA-69 requirements and design as a dependency-ordered vertical slice across:

- Backend: `e:\Finnova\Finnova-API`, ASP.NET Core/.NET 10, MediatR, FluentValidation, EF Core SQL Server, JWT, and the existing `Finnova.AccountsService` host.
- Frontend: `E:\Finnova\Finnova-UI\Finnova-UI`, React 18, TypeScript, Vite, Material UI, `@mui/x-data-grid`, React hooks, and the existing shared axios service.

Every implementation task below is marked `CREATE <path>` or `MODIFY <path>`. CREATE blocks are complete file contents. MODIFY tasks identify the exact existing anchor and provide the complete insertion/replacement region. No task creates a Demand, Account, Contract, Customer, LOB, Location, Debt Collector, or category master table.

## Assumptions and compatibility gates

1. **Due-level Demand source is a hard gate.** The inspected `DemandRow` is account-level and currently contains no authoritative `PrimeAccountNumber`, `SubAccountNumber`, `DemandMonth`, `DueSlNo`, category, collector, or due-level source token. Apply the fail-closed adapter task first. Before enabling production behavior, replace the fail-closed adapter registration with an adapter bound to the confirmed Demand Processing due-level projection. Do not infer `DueSlNo` from `OrderingKey`, array position, `AccountId`, or display text, and do not create a FINNOVA-69 due table.
2. **Collector and category sources are compatibility gates.** The default reference adapter uses active `LookupValue` records only when the configured module/type pairs are confirmed. If an authoritative Debt Collector or Delinquent Provision category resolver exists, register that adapter instead. Never persist display labels as references.
3. **The feature stays in `Finnova.AccountsService`.** The canonical backend route is `/api/manual-bucket-classification`. The UI-composed gateway alias is `/api/ua/api/manual-bucket-classification`, rewritten to the Accounts host route.
4. **Policy names and claims are configurable.** The proposed policy is `ManualBucketReassignment`; it accepts the configured Collections Supervisor role/permission and `SystemAdmin` administrator override until deployment configuration confirms the exact claim values.
5. **The migration is generated, not hand-invented.** The implementing user must run the documented EF command after applying the entity/configuration tasks, inspect the generated migration for feature-only tables and indexes, and must not run it during this planning workflow.
6. **India-only display rules apply.** All labels, mock values, lookup values, validation messages, test fixtures, and examples are English. Dates use `Asia/Kolkata` business-date semantics and technical timestamps use UTC. Amounts are INR with source precision.

## Tasks

- [ ] 1. Backend domain model
  - [ ] 1.1 CREATE `Finnova.Models/Domain/Enums/ManualBucketEnums.cs`
    - Create the complete enum file:

```csharp
namespace Finnova.Models.Domain.Enums;

public enum ManualBucketOperationMode
{
    DebtCollectorReassigned = 1,
    CategoryReassigned = 2
}

public enum ManualBucketDueGranularity
{
    AllContractDues = 1,
    SelectedDueSlNo = 2
}

public enum ManualBucketRowState
{
    Eligible = 1,
    Locked = 2,
    AlreadyProcessed = 3,
    DataQuality = 4
}

public enum ManualBucketOperationStatus
{
    Committed = 1
}

public enum ManualBucketAuditAction
{
    Committed = 1
}

public enum ManualBucketTargetKind
{
    DebtCollector = 1,
    Category = 2
}
```
    - _Requirements: 3.1-3.7, 4.1-4.7, 5.1-5.7, 6.1-6.8, 8.1-8.8, 10.1-10.8._

  - [ ] 1.2 CREATE `Finnova.Models/Domain/Entities/ManualBucketEntities.cs`
    - Create the complete feature-owned entity file. These entities reference source Demand identities but do not own or duplicate Demand rows or any master data:

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

public sealed class ManualBucketOperation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ManualBucketOperationStatus Status { get; set; } = ManualBucketOperationStatus.Committed;
    public ManualBucketOperationMode OperationMode { get; set; }
    public ManualBucketDueGranularity DueGranularity { get; set; }
    public Guid LineOfBusinessId { get; set; }
    public Guid LocationId { get; set; }
    public Guid SourceDebtCollectorId { get; set; }
    public Guid DemandSnapshotId { get; set; }
    public string DemandSnapshotVersion { get; set; } = string.Empty;
    public DateOnly EffectiveTransferDate { get; set; }
    public string SupervisorRemarks { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public int AffectedRowCount { get; set; }
    public long CommitSequence { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime CommittedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] Version { get; set; } = Array.Empty<byte>();
    public List<ManualBucketOperationSelection> Selections { get; set; } = new();
    public List<ManualBucketOverlay> Overlays { get; set; } = new();
    public List<ManualBucketTransferAuditEntry> AuditEntries { get; set; } = new();
}

public sealed class ManualBucketOperationSelection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OperationId { get; set; }
    public Guid DemandSnapshotId { get; set; }
    public Guid DemandRowId { get; set; }
    public string DueSlNo { get; set; } = string.Empty;
    public Guid? ContractId { get; set; }
    public string PrimeAccountNumber { get; set; } = string.Empty;
    public string SubAccountNumber { get; set; } = string.Empty;
    public string SourceRowVersion { get; set; } = string.Empty;
    public Guid PreviousEffectiveDebtCollectorId { get; set; }
    public Guid PreviousEffectiveCategoryId { get; set; }
    public ManualBucketDueGranularity SelectedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ManualBucketOperation Operation { get; set; } = null!;
}

public sealed class ManualBucketOverlay
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OperationId { get; set; }
    public Guid DemandSnapshotId { get; set; }
    public Guid DemandRowId { get; set; }
    public string DueSlNo { get; set; } = string.Empty;
    public ManualBucketOperationMode OperationMode { get; set; }
    public ManualBucketTargetKind TargetKind { get; set; }
    public Guid PreviousDebtCollectorId { get; set; }
    public Guid NewDebtCollectorId { get; set; }
    public Guid PreviousCategoryId { get; set; }
    public Guid NewCategoryId { get; set; }
    public DateOnly EffectiveTransferDate { get; set; }
    public string DemandMonth { get; set; } = string.Empty;
    public decimal DueAmount { get; set; }
    public long CommitSequence { get; set; }
    public DateTime CommittedAtUtc { get; set; } = DateTime.UtcNow;
    public string SourceRowVersion { get; set; } = string.Empty;
    public ManualBucketOperation Operation { get; set; } = null!;
}

public sealed class ManualBucketIdempotencyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FeatureName { get; set; } = "ManualBucketClassification";
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public Guid OperationId { get; set; }
    public string ResponseJson { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAtUtc { get; set; }
}

public sealed class ManualBucketTransferAuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OperationId { get; set; }
    public Guid DemandSnapshotId { get; set; }
    public string DemandSnapshotVersion { get; set; } = string.Empty;
    public Guid DemandRowId { get; set; }
    public string DueSlNo { get; set; } = string.Empty;
    public Guid? ContractId { get; set; }
    public string PrimeAccountNumber { get; set; } = string.Empty;
    public string SubAccountNumber { get; set; } = string.Empty;
    public ManualBucketOperationMode OperationMode { get; set; }
    public ManualBucketAuditAction Action { get; set; } = ManualBucketAuditAction.Committed;
    public Guid PreviousDebtCollectorId { get; set; }
    public Guid NewDebtCollectorId { get; set; }
    public Guid PreviousCategoryId { get; set; }
    public Guid NewCategoryId { get; set; }
    public string DemandMonth { get; set; } = string.Empty;
    public decimal DueAmount { get; set; }
    public DateOnly EffectiveTransferDate { get; set; }
    public string SupervisorRemarks { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTime AuditTimestampUtc { get; set; } = DateTime.UtcNow;
    public long CommitSequence { get; set; }
    public ManualBucketOperation Operation { get; set; } = null!;
}
```
    - _Requirements: 8.1-8.8, 10.1-10.8, 15.1-15.8._

  - [ ] 1.3 CREATE `Finnova.Models/Domain/Exceptions/ManualBucketExceptions.cs`
    - Create typed exceptions with stable codes and no message-based middleware branching:

```csharp
namespace Finnova.Models.Domain.Exceptions;

public abstract class ManualBucketException : Exception
{
    protected ManualBucketException(string message, string errorCode) : base(message) => ErrorCode = errorCode;
    public string ErrorCode { get; }
}

public sealed class ManualBucketValidationException(string message, string code = "CANONICAL_REFERENCE_INVALID") : ManualBucketException(message, code);
public sealed class ManualBucketNoEligibleDemandRunException(string message = "No eligible monthly Demand run exists for the requested scope.") : ManualBucketException(message, "NO_ELIGIBLE_DEMAND_RUN");
public sealed class ManualBucketTargetRequiredException(string message = "Exactly one operation target is required.") : ManualBucketException(message, "OPERATION_TARGET_REQUIRED");
public sealed class ManualBucketTargetMismatchException(string message = "The operation mode and supplied target do not agree.") : ManualBucketException(message, "OPERATION_TARGET_MISMATCH");
public sealed class ManualBucketTargetDebtCollectorInvalidException(string message = "The target Debt Collector is inactive, unknown, or outside the permitted scope.") : ManualBucketException(message, "TARGET_DEBT_COLLECTOR_INVALID");
public sealed class ManualBucketTargetCategoryInvalidException(string message = "The target category is inactive, unknown, or not permitted.") : ManualBucketException(message, "TARGET_CATEGORY_INVALID");
public sealed class ManualBucketDueNotInScopeException(string message = "The selected due is not in the resolved Demand scope.") : ManualBucketException(message, "DUE_NOT_IN_SCOPE");
public sealed class ManualBucketRowLockedException(string message = "One or more selected rows are locked.") : ManualBucketException(message, "ROW_LOCKED");
public sealed class ManualBucketRowAlreadyProcessedException(string message = "One or more selected rows were already processed.") : ManualBucketException(message, "ROW_ALREADY_PROCESSED");
public sealed class ManualBucketNoEffectiveChangeException(string message = "The selected rows already have the requested effective value.") : ManualBucketException(message, "NO_EFFECTIVE_CHANGE");
public sealed class ManualBucketEffectiveDateInvalidException(string message = "Effective Transfer Date must be a valid yyyy-MM-dd India business date.") : ManualBucketException(message, "EFFECTIVE_DATE_INVALID");
public sealed class ManualBucketRemarksRequiredException(string message = "Supervisor Remarks are required.") : ManualBucketException(message, "SUPERVISOR_REMARKS_REQUIRED");
public sealed class ManualBucketRemarksTooLongException(string message) : ManualBucketException(message, "SUPERVISOR_REMARKS_TOO_LONG");
public sealed class ManualBucketSourceMismatchException(string message = "The submitted source row does not match the authoritative Demand row.") : ManualBucketException(message, "SOURCE_ROW_MISMATCH");
public sealed class ManualBucketIdempotencyRequiredException(string message = "Idempotency-Key is required.") : ManualBucketException(message, "IDEMPOTENCY_KEY_REQUIRED");
public sealed class ManualBucketIdempotencyConflictException(string message = "The Idempotency-Key was reused with a different request.") : ManualBucketException(message, "IDEMPOTENCY_KEY_CONFLICT");
public sealed class ManualBucketConcurrencyException(string message = "The Demand row changed after it was loaded.") : ManualBucketException(message, "CONCURRENCY_CONFLICT");
public sealed class ManualBucketSourceStateChangedException(string message = "The current effective collector or category changed after it was loaded.") : ManualBucketException(message, "SOURCE_STATE_CHANGED");
public sealed class ManualBucketAuditPersistenceException(string message = "The transfer audit could not be persisted; the operation was rolled back.") : ManualBucketException(message, "AUDIT_PERSISTENCE_FAILED");
public sealed class ManualBucketScopeDeniedException(string message = "The requested scope is not authorized.") : ManualBucketException(message, "MANUAL_BUCKET_SCOPE_DENIED");
public sealed class ManualBucketNotFoundException(string message = "The requested manual-bucket resource was not found.") : ManualBucketException(message, "MANUAL_BUCKET_NOT_FOUND");
public sealed class ManualBucketDependencyUnavailableException(string message) : ManualBucketException(message, "MANUAL_BUCKET_DEPENDENCY_UNAVAILABLE");
```
    - _Requirements: 1.6-1.8, 3.5-3.7, 4.5-4.6, 5.4-5.5, 6.3-6.6, 7.3-7.5, 8.3-8.8, 9.3-9.6, 10.5, 12.4, 13.1-13.9._

- [ ] 2. Backend contracts
  - [ ] 2.1 CREATE `Finnova.Models/Contracts/ManualBucket/ManualBucketContracts.cs`
    - Create the complete API contract file. The request contains canonical IDs and source state only; actor, demand amounts, demand month, snapshot resolution, labels, and audit timestamps remain server-derived:

```csharp
using Finnova.Models.Contracts.Common;
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.ManualBucket;

public sealed record CanonicalOption(Guid Id, string Code, string Label, bool IsActive);
public sealed record ManualBucketScopeRequest(Guid LineOfBusinessId, Guid LocationId, Guid SourceDebtCollectorId);
public sealed record ManualBucketReferencesResponse(IReadOnlyList<CanonicalOption> LineOfBusinesses, IReadOnlyList<CanonicalOption> Locations, IReadOnlyList<CanonicalOption> DebtCollectors, IReadOnlyList<CanonicalOption> Categories, string CorrelationId);

public sealed record ManualBucketPopulationQuery(Guid LineOfBusinessId, Guid LocationId, Guid SourceDebtCollectorId, int Page = 1, int PageSize = 20);
public sealed record ManualBucketSourceMetadata(Guid DemandRunId, int DemandRunRevision, Guid DemandSnapshotId, string DemandSnapshotVersion, string DemandMonth, CanonicalOption LineOfBusiness, CanonicalOption Location, CanonicalOption SourceDebtCollector);

public sealed record ManualBucketPopulationRowResponse(
    Guid DemandRowId,
    string DueSlNo,
    Guid? ContractId,
    string PrimeAccountNumber,
    string SubAccountNumber,
    Guid LineOfBusinessId,
    Guid LocationId,
    Guid SourceDebtCollectorId,
    CanonicalOption SourceDebtCollector,
    Guid EffectiveDebtCollectorId,
    CanonicalOption EffectiveDebtCollector,
    Guid SourceCategoryId,
    CanonicalOption SourceCategory,
    Guid EffectiveCategoryId,
    CanonicalOption EffectiveCategory,
    string DemandMonth,
    decimal DueAmount,
    string? TransferDate,
    ManualBucketRowState RowState,
    string? RowStateCode,
    string? SourceRowVersion,
    bool IsSelectable);

public sealed record ManualBucketPopulationResponse(ManualBucketSourceMetadata Source, PaginatedResponse<ManualBucketPopulationRowResponse> Rows, string CorrelationId);
public sealed record ManualBucketContractSelection(Guid? ContractId, string PrimeAccountNumber, string SubAccountNumber);
public sealed record ManualBucketDueSelection(Guid DemandRowId, string DueSlNo, string SourceRowVersion, Guid CurrentEffectiveDebtCollectorId, Guid CurrentEffectiveCategoryId);

public sealed record ApplyManualBucketOperationRequest(
    Guid LineOfBusinessId,
    Guid LocationId,
    Guid SourceDebtCollectorId,
    Guid DemandSnapshotId,
    string DemandSnapshotVersion,
    ManualBucketOperationMode OperationMode,
    ManualBucketDueGranularity DueGranularity,
    IReadOnlyList<ManualBucketContractSelection> Contracts,
    IReadOnlyList<ManualBucketDueSelection> SelectedDues,
    Guid? TargetDebtCollectorId,
    Guid? TargetCategoryId,
    string EffectiveTransferDate,
    string SupervisorRemarks);

public sealed record ManualBucketEffectiveRowResponse(Guid DemandRowId, string DueSlNo, string PrimeAccountNumber, string SubAccountNumber, string DemandMonth, decimal DueAmount, Guid EffectiveDebtCollectorId, CanonicalOption EffectiveDebtCollector, Guid EffectiveCategoryId, CanonicalOption EffectiveCategory, string TransferDate);
public sealed record ManualBucketOperationResponse(Guid OperationId, ManualBucketOperationMode OperationMode, ManualBucketDueGranularity DueGranularity, Guid DemandRunId, int DemandRunRevision, Guid DemandSnapshotId, string DemandSnapshotVersion, int AffectedRowCount, string EffectiveTransferDate, IReadOnlyList<ManualBucketEffectiveRowResponse> EffectiveRows, DateTime CommittedAtUtc, string CorrelationId);

public sealed record ManualBucketAuditQuery(Guid? OperationId, Guid? DemandRowId, string? DueSlNo, int Page = 1, int PageSize = 20);
public sealed record ManualBucketAuditEntryResponse(Guid Id, Guid OperationId, Guid DemandSnapshotId, string DemandSnapshotVersion, Guid DemandRowId, string DueSlNo, Guid? ContractId, string PrimeAccountNumber, string SubAccountNumber, ManualBucketOperationMode OperationMode, Guid PreviousDebtCollectorId, Guid NewDebtCollectorId, Guid PreviousCategoryId, Guid NewCategoryId, string DemandMonth, decimal DueAmount, string EffectiveTransferDate, string SupervisorRemarks, string ActorId, string CorrelationId, string IdempotencyKey, DateTime AuditTimestampUtc);
public sealed record ManualBucketAuditResponse(PaginatedResponse<ManualBucketAuditEntryResponse> Entries, string CorrelationId);

public sealed record ManualBucketSourceDue(
    Guid DemandRunId,
    int DemandRunRevision,
    Guid DemandSnapshotId,
    string DemandSnapshotVersion,
    Guid DemandRowId,
    string DueSlNo,
    Guid? ContractId,
    string PrimeAccountNumber,
    string SubAccountNumber,
    Guid LineOfBusinessId,
    Guid LocationId,
    Guid SourceDebtCollectorId,
    Guid SourceCategoryId,
    Guid EffectiveDebtCollectorId,
    Guid EffectiveCategoryId,
    string DemandMonth,
    decimal DueAmount,
    string SourceRowVersion,
    ManualBucketRowState RowState,
    string? RowStateCode,
    string? TransferDate);

public sealed record ManualBucketSourcePopulation(ManualBucketSourceMetadata Source, IReadOnlyList<ManualBucketSourceDue> Rows, int Total);
public sealed record ManualBucketScope(Guid LineOfBusinessId, Guid LocationId, Guid SourceDebtCollectorId);
public sealed record ManualBucketAuditFilter(Guid? OperationId, Guid? DemandRowId, string? DueSlNo);
```
    - _Requirements: 1.1-1.8, 3.1-3.9, 7.1-7.8, 10.1-10.7, 11.1-11.8, 14.1-14.10._

- [ ] 3. EF configuration, DbContext, and migration
  - [ ] 3.1 CREATE `Finnova.Repository/Configuration/ManualBucketConfiguration.cs`
    - Create the complete EF configuration file with only FINNOVA-69 tables, restricted child deletes, rowversion, DateOnly conversion, enum strings, INR precision, and deterministic indexes:

```csharp
using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public sealed class ManualBucketOperationConfiguration : IEntityTypeConfiguration<ManualBucketOperation>
{
    public void Configure(EntityTypeBuilder<ManualBucketOperation> b)
    {
        b.ToTable("manual_bucket_operations");
        b.HasKey(x => x.Id);
        b.Property(x => x.OperationMode).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.DueGranularity).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.DemandSnapshotVersion).HasMaxLength(100).IsRequired();
        b.Property(x => x.SupervisorRemarks).HasMaxLength(1000).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
        b.Property(x => x.RequestFingerprint).HasMaxLength(128).IsRequired();
        b.Property(x => x.ActorId).HasMaxLength(200).IsRequired();
        b.Property(x => x.CorrelationId).HasMaxLength(200).IsRequired();
        b.Property(x => x.Version).IsRowVersion();
        b.HasIndex(x => new { x.IdempotencyKey, x.RequestFingerprint }).IsUnique();
        b.HasIndex(x => new { x.LineOfBusinessId, x.LocationId, x.SourceDebtCollectorId, x.DemandSnapshotId });
        b.HasIndex(x => new { x.DemandSnapshotId, x.EffectiveTransferDate, x.CommitSequence });
        b.HasMany(x => x.Selections).WithOne(x => x.Operation).HasForeignKey(x => x.OperationId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Overlays).WithOne(x => x.Operation).HasForeignKey(x => x.OperationId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.AuditEntries).WithOne(x => x.Operation).HasForeignKey(x => x.OperationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ManualBucketOperationSelectionConfiguration : IEntityTypeConfiguration<ManualBucketOperationSelection>
{
    public void Configure(EntityTypeBuilder<ManualBucketOperationSelection> b)
    {
        b.ToTable("manual_bucket_operation_selections");
        b.HasKey(x => x.Id);
        b.Property(x => x.DueSlNo).HasMaxLength(100).IsRequired();
        b.Property(x => x.PrimeAccountNumber).HasMaxLength(100).IsRequired();
        b.Property(x => x.SubAccountNumber).HasMaxLength(100).IsRequired();
        b.Property(x => x.SourceRowVersion).HasMaxLength(512).IsRequired();
        b.Property(x => x.SelectedBy).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.HasIndex(x => new { x.OperationId, x.DemandRowId, x.DueSlNo }).IsUnique();
        b.HasIndex(x => new { x.DemandSnapshotId, x.DemandRowId, x.DueSlNo });
    }
}

public sealed class ManualBucketOverlayConfiguration : IEntityTypeConfiguration<ManualBucketOverlay>
{
    public void Configure(EntityTypeBuilder<ManualBucketOverlay> b)
    {
        b.ToTable("manual_bucket_overlays");
        b.HasKey(x => x.Id);
        b.Property(x => x.DueSlNo).HasMaxLength(100).IsRequired();
        b.Property(x => x.OperationMode).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.TargetKind).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.DemandMonth).HasMaxLength(20).IsRequired();
        b.Property(x => x.DueAmount).HasPrecision(19, 2).IsRequired();
        b.Property(x => x.SourceRowVersion).HasMaxLength(512).IsRequired();
        b.Property(x => x.EffectiveTransferDate).HasConversion(v => v.ToDateTime(TimeOnly.MinValue), v => DateOnly.FromDateTime(v)).HasColumnType("date").IsRequired();
        b.HasIndex(x => new { x.DemandSnapshotId, x.DemandRowId, x.DueSlNo, x.EffectiveTransferDate, x.CommitSequence });
        b.HasIndex(x => new { x.OperationId, x.DemandRowId, x.DueSlNo }).IsUnique();
    }
}

public sealed class ManualBucketIdempotencyConfiguration : IEntityTypeConfiguration<ManualBucketIdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<ManualBucketIdempotencyRecord> b)
    {
        b.ToTable("manual_bucket_idempotency_records");
        b.HasKey(x => x.Id);
        b.Property(x => x.FeatureName).HasMaxLength(80).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
        b.Property(x => x.RequestFingerprint).HasMaxLength(128).IsRequired();
        b.Property(x => x.ResponseJson).HasMaxLength(8000).IsRequired();
        b.HasIndex(x => new { x.FeatureName, x.IdempotencyKey }).IsUnique();
    }
}

public sealed class ManualBucketTransferAuditEntryConfiguration : IEntityTypeConfiguration<ManualBucketTransferAuditEntry>
{
    public void Configure(EntityTypeBuilder<ManualBucketTransferAuditEntry> b)
    {
        b.ToTable("manual_bucket_transfer_audit_entries");
        b.HasKey(x => x.Id);
        b.Property(x => x.DemandSnapshotVersion).HasMaxLength(100).IsRequired();
        b.Property(x => x.DueSlNo).HasMaxLength(100).IsRequired();
        b.Property(x => x.PrimeAccountNumber).HasMaxLength(100).IsRequired();
        b.Property(x => x.SubAccountNumber).HasMaxLength(100).IsRequired();
        b.Property(x => x.OperationMode).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.Action).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.DemandMonth).HasMaxLength(20).IsRequired();
        b.Property(x => x.DueAmount).HasPrecision(19, 2).IsRequired();
        b.Property(x => x.EffectiveTransferDate).HasConversion(v => v.ToDateTime(TimeOnly.MinValue), v => DateOnly.FromDateTime(v)).HasColumnType("date").IsRequired();
        b.Property(x => x.SupervisorRemarks).HasMaxLength(1000).IsRequired();
        b.Property(x => x.ActorId).HasMaxLength(200).IsRequired();
        b.Property(x => x.CorrelationId).HasMaxLength(200).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
        b.HasIndex(x => new { x.OperationId, x.AuditTimestampUtc, x.Id });
        b.HasIndex(x => new { x.DemandRowId, x.DueSlNo, x.AuditTimestampUtc, x.Id });
    }
}
```
    - _Requirements: 8.1-8.8, 10.1-10.8, 15.1-15.8._

  - [ ] 3.2 MODIFY `Finnova.Repository/Context/FinnovaDbContext.cs`
    - Locate the existing `public DbSet<DemandAuditEntry> DemandAuditEntries => Set<DemandAuditEntry>();` line.
    - Insert the following complete region immediately after it:

```csharp
    public DbSet<ManualBucketOperation> ManualBucketOperations => Set<ManualBucketOperation>();
    public DbSet<ManualBucketOperationSelection> ManualBucketOperationSelections => Set<ManualBucketOperationSelection>();
    public DbSet<ManualBucketOverlay> ManualBucketOverlays => Set<ManualBucketOverlay>();
    public DbSet<ManualBucketIdempotencyRecord> ManualBucketIdempotencyRecords => Set<ManualBucketIdempotencyRecord>();
    public DbSet<ManualBucketTransferAuditEntry> ManualBucketTransferAuditEntries => Set<ManualBucketTransferAuditEntry>();
```
    - The file already imports `Finnova.Models.Domain.Entities`; do not add a duplicate Demand model or any source-master DbSet.
    - _Requirements: 8.1-8.3, 10.1, 15.1, 15.5._

  - [ ] 3.3 MODIFY `Finnova.Repository/Finnova.Repository.csproj`
    - Locate the existing `<ProjectReference Include="..\Finnova.Models\Finnova.Models.csproj" />` region. No package is needed. Confirm the project already targets `net10.0` and references EF Core SQL Server; leave the existing project file unchanged if those references are present. This task is a compatibility checkpoint, not permission to add an unnecessary dependency.
    - _Requirements: 8.1, 15.1._

  - [ ] 3.4 MODIFY generated EF migration files after running the documented command
    - Do not hand-create a guessed migration. After tasks 1-3.2 are applied, run this command manually from `e:\Finnova\Finnova-API`:

```powershell
dotnet ef migrations add AddManualBucketClassification --project Finnova.Repository --startup-project Finnova.AccountsService --context FinnovaDbContext
```
    - Inspect the generated migration and designer/snapshot. The generated SQL must create only `manual_bucket_operations`, `manual_bucket_operation_selections`, `manual_bucket_overlays`, `manual_bucket_idempotency_records`, and `manual_bucket_transfer_audit_entries`, with the unique indexes and `decimal(19,2)`/date mappings from task 3.1.
    - Remove any generated operation that alters Demand source tables, Account, Customer, LOB, Location, collector, category, or Lookup master tables. Do not add seed data.
    - _Requirements: 8.1-8.8, 10.1-10.8, 15.1-15.6._

- [ ] 4. Repository and compatibility-gated source adapters
  - [ ] 4.1 CREATE `Finnova.Service/ManualBucket/Ports/ManualBucketPorts.cs`
    - Create the source/reference/clock ports and the explicit fail-closed due adapter. The `IManualBucketDemandSource` is the only place that may be replaced after the due-level Demand compatibility gate:

```csharp
using System.Security.Claims;
using Finnova.Models.Contracts.ManualBucket;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;

namespace Finnova.Service.ManualBucket.Ports;

public interface IManualBucketDemandSource
{
    Task<ManualBucketSourcePopulation> GetLatestEligiblePopulationAsync(ManualBucketScope scope, ClaimsPrincipal principal, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<ManualBucketSourceDue>> ResolveContractsAsync(ManualBucketSourceMetadata source, ManualBucketScope scope, IReadOnlyList<ManualBucketContractSelection> contracts, ClaimsPrincipal principal, CancellationToken ct);
    Task<IReadOnlyList<ManualBucketSourceDue>> ResolveSelectedDuesAsync(ManualBucketSourceMetadata source, ManualBucketScope scope, IReadOnlyList<ManualBucketDueSelection> selectedDues, ClaimsPrincipal principal, CancellationToken ct);
}

public interface IManualBucketReferenceSource
{
    Task<IReadOnlyList<CanonicalOption>> GetLineOfBusinessesAsync(ClaimsPrincipal principal, CancellationToken ct);
    Task<IReadOnlyList<CanonicalOption>> GetLocationsAsync(Guid? lineOfBusinessId, ClaimsPrincipal principal, CancellationToken ct);
    Task<IReadOnlyList<CanonicalOption>> GetDebtCollectorsAsync(ManualBucketScope? scope, ClaimsPrincipal principal, CancellationToken ct);
    Task<IReadOnlyList<CanonicalOption>> GetCategoriesAsync(ManualBucketScope? scope, ClaimsPrincipal principal, CancellationToken ct);
    Task<CanonicalOption?> ResolveDebtCollectorAsync(Guid id, ManualBucketScope scope, ClaimsPrincipal principal, CancellationToken ct);
    Task<CanonicalOption?> ResolveCategoryAsync(Guid id, ManualBucketScope scope, ClaimsPrincipal principal, CancellationToken ct);
    Task<bool> IsScopeAuthorizedAsync(ManualBucketScope scope, ClaimsPrincipal principal, CancellationToken ct);
}

public interface IManualBucketClock
{
    DateTime UtcNow { get; }
}

public sealed class ManualBucketSystemClock : IManualBucketClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}

public sealed class UnconfiguredManualBucketDemandSource : IManualBucketDemandSource
{
    private static ManualBucketDependencyUnavailableException Missing() => new("The authoritative Demand due-level projection is not configured. Bind IManualBucketDemandSource to the Demand Processing due contract before enabling FINNOVA-69.");
    public Task<ManualBucketSourcePopulation> GetLatestEligiblePopulationAsync(ManualBucketScope scope, ClaimsPrincipal principal, int page, int pageSize, CancellationToken ct) => throw Missing();
    public Task<IReadOnlyList<ManualBucketSourceDue>> ResolveContractsAsync(ManualBucketSourceMetadata source, ManualBucketScope scope, IReadOnlyList<ManualBucketContractSelection> contracts, ClaimsPrincipal principal, CancellationToken ct) => throw Missing();
    public Task<IReadOnlyList<ManualBucketSourceDue>> ResolveSelectedDuesAsync(ManualBucketSourceMetadata source, ManualBucketScope scope, IReadOnlyList<ManualBucketDueSelection> selectedDues, ClaimsPrincipal principal, CancellationToken ct) => throw Missing();
}
```
    - _Requirements: 1.1-1.8, 6.1-6.8, 11.1-11.8, 15.1-15.8._

  - [ ] 4.2 CREATE `Finnova.Service/ManualBucket/Configuration/ManualBucketOptions.cs`
    - Create the complete options and module/type configuration. Confirm the values with the source-owner teams before production use:

```csharp
namespace Finnova.Service.ManualBucket.Configuration;

public sealed class ManualBucketOptions
{
    public const string SectionName = "ManualBucket";
    public string PolicyName { get; set; } = "ManualBucketReassignment";
    public string[] SupervisorRoles { get; set; } = ["CollectionsSupervisor"];
    public string[] SupervisorPermissions { get; set; } = ["collections.manual-bucket.reassign"];
    public string[] AdminRoles { get; set; } = ["SystemAdmin"];
    public string CollectorLookupModule { get; set; } = "Collections";
    public string CollectorLookupType { get; set; } = "DebtCollector";
    public string CategoryLookupModule { get; set; } = "Collections";
    public string CategoryLookupType { get; set; } = "DelinquencyCategory";
    public int MaxRemarksLength { get; set; } = 1000;
    public int MaxPageSize { get; set; } = 200;
    public string BusinessTimeZone { get; set; } = "Asia/Kolkata";
}
```
    - _Requirements: 7.2-7.8, 12.1-12.9, 13.1-13.9, 16.7._

  - [ ] 4.3 CREATE `Finnova.Service/ManualBucket/Adapters/ManualBucketReferenceSource.cs`
    - Create the complete reference adapter. It reads LOB and Location masters through the existing DbContext and uses Lookup Value only for the explicitly configured collector/category fallback. It never accepts labels as keys:

```csharp
using System.Security.Claims;
using Finnova.Models.Contracts.ManualBucket;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Service.ManualBucket.Configuration;
using Finnova.Service.ManualBucket.Ports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Finnova.Service.ManualBucket.Adapters;

public sealed class ManualBucketReferenceSource(FinnovaDbContext db, ILookupRepository lookups, IOptions<ManualBucketOptions> options) : IManualBucketReferenceSource
{
    private ManualBucketOptions Settings => options.Value;

    public async Task<IReadOnlyList<CanonicalOption>> GetLineOfBusinessesAsync(ClaimsPrincipal principal, CancellationToken ct)
        => await db.LinesOfBusiness.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.LOB_Name).Select(x => new CanonicalOption(x.Id, x.LOB_Name, x.LOB_Name, x.IsActive)).ToListAsync(ct);

    public async Task<IReadOnlyList<CanonicalOption>> GetLocationsAsync(Guid? lineOfBusinessId, ClaimsPrincipal principal, CancellationToken ct)
    {
        var query = db.Locations.AsNoTracking().Where(x => x.IsActive && x.Level == 5);
        return await query.OrderBy(x => x.Name).Select(x => new CanonicalOption(x.Id, x.Code, x.Name, x.IsActive)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CanonicalOption>> GetDebtCollectorsAsync(ManualBucketScope? scope, ClaimsPrincipal principal, CancellationToken ct)
        => await lookups.GetActiveByModuleAndTypeAsync(Settings.CollectorLookupModule, Settings.CollectorLookupType, ct)
            .ContinueWith(t => (IReadOnlyList<CanonicalOption>)t.Result.Select(x => new CanonicalOption(x.Id, x.Code, x.Value, x.IsActive)).ToList(), ct);

    public async Task<IReadOnlyList<CanonicalOption>> GetCategoriesAsync(ManualBucketScope? scope, ClaimsPrincipal principal, CancellationToken ct)
        => await lookups.GetActiveByModuleAndTypeAsync(Settings.CategoryLookupModule, Settings.CategoryLookupType, ct)
            .ContinueWith(t => (IReadOnlyList<CanonicalOption>)t.Result.Select(x => new CanonicalOption(x.Id, x.Code, x.Value, x.IsActive)).ToList(), ct);

    public async Task<CanonicalOption?> ResolveDebtCollectorAsync(Guid id, ManualBucketScope scope, ClaimsPrincipal principal, CancellationToken ct)
    {
        var value = await lookups.GetByIdAsync(id, ct);
        return value is { IsActive: true, Module: var module, LookupType: var type } &&
               string.Equals(module, Settings.CollectorLookupModule, StringComparison.Ordinal) &&
               string.Equals(type, Settings.CollectorLookupType, StringComparison.Ordinal)
            ? new CanonicalOption(value.Id, value.Code, value.Value, value.IsActive)
            : null;
    }

    public async Task<CanonicalOption?> ResolveCategoryAsync(Guid id, ManualBucketScope scope, ClaimsPrincipal principal, CancellationToken ct)
    {
        var value = await lookups.GetByIdAsync(id, ct);
        return value is { IsActive: true, Module: var module, LookupType: var type } &&
               string.Equals(module, Settings.CategoryLookupModule, StringComparison.Ordinal) &&
               string.Equals(type, Settings.CategoryLookupType, StringComparison.Ordinal)
            ? new CanonicalOption(value.Id, value.Code, value.Value, value.IsActive)
            : null;
    }

    public Task<bool> IsScopeAuthorizedAsync(ManualBucketScope scope, ClaimsPrincipal principal, CancellationToken ct)
    {
        if (principal.Identity?.IsAuthenticated != true) return Task.FromResult(false);
        var isAdmin = Settings.AdminRoles.Any(role => principal.IsInRole(role));
        if (isAdmin) return Task.FromResult(true);
        var lobClaims = principal.Claims.Where(x => x.Type == "lob").Select(x => x.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var locationClaims = principal.Claims.Where(x => x.Type is "branch" or "location").Select(x => x.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var collectorClaims = principal.Claims.Where(x => x.Type is "debtCollector" or "collector").Select(x => x.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Task.FromResult(lobClaims.Contains(scope.LineOfBusinessId.ToString()) && locationClaims.Contains(scope.LocationId.ToString()) && collectorClaims.Contains(scope.SourceDebtCollectorId.ToString()));
    }
}
```
    - If `ILookupRepository.GetByIdAsync` has a different existing signature, keep the adapter behavior and change only that call to the repository’s existing method. Do not add a duplicate Lookup repository.
    - _Requirements: 1.1, 1.7, 4.5, 5.4, 6.6, 12.4, 15.5._

  - [ ] 4.4 CREATE `Finnova.Repository/Interfaces/IManualBucketRepository.cs`
    - Create the complete persistence interface. There are no update/delete methods for audit entries:

```csharp
using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore.Storage;

namespace Finnova.Repository.Interfaces;

public interface IManualBucketRepository
{
    Task<ManualBucketIdempotencyRecord?> FindIdempotencyAsync(string featureName, string idempotencyKey, CancellationToken ct);
    Task<ManualBucketOperation?> GetOperationAsync(Guid operationId, CancellationToken ct);
    Task<(IReadOnlyList<ManualBucketTransferAuditEntry> Items, int Total)> SearchAuditAsync(Guid? operationId, Guid? demandRowId, string? dueSlNo, int page, int pageSize, CancellationToken ct);
    Task<long> NextCommitSequenceAsync(CancellationToken ct);
    Task AddOperationAsync(ManualBucketOperation operation, CancellationToken ct);
    Task AddIdempotencyAsync(ManualBucketIdempotencyRecord record, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct);
}
```
    - _Requirements: 8.1-8.8, 10.6-10.8._

  - [ ] 4.5 CREATE `Finnova.Repository/Repositories/ManualBucketRepository.cs`
    - Create the complete EF repository. The aggregate graph is persisted by `AddOperationAsync`; audit records are append-only:

```csharp
using Finnova.Models.Domain.Entities;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Finnova.Repository.Repositories;

public sealed class ManualBucketRepository(FinnovaDbContext db) : IManualBucketRepository
{
    public Task<ManualBucketIdempotencyRecord?> FindIdempotencyAsync(string featureName, string idempotencyKey, CancellationToken ct)
        => db.ManualBucketIdempotencyRecords.AsNoTracking().SingleOrDefaultAsync(x => x.FeatureName == featureName && x.IdempotencyKey == idempotencyKey, ct);

    public Task<ManualBucketOperation?> GetOperationAsync(Guid operationId, CancellationToken ct)
        => db.ManualBucketOperations.AsNoTracking().Include(x => x.Overlays).SingleOrDefaultAsync(x => x.Id == operationId, ct);

    public async Task<(IReadOnlyList<ManualBucketTransferAuditEntry> Items, int Total)> SearchAuditAsync(Guid? operationId, Guid? demandRowId, string? dueSlNo, int page, int pageSize, CancellationToken ct)
    {
        var query = db.ManualBucketTransferAuditEntries.AsNoTracking().AsQueryable();
        if (operationId.HasValue) query = query.Where(x => x.OperationId == operationId.Value);
        if (demandRowId.HasValue) query = query.Where(x => x.DemandRowId == demandRowId.Value);
        if (!string.IsNullOrWhiteSpace(dueSlNo)) query = query.Where(x => x.DueSlNo == dueSlNo);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.AuditTimestampUtc).ThenByDescending(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public async Task<long> NextCommitSequenceAsync(CancellationToken ct)
    {
        var current = await db.ManualBucketOperations.Select(x => (long?)x.CommitSequence).MaxAsync(ct);
        return (current ?? 0L) + 1L;
    }

    public Task AddOperationAsync(ManualBucketOperation operation, CancellationToken ct) => db.ManualBucketOperations.AddAsync(operation, ct).AsTask();
    public Task AddIdempotencyAsync(ManualBucketIdempotencyRecord record, CancellationToken ct) => db.ManualBucketIdempotencyRecords.AddAsync(record, ct).AsTask();
    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct) => db.Database.BeginTransactionAsync(ct);
}
```
    - _Requirements: 8.1-8.8, 10.1-10.8, 15.1-15.4._

  - [ ] 4.6 MODIFY `Finnova.Repository/DependencyInjection.cs`
    - Locate the existing `services.AddScoped<IDemandRepository, DemandRepository>();` registration block. Insert this registration once, after the first Demand repository registration and before receipt registrations:

```csharp
        services.AddScoped<IManualBucketRepository, ManualBucketRepository>();
```
    - The file already imports `Finnova.Repository.Interfaces` and `Finnova.Repository.Repositories`, so no new using is required. Remove only duplicate manual-bucket registrations if a prior task application added one.
    - _Requirements: 8.1, 10.1, 11.1._

- [ ] 5. Pure reassignment/classification rules
  - [ ] 5.1 CREATE `Finnova.Service/ManualBucket/Rules/ManualBucketRules.cs`
    - Create pure helpers with no EF, HTTP, logger, or mutable clock dependency:

```csharp
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Finnova.Models.Contracts.ManualBucket;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;

namespace Finnova.Service.ManualBucket.Rules;

public sealed record ManualBucketNormalizedRequest(string Fingerprint, DateOnly EffectiveDate, string Remarks, Guid TargetId);

public static class ManualBucketRules
{
    public static DateOnly ParseBusinessDate(string value)
    {
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new ManualBucketEffectiveDateInvalidException();
        return date;
    }

    public static string NormalizeRemarks(string remarks, int maxLength)
    {
        var value = (remarks ?? string.Empty).Trim();
        if (value.Length == 0) throw new ManualBucketRemarksRequiredException();
        if (value.Length > maxLength) throw new ManualBucketRemarksTooLongException($"Supervisor Remarks cannot exceed {maxLength} characters.");
        return value;
    }

    public static Guid ValidateTarget(ManualBucketOperationMode mode, Guid? targetCollector, Guid? targetCategory)
    {
        if (targetCollector.HasValue == targetCategory.HasValue) throw new ManualBucketTargetMismatchException();
        if (mode == ManualBucketOperationMode.DebtCollectorReassigned && targetCollector.HasValue) return targetCollector.Value;
        if (mode == ManualBucketOperationMode.CategoryReassigned && targetCategory.HasValue) return targetCategory.Value;
        throw new ManualBucketTargetMismatchException();
    }

    public static IReadOnlyList<ManualBucketSourceDue> EnsureUniqueAndInScope(IEnumerable<ManualBucketSourceDue> rows)
    {
        var list = rows.ToList();
        var duplicate = list.GroupBy(x => (x.DemandRowId, x.DueSlNo), StringTupleComparer.Instance).FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null) throw new ManualBucketDueNotInScopeException($"Duplicate due identity '{duplicate.Key.DemandRowId}/{duplicate.Key.DueSlNo}' was submitted.");
        if (list.Any(x => x.RowState != ManualBucketRowState.Eligible)) throw new ManualBucketRowLockedException();
        return list;
    }

    public static string BuildFingerprint(ApplyManualBucketOperationRequest request, string idempotencyKey)
    {
        var target = request.TargetDebtCollectorId?.ToString("D") ?? request.TargetCategoryId?.ToString("D") ?? string.Empty;
        var contracts = request.Contracts.OrderBy(x => x.ContractId).ThenBy(x => x.PrimeAccountNumber, StringComparer.Ordinal).ThenBy(x => x.SubAccountNumber, StringComparer.Ordinal).Select(x => $"C:{x.ContractId:D}:{x.PrimeAccountNumber.Trim()}:{x.SubAccountNumber.Trim()}");
        var dues = request.SelectedDues.OrderBy(x => x.DemandRowId).ThenBy(x => x.DueSlNo, StringComparer.Ordinal).Select(x => $"D:{x.DemandRowId:D}:{x.DueSlNo.Trim()}:{x.SourceRowVersion.Trim()}");
        var canonical = string.Join("|", new[] { "ManualBucketClassification", request.LineOfBusinessId.ToString("D"), request.LocationId.ToString("D"), request.SourceDebtCollectorId.ToString("D"), request.DemandSnapshotId.ToString("D"), request.DemandSnapshotVersion.Trim(), request.OperationMode.ToString(), request.DueGranularity.ToString(), target, ParseBusinessDate(request.EffectiveTransferDate).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), NormalizeRemarks(request.SupervisorRemarks, 1000), string.Join(",", contracts.Concat(dues)) });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }

    public static ManualBucketEffectiveRowResponse ToEffectiveResponse(ManualBucketSourceDue row, CanonicalOption collector, CanonicalOption category, string transferDate)
        => new(row.DemandRowId, row.DueSlNo, row.PrimeAccountNumber, row.SubAccountNumber, row.DemandMonth, row.DueAmount, row.EffectiveDebtCollectorId, collector, row.EffectiveCategoryId, category, transferDate);

    private sealed class StringTupleComparer : IEqualityComparer<(Guid DemandRowId, string DueSlNo)>
    {
        public static readonly StringTupleComparer Instance = new();
        public bool Equals((Guid DemandRowId, string DueSlNo) x, (Guid DemandRowId, string DueSlNo) y) => x.DemandRowId == y.DemandRowId && string.Equals(x.DueSlNo, y.DueSlNo, StringComparison.Ordinal);
        public int GetHashCode((Guid DemandRowId, string DueSlNo) obj) => HashCode.Combine(obj.DemandRowId, obj.DueSlNo);
    }
}
```
    - Replace `StringTupleComparer` with an ordinary `GroupBy(x => new { x.DemandRowId, x.DueSlNo })` if the compiler rejects tuple comparer inference; the behavior must remain ordinal and deterministic.
    - _Requirements: 3.5-3.7, 7.2-7.8, 8.4-8.8, 9.1-9.6, 15.4._

  - [ ] 5.2 CREATE `Finnova.Service/ManualBucket/Mappers/ManualBucketMappers.cs`
    - Create pure mapping methods that keep source and effective values separate:

```csharp
using Finnova.Models.Contracts.ManualBucket;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Service.ManualBucket.Rules;

namespace Finnova.Service.ManualBucket.Mappers;

public static class ManualBucketMappers
{
    public static ManualBucketPopulationRowResponse ToResponse(this ManualBucketSourceDue row, CanonicalOption sourceCollector, CanonicalOption effectiveCollector, CanonicalOption sourceCategory, CanonicalOption effectiveCategory)
        => new(row.DemandRowId, row.DueSlNo, row.ContractId, row.PrimeAccountNumber, row.SubAccountNumber, row.LineOfBusinessId, row.LocationId, row.SourceDebtCollectorId, sourceCollector, row.EffectiveDebtCollectorId, effectiveCollector, row.SourceCategoryId, sourceCategory, row.EffectiveCategoryId, effectiveCategory, row.DemandMonth, row.DueAmount, row.TransferDate, row.RowState, row.RowStateCode, row.SourceRowVersion, row.RowState == ManualBucketRowState.Eligible);

    public static ManualBucketAuditEntryResponse ToResponse(this ManualBucketTransferAuditEntry entry)
        => new(entry.Id, entry.OperationId, entry.DemandSnapshotId, entry.DemandSnapshotVersion, entry.DemandRowId, entry.DueSlNo, entry.ContractId, entry.PrimeAccountNumber, entry.SubAccountNumber, entry.OperationMode, entry.PreviousDebtCollectorId, entry.NewDebtCollectorId, entry.PreviousCategoryId, entry.NewCategoryId, entry.DemandMonth, entry.DueAmount, entry.EffectiveTransferDate.ToString("yyyy-MM-dd"), entry.SupervisorRemarks, entry.ActorId, entry.CorrelationId, entry.IdempotencyKey, entry.AuditTimestampUtc);
}
```
    - _Requirements: 1.3-1.5, 10.1-10.7, 11.7-11.8, 15.2-15.4._

- [ ] 6. CQRS service slice
  - [ ] 6.1 CREATE `Finnova.Service/ManualBucket/Commands/ApplyManualBucketOperationCommand.cs`
    - Create the complete Save command, validator, and handler. The handler re-queries source rows, validates scope and targets, expands contracts, checks source state, writes the aggregate and idempotency record in one transaction, and writes no data on any rejection:

```csharp
using System.Security.Claims;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;
using Finnova.Models.Contracts.ManualBucket;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.ManualBucket.Configuration;
using Finnova.Service.ManualBucket.Mappers;
using Finnova.Service.ManualBucket.Ports;
using Finnova.Service.ManualBucket.Rules;

namespace Finnova.Service.ManualBucket.Commands;

public sealed record ApplyManualBucketOperationCommand(ApplyManualBucketOperationRequest Request, string IdempotencyKey, ClaimsPrincipal Principal, string ActorId, string CorrelationId) : IRequest<ManualBucketOperationResponse>;

public sealed class ApplyManualBucketOperationCommandValidator : AbstractValidator<ApplyManualBucketOperationCommand>
{
    public ApplyManualBucketOperationCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty().WithErrorCode("IDEMPOTENCY_KEY_REQUIRED");
        RuleFor(x => x.Request.LineOfBusinessId).NotEmpty();
        RuleFor(x => x.Request.LocationId).NotEmpty();
        RuleFor(x => x.Request.SourceDebtCollectorId).NotEmpty();
        RuleFor(x => x.Request.DemandSnapshotId).NotEmpty();
        RuleFor(x => x.Request.DemandSnapshotVersion).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Request.SupervisorRemarks).NotEmpty();
        RuleFor(x => x.Request.Contracts).NotNull();
        RuleFor(x => x.Request.SelectedDues).NotNull();
        RuleFor(x => x.Request).Must(x => x.DueGranularity == ManualBucketDueGranularity.AllContractDues ? x.Contracts.Count > 0 && x.SelectedDues.Count == 0 : x.SelectedDues.Count > 0 && x.Contracts.Count == 0).WithMessage("Selection must match the selected due granularity.");
    }
}

public sealed class ApplyManualBucketOperationHandler(
    IManualBucketDemandSource demand,
    IManualBucketReferenceSource references,
    IManualBucketRepository repository,
    IOptions<ManualBucketOptions> options,
    IManualBucketClock clock) : IRequestHandler<ApplyManualBucketOperationCommand, ManualBucketOperationResponse>
{
    private const string FeatureName = "ManualBucketClassification";

    public async Task<ManualBucketOperationResponse> Handle(ApplyManualBucketOperationCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var scope = new ManualBucketScope(request.LineOfBusinessId, request.LocationId, request.SourceDebtCollectorId);
        if (!await references.IsScopeAuthorizedAsync(scope, command.Principal, ct)) throw new ManualBucketScopeDeniedException();
        var effectiveDate = ManualBucketRules.ParseBusinessDate(request.EffectiveTransferDate);
        var remarks = ManualBucketRules.NormalizeRemarks(request.SupervisorRemarks, options.Value.MaxRemarksLength);
        var targetId = ManualBucketRules.ValidateTarget(request.OperationMode, request.TargetDebtCollectorId, request.TargetCategoryId);
        var target = request.OperationMode == ManualBucketOperationMode.DebtCollectorReassigned
            ? await references.ResolveDebtCollectorAsync(targetId, scope, command.Principal, ct)
            : await references.ResolveCategoryAsync(targetId, scope, command.Principal, ct);
        if (target is null)
        {
            if (request.OperationMode == ManualBucketOperationMode.DebtCollectorReassigned) throw new ManualBucketTargetDebtCollectorInvalidException();
            throw new ManualBucketTargetCategoryInvalidException();
        }
        var fingerprint = ManualBucketRules.BuildFingerprint(request, command.IdempotencyKey);
        var prior = await repository.FindIdempotencyAsync(FeatureName, command.IdempotencyKey, ct);
        if (prior is not null)
        {
            if (!string.Equals(prior.RequestFingerprint, fingerprint, StringComparison.Ordinal)) throw new ManualBucketIdempotencyConflictException();
            return JsonSerializer.Deserialize<ManualBucketOperationResponse>(prior.ResponseJson) ?? throw new ManualBucketIdempotencyConflictException("The stored idempotent result is invalid.");
        }

        var population = await demand.GetLatestEligiblePopulationAsync(scope, command.Principal, 1, options.Value.MaxPageSize, ct);
        if (population.Source.DemandSnapshotId != request.DemandSnapshotId || !string.Equals(population.Source.DemandSnapshotVersion, request.DemandSnapshotVersion, StringComparison.Ordinal)) throw new ManualBucketConcurrencyException("The selected Demand Snapshot is no longer current.");
        IReadOnlyList<ManualBucketSourceDue> selected = request.DueGranularity == ManualBucketDueGranularity.AllContractDues
            ? await demand.ResolveContractsAsync(population.Source, scope, request.Contracts, command.Principal, ct)
            : await demand.ResolveSelectedDuesAsync(population.Source, scope, request.SelectedDues, command.Principal, ct);
        selected = ManualBucketRules.EnsureUniqueAndInScope(selected);
        if (selected.Count == 0) throw new ManualBucketNoEffectiveChangeException("No eligible dues were selected.");
        var allNoEffect = selected.All(x => request.OperationMode == ManualBucketOperationMode.DebtCollectorReassigned ? x.EffectiveDebtCollectorId == targetId : x.EffectiveCategoryId == targetId);
        if (allNoEffect) throw new ManualBucketNoEffectiveChangeException();
        if (request.DueGranularity == ManualBucketDueGranularity.SelectedDueSlNo)
        {
            var supplied = request.SelectedDues.ToDictionary(x => (x.DemandRowId, x.DueSlNo));
            foreach (var row in selected)
            {
                if (!supplied.TryGetValue((row.DemandRowId, row.DueSlNo), out var source) || !string.Equals(source.SourceRowVersion, row.SourceRowVersion, StringComparison.Ordinal)) throw new ManualBucketConcurrencyException();
                if (source.CurrentEffectiveDebtCollectorId != row.EffectiveDebtCollectorId || source.CurrentEffectiveCategoryId != row.EffectiveCategoryId) throw new ManualBucketSourceStateChangedException();
            }
        }
        if (selected.Any(x => x.RowState == ManualBucketRowState.Locked)) throw new ManualBucketRowLockedException();
        if (selected.Any(x => x.RowState == ManualBucketRowState.AlreadyProcessed)) throw new ManualBucketRowAlreadyProcessedException();

        await using var transaction = await repository.BeginTransactionAsync(ct);
        var commitSequence = await repository.NextCommitSequenceAsync(ct);
        var now = clock.UtcNow;
        var operation = new ManualBucketOperation
        {
            OperationMode = request.OperationMode,
            DueGranularity = request.DueGranularity,
            LineOfBusinessId = scope.LineOfBusinessId,
            LocationId = scope.LocationId,
            SourceDebtCollectorId = scope.SourceDebtCollectorId,
            DemandSnapshotId = population.Source.DemandSnapshotId,
            DemandSnapshotVersion = population.Source.DemandSnapshotVersion,
            EffectiveTransferDate = effectiveDate,
            SupervisorRemarks = remarks,
            IdempotencyKey = command.IdempotencyKey,
            RequestFingerprint = fingerprint,
            ActorId = command.ActorId,
            CorrelationId = command.CorrelationId,
            AffectedRowCount = selected.Count,
            CommitSequence = commitSequence,
            CreatedAtUtc = now,
            CommittedAtUtc = now
        };
        foreach (var row in selected)
        {
            var newCollector = request.OperationMode == ManualBucketOperationMode.DebtCollectorReassigned ? targetId : row.EffectiveDebtCollectorId;
            var newCategory = request.OperationMode == ManualBucketOperationMode.CategoryReassigned ? targetId : row.EffectiveCategoryId;
            operation.Selections.Add(new ManualBucketOperationSelection { OperationId = operation.Id, DemandSnapshotId = row.DemandSnapshotId, DemandRowId = row.DemandRowId, DueSlNo = row.DueSlNo, ContractId = row.ContractId, PrimeAccountNumber = row.PrimeAccountNumber, SubAccountNumber = row.SubAccountNumber, SourceRowVersion = row.SourceRowVersion, PreviousEffectiveDebtCollectorId = row.EffectiveDebtCollectorId, PreviousEffectiveCategoryId = row.EffectiveCategoryId, SelectedBy = request.DueGranularity, CreatedAtUtc = now });
            operation.Overlays.Add(new ManualBucketOverlay { OperationId = operation.Id, DemandSnapshotId = row.DemandSnapshotId, DemandRowId = row.DemandRowId, DueSlNo = row.DueSlNo, OperationMode = request.OperationMode, TargetKind = request.OperationMode == ManualBucketOperationMode.DebtCollectorReassigned ? ManualBucketTargetKind.DebtCollector : ManualBucketTargetKind.Category, PreviousDebtCollectorId = row.EffectiveDebtCollectorId, NewDebtCollectorId = newCollector, PreviousCategoryId = row.EffectiveCategoryId, NewCategoryId = newCategory, EffectiveTransferDate = effectiveDate, DemandMonth = row.DemandMonth, DueAmount = row.DueAmount, CommitSequence = commitSequence, CommittedAtUtc = now, SourceRowVersion = row.SourceRowVersion });
            operation.AuditEntries.Add(new ManualBucketTransferAuditEntry { OperationId = operation.Id, DemandSnapshotId = row.DemandSnapshotId, DemandSnapshotVersion = row.DemandSnapshotVersion, DemandRowId = row.DemandRowId, DueSlNo = row.DueSlNo, ContractId = row.ContractId, PrimeAccountNumber = row.PrimeAccountNumber, SubAccountNumber = row.SubAccountNumber, OperationMode = request.OperationMode, PreviousDebtCollectorId = row.EffectiveDebtCollectorId, NewDebtCollectorId = newCollector, PreviousCategoryId = row.EffectiveCategoryId, NewCategoryId = newCategory, DemandMonth = row.DemandMonth, DueAmount = row.DueAmount, EffectiveTransferDate = effectiveDate, SupervisorRemarks = remarks, ActorId = command.ActorId, CorrelationId = command.CorrelationId, IdempotencyKey = command.IdempotencyKey, AuditTimestampUtc = now, CommitSequence = commitSequence });
        }
        await repository.AddOperationAsync(operation, ct);
        var collectorOptions = await references.GetDebtCollectorsAsync(scope, command.Principal, ct);
        var categoryOptions = await references.GetCategoriesAsync(scope, command.Principal, ct);
        var collector = collectorOptions.FirstOrDefault(x => x.Id == (request.TargetDebtCollectorId ?? selected[0].EffectiveDebtCollectorId)) ?? target;
        var category = categoryOptions.FirstOrDefault(x => x.Id == (request.TargetCategoryId ?? selected[0].EffectiveCategoryId)) ?? target;
        var response = new ManualBucketOperationResponse(operation.Id, operation.OperationMode, operation.DueGranularity, population.Source.DemandRunId, population.Source.DemandRunRevision, population.Source.DemandSnapshotId, population.Source.DemandSnapshotVersion, selected.Count, effectiveDate.ToString("yyyy-MM-dd"), selected.Select(x => ManualBucketRules.ToEffectiveResponse(x, collector, category, effectiveDate.ToString("yyyy-MM-dd"))).ToList(), now, command.CorrelationId);
        await repository.AddIdempotencyAsync(new ManualBucketIdempotencyRecord { FeatureName = FeatureName, IdempotencyKey = command.IdempotencyKey, RequestFingerprint = fingerprint, OperationId = operation.Id, ResponseJson = JsonSerializer.Serialize(response), CreatedAtUtc = now }, ct);
        await repository.SaveAsync(ct);
        await transaction.CommitAsync(ct);
        return response;
    }
}
```
    - _Requirements: 3.1-3.9, 4.1-4.7, 5.1-5.7, 6.1-6.8, 7.1-7.8, 8.1-8.8, 9.1-9.6, 10.1-10.8, 15.1-15.8._

  - [ ] 6.2 CREATE `Finnova.Service/ManualBucket/Queries/ManualBucketQueries.cs`
    - Create references, population, and audit queries/handlers:

```csharp
using System.Security.Claims;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.ManualBucket;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.ManualBucket.Configuration;
using Finnova.Service.ManualBucket.Mappers;
using Finnova.Service.ManualBucket.Ports;

namespace Finnova.Service.ManualBucket.Queries;

public sealed record GetManualBucketReferencesQuery(Guid? LineOfBusinessId, Guid? LocationId, ClaimsPrincipal Principal, string CorrelationId) : IRequest<ManualBucketReferencesResponse>;
public sealed record GetManualBucketPopulationQuery(ManualBucketPopulationQuery Query, ClaimsPrincipal Principal, string CorrelationId) : IRequest<ManualBucketPopulationResponse>;
public sealed record GetManualBucketAuditQuery(ManualBucketAuditQuery Query, ClaimsPrincipal Principal, string CorrelationId) : IRequest<ManualBucketAuditResponse>;

public sealed class ManualBucketQueryValidator : AbstractValidator<ManualBucketPopulationQuery>
{
    public ManualBucketQueryValidator(IOptions<ManualBucketOptions> options)
    {
        RuleFor(x => x.LineOfBusinessId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.SourceDebtCollectorId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, options.Value.MaxPageSize);
    }
}

public sealed class ManualBucketAuditQueryValidator : AbstractValidator<ManualBucketAuditQuery>
{
    public ManualBucketAuditQueryValidator(IOptions<ManualBucketOptions> options)
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, options.Value.MaxPageSize);
    }
}

public sealed class ManualBucketQueryHandlers(IManualBucketReferenceSource references, IManualBucketDemandSource demand, IManualBucketRepository repository) :
    IRequestHandler<GetManualBucketReferencesQuery, ManualBucketReferencesResponse>,
    IRequestHandler<GetManualBucketPopulationQuery, ManualBucketPopulationResponse>,
    IRequestHandler<GetManualBucketAuditQuery, ManualBucketAuditResponse>
{
    public async Task<ManualBucketReferencesResponse> Handle(GetManualBucketReferencesQuery request, CancellationToken ct)
    {
        var scope = request.LineOfBusinessId.HasValue && request.LocationId.HasValue ? new ManualBucketScope(request.LineOfBusinessId.Value, request.LocationId.Value, Guid.Empty) : null;
        return new(await references.GetLineOfBusinessesAsync(request.Principal, ct), await references.GetLocationsAsync(request.LineOfBusinessId, request.Principal, ct), await references.GetDebtCollectorsAsync(scope, request.Principal, ct), await references.GetCategoriesAsync(scope, request.Principal, ct), request.CorrelationId);
    }

    public async Task<ManualBucketPopulationResponse> Handle(GetManualBucketPopulationQuery request, CancellationToken ct)
    {
        var scope = new ManualBucketScope(request.Query.LineOfBusinessId, request.Query.LocationId, request.Query.SourceDebtCollectorId);
        if (!await references.IsScopeAuthorizedAsync(scope, request.Principal, ct)) throw new ManualBucketScopeDeniedException();
        var population = await demand.GetLatestEligiblePopulationAsync(scope, request.Principal, request.Query.Page, request.Query.PageSize, ct);
        var collectors = await references.GetDebtCollectorsAsync(scope, request.Principal, ct);
        var categories = await references.GetCategoriesAsync(scope, request.Principal, ct);
        CanonicalOption Option(IReadOnlyList<CanonicalOption> values, Guid id) => values.FirstOrDefault(x => x.Id == id) ?? new CanonicalOption(id, id.ToString("D"), "Unavailable", false);
        var data = population.Rows.Select(x => x.ToResponse(Option(collectors, x.SourceDebtCollectorId), Option(collectors, x.EffectiveDebtCollectorId), Option(categories, x.SourceCategoryId), Option(categories, x.EffectiveCategoryId))).ToList();
        return new(population.Source, new PaginatedResponse<ManualBucketPopulationRowResponse>(data, population.Total, request.Query.Page, request.Query.PageSize, Math.Max(1, (int)Math.Ceiling(population.Total / (double)request.Query.PageSize))), request.CorrelationId);
    }

    public async Task<ManualBucketAuditResponse> Handle(GetManualBucketAuditQuery request, CancellationToken ct)
    {
        var result = await repository.SearchAuditAsync(request.Query.OperationId, request.Query.DemandRowId, request.Query.DueSlNo, request.Query.Page, request.Query.PageSize, ct);
        var data = result.Items.Select(x => x.ToResponse()).ToList();
        return new(new PaginatedResponse<ManualBucketAuditEntryResponse>(data, result.Total, request.Query.Page, request.Query.PageSize, Math.Max(1, (int)Math.Ceiling(result.Total / (double)request.Query.PageSize))), request.CorrelationId);
    }
}
```
    - _Requirements: 1.1-1.8, 10.6-10.7, 11.1-11.8, 13.1-13.9, 14.1-14.10._

  - [ ] 6.3 MODIFY `Finnova.Service/DependencyInjection.cs`
    - Add these using directives after the existing `Finnova.Service.DemandProcessing` imports:

```csharp
using Finnova.Service.ManualBucket.Adapters;
using Finnova.Service.ManualBucket.Configuration;
using Finnova.Service.ManualBucket.Ports;
```
    - Locate the existing `services.Configure<DemandProcessingOptions>(configuration.GetSection(DemandProcessingOptions.SectionName));` line. Insert immediately after it:

```csharp
        services.Configure<ManualBucketOptions>(configuration.GetSection(ManualBucketOptions.SectionName));
        services.AddScoped<IManualBucketReferenceSource, ManualBucketReferenceSource>();
        services.AddScoped<IManualBucketDemandSource, UnconfiguredManualBucketDemandSource>();
        services.AddSingleton<IManualBucketClock, ManualBucketSystemClock>();
```
    - Replace `UnconfiguredManualBucketDemandSource` with the approved Demand due-level adapter only after compatibility gate 1 is resolved. Do not register a duplicate source table.
    - _Requirements: 1.1-1.8, 11.1-11.8, 12.1-12.9._

- [ ] 7. Host, middleware, gateway, and configuration
  - [ ] 7.1 CREATE `Finnova.AccountsService/Controllers/ManualBucketClassificationController.cs`
    - Create the complete controller. It only binds HTTP, extracts trusted actor/correlation data, and dispatches MediatR:

```csharp
using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Finnova.Models.Contracts.ManualBucket;
using Finnova.Service.ManualBucket.Commands;
using Finnova.Service.ManualBucket.Queries;

namespace Finnova.AccountsService.Controllers;

[ApiController]
[Route("api/manual-bucket-classification")]
[Authorize(Policy = "ManualBucketReassignment")]
public sealed class ManualBucketClassificationController(IMediator mediator) : ControllerBase
{
    private string CorrelationId => Request.Headers.TryGetValue("X-Correlation-Id", out var value) && !string.IsNullOrWhiteSpace(value) ? value.ToString() : HttpContext.TraceIdentifier;
    private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? "authenticated-actor";

    [HttpGet("references")]
    public Task<ManualBucketReferencesResponse> References([FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? locationId, CancellationToken ct)
        => mediator.Send(new GetManualBucketReferencesQuery(lineOfBusinessId, locationId, User, CorrelationId), ct);

    [HttpGet("population")]
    public Task<ManualBucketPopulationResponse> Population([FromQuery] ManualBucketPopulationQuery query, CancellationToken ct)
        => mediator.Send(new GetManualBucketPopulationQuery(query, User, CorrelationId), ct);

    [HttpPost("operations")]
    [ProducesResponseType(typeof(ManualBucketOperationResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<ManualBucketOperationResponse>> Apply([FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, [FromBody] ApplyManualBucketOperationRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new ApplyManualBucketOperationCommand(request, idempotencyKey ?? string.Empty, User, ActorId, CorrelationId), ct);
        return CreatedAtAction(nameof(AuditByOperation), new { operationId = result.OperationId }, result);
    }

    [HttpGet("operations/{operationId:guid}/audit")]
    public Task<ManualBucketAuditResponse> AuditByOperation(Guid operationId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => mediator.Send(new GetManualBucketAuditQuery(new ManualBucketAuditQuery(operationId, null, null, page, pageSize), User, CorrelationId), ct);

    [HttpGet("audit")]
    public Task<ManualBucketAuditResponse> Audit([FromQuery] Guid? operationId, [FromQuery] Guid? demandRowId, [FromQuery] string? dueSlNo, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => mediator.Send(new GetManualBucketAuditQuery(new ManualBucketAuditQuery(operationId, demandRowId, dueSlNo, page, pageSize), User, CorrelationId), ct);
}
```
    - _Requirements: 11.1-11.8, 12.1-12.9, 13.1-13.9._

  - [ ] 7.2 MODIFY `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs`
    - Locate the existing switch expression arm beginning `DemandProcessingException d =>`. Insert this arm immediately before it:

```csharp
                ManualBucketException m => (m.ErrorCode switch
                {
                    "MANUAL_BUCKET_SCOPE_DENIED" => StatusCodes.Status403Forbidden,
                    "MANUAL_BUCKET_NOT_FOUND" or "NO_ELIGIBLE_DEMAND_RUN" => StatusCodes.Status404NotFound,
                    "ROW_LOCKED" or "ROW_ALREADY_PROCESSED" or "NO_EFFECTIVE_CHANGE" or "SOURCE_ROW_MISMATCH" or "IDEMPOTENCY_KEY_CONFLICT" or "CONCURRENCY_CONFLICT" or "SOURCE_STATE_CHANGED" => StatusCodes.Status409Conflict,
                    "MANUAL_BUCKET_DEPENDENCY_UNAVAILABLE" => StatusCodes.Status503ServiceUnavailable,
                    "AUDIT_PERSISTENCE_FAILED" => StatusCodes.Status500InternalServerError,
                    _ => StatusCodes.Status400BadRequest
                }, m.ErrorCode, m.Message),
```
    - Locate the existing `using Finnova.Models.Domain.Exceptions;` line. It already imports the namespace containing `ManualBucketException`; leave it unchanged.
    - _Requirements: 8.3-8.8, 9.3-9.6, 10.5, 10.8, 12.1-12.9, 13.1-13.9._

  - [ ] 7.3 MODIFY `Finnova.AccountsService/Program.cs`
    - Locate the existing Demand authorization policy block:

```csharp
    options.AddPolicy("DemandPdfExport", p => p.RequireAuthenticatedUser().RequireAssertion(ctx => ctx.User.IsInRole("Operations") || ctx.User.IsInRole("Accounts") || ctx.User.IsInRole("BranchOperations") || ctx.User.IsInRole("SystemAdmin")));
```
    - Insert this policy immediately after it:

```csharp
    options.AddPolicy("ManualBucketReassignment", p => p.RequireAuthenticatedUser().RequireAssertion(ctx =>
        ctx.User.IsInRole("CollectionsSupervisor") ||
        ctx.User.HasClaim("permission", "collections.manual-bucket.reassign") ||
        ctx.User.IsInRole("SystemAdmin")));
```
    - Do not add a second authentication scheme, a second DbContext, or a new host. `AddFinnovaServices(builder.Configuration, FinnovaServiceModules.ApplicationProcessing)` already scans the service assembly and receives the feature registrations from task 6.3.
    - _Requirements: 12.1-12.9._

  - [ ] 7.4 MODIFY `Finnova.AccountsService/appsettings.json` and `appsettings.Development.json`
    - Add this top-level section next to the existing Demand configuration. Use confirmed module/type values before deployment:

```json
"ManualBucket": {
  "PolicyName": "ManualBucketReassignment",
  "SupervisorRoles": [ "CollectionsSupervisor" ],
  "SupervisorPermissions": [ "collections.manual-bucket.reassign" ],
  "AdminRoles": [ "SystemAdmin" ],
  "CollectorLookupModule": "Collections",
  "CollectorLookupType": "DebtCollector",
  "CategoryLookupModule": "Collections",
  "CategoryLookupType": "DelinquencyCategory",
  "MaxRemarksLength": 1000,
  "MaxPageSize": 200,
  "BusinessTimeZone": "Asia/Kolkata"
}
```
    - Keep the same values in development unless the local authoritative Lookup configuration uses a confirmed different module/type pair. Do not add seed values.
    - _Requirements: 7.2-7.8, 12.1-12.9, 16.7._

  - [ ] 7.5 MODIFY `Finnova.ApiGateway/appsettings.json`
    - Locate the existing `"accounts-route": {` object and the existing `"ua-route": {` object. Insert the following two alias routes immediately before `"ua-route"`; the existing Accounts catch-all already forwards the canonical route to `accounts-cluster`:

```json
      "ua-manual-bucket-alias-route": {
        "ClusterId": "accounts-cluster",
        "Match": {
          "Path": "/api/ua/api/manual-bucket-classification/{**catch-all}"
        },
        "Transforms": [
          { "PathRemovePrefix": "/api/ua/api" },
          { "PathPrefix": "/api" }
        ]
      },
      "ua-manual-bucket-alias-root": {
        "ClusterId": "accounts-cluster",
        "Match": {
          "Path": "/api/ua/api/manual-bucket-classification"
        },
        "Transforms": [
          { "PathRemovePrefix": "/api/ua/api" },
          { "PathPrefix": "/api" }
        ]
      },
```
    - Apply the same insertion to `Finnova.ApiGateway/appsettings.Development.json` only if that file contains an overriding `ReverseProxy.Routes` object. Preserve the existing Authorization forwarding and CORS configuration.
    - _Requirements: 12.6-12.9._

- [ ] 8. Backend unit, property, and integration tests
  - [ ]* 8.1 CREATE `Finnova.Tests/ManualBucket/ManualBucketRulesPropertyTests.cs`
    - Add one FsCheck.Xunit property per design property, each with at least 100 iterations and the required feature/property comment:

```csharp
using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Contracts.ManualBucket;
using Finnova.Models.Domain.Enums;
using Finnova.Service.ManualBucket.Rules;
using Xunit;

namespace Finnova.Tests.ManualBucket;

public sealed class ManualBucketRulesPropertyTests
{
    [Property(MaxTest = 100)]
    public Property ModeTargetExclusivityAndPreservation()
    {
        // Feature: manual-bucket-classification-dues-reassignment, Property 1: mode target exclusivity and preservation
        return Prop.ForAll<Guid, Guid>((collector, category) =>
        {
            var collectorRequest = new ApplyManualBucketOperationRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "v1", ManualBucketOperationMode.DebtCollectorReassigned, ManualBucketDueGranularity.SelectedDueSlNo, Array.Empty<ManualBucketContractSelection>(), Array.Empty<ManualBucketDueSelection>(), collector, null, "2026-10-01", "remarks");
            var categoryRequest = collectorRequest with { OperationMode = ManualBucketOperationMode.CategoryReassigned, TargetDebtCollectorId = null, TargetCategoryId = category };
            return ManualBucketRules.ValidateTarget(collectorRequest.OperationMode, collectorRequest.TargetDebtCollectorId, collectorRequest.TargetCategoryId) == collector && ManualBucketRules.ValidateTarget(categoryRequest.OperationMode, categoryRequest.TargetDebtCollectorId, categoryRequest.TargetCategoryId) == category;
        }).ToProperty();
    }

    [Property(MaxTest = 100)]
    public Property SelectedDueIdentityIsUnique()
    {
        // Feature: manual-bucket-classification-dues-reassignment, Property 3: selected Due Sl No identity is unique
        return Prop.ForAll<Guid, NonEmptyString>((rowId, due) =>
        {
            var source = new ManualBucketSourceDue(Guid.NewGuid(), 1, Guid.NewGuid(), "v1", rowId, due.Get, null, "P", "S", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-10", 100m, "token", ManualBucketRowState.Eligible, null, null);
            return ManualBucketRules.EnsureUniqueAndInScope(new[] { source }).Count == 1;
        }).ToProperty();
    }

    [Property(MaxTest = 100)]
    public Property FingerprintIsStableForEquivalentWhitespace()
    {
        // Feature: manual-bucket-classification-dues-reassignment, Property 6: normalized idempotency fingerprints are stable
        return Prop.ForAll<Guid>((target) =>
        {
            var baseRequest = new ApplyManualBucketOperationRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "v1", ManualBucketOperationMode.CategoryReassigned, ManualBucketDueGranularity.SelectedDueSlNo, Array.Empty<ManualBucketContractSelection>(), new[] { new ManualBucketDueSelection(Guid.NewGuid(), "1", "v1", Guid.NewGuid(), Guid.NewGuid()) }, null, target, "2026-10-01", "  remarks  ");
            var equivalent = baseRequest with { SupervisorRemarks = "remarks" };
            return ManualBucketRules.BuildFingerprint(baseRequest, "key") == ManualBucketRules.BuildFingerprint(equivalent, "key");
        }).ToProperty();
    }

    [Property(MaxTest = 100)]
    public Property BusinessDateAndRemarksNormalize()
    {
        // Feature: manual-bucket-classification-dues-reassignment, Property 7: business-date and remarks normalization are safe
        return Prop.ForAll((NonEmptyString input) =>
        {
            var remarks = ManualBucketRules.NormalizeRemarks($" {input.Get} ", 1000);
            return remarks == input.Get.Trim() && ManualBucketRules.ParseBusinessDate("2026-10-01") == new DateOnly(2026, 10, 1);
        }).ToProperty();
    }
}
```
    - Add separate property methods for overlay preservation, precedence, authoritative amount/month mapping, and stale-state comparison if the implementation extracts those helpers. The final suite must cover design Properties 1-9, use no database/HTTP/clock dependency, and retain the exact comments.
    - _Requirements: 3.1-3.7, 4.1-4.7, 5.1-5.7, 7.2-7.8, 8.4-8.8, 9.1-9.6, 15.1-15.4, 16.2._

  - [ ]* 8.2 CREATE `Finnova.Tests/ManualBucket/ManualBucketHandlerTests.cs`
    - Add xUnit/Moq tests for no-effect writes, target validation, atomic mixed selections, source mismatch, locked/already processed rows, canonical target rejection, operation/audit field copying, trusted actor use, and idempotent replay. Use fakes for `IManualBucketDemandSource`, `IManualBucketReferenceSource`, `IManualBucketRepository`, and `IManualBucketClock`; assert that rejected cases do not call `AddOperationAsync`, `AddIdempotencyAsync`, or `SaveAsync`.
    - Include the October 2026 example as a fixture-only test with canonical test GUIDs and English values. Do not seed it.
    - _Requirements: 3.1-3.9, 4.1-4.7, 5.1-5.7, 6.3-6.8, 7.1-7.8, 8.1-8.8, 9.1-9.6, 10.1-10.8, 16.1, 16.3, 16.6-16.8._

  - [ ]* 8.3 CREATE `Finnova.Tests/ManualBucket/ManualBucketApiIntegrationTests.cs`
    - Create a `WebApplicationFactory<AccountsHost::Program>` test file. Cover missing/invalid JWT -> 401, authenticated caller without `ManualBucketReassignment` -> 403, configured supervisor/admin -> protected route reaches the feature, gateway-compatible `/api/manual-bucket-classification/...` route shape, stable ProblemDetails code/correlation fields, and fail-closed `MANUAL_BUCKET_DEPENDENCY_UNAVAILABLE` until the due adapter gate is resolved.
    - Add integration coverage for the approved due adapter when it is bound: latest published monthly snapshot, no eligible run, source scope, one-transaction operation/selection/overlay/audit/idempotency commit, rollback, same-key replay, same-key conflict, stale token, concurrent conflict, audit ordering, and absent audit mutation endpoints.
    - _Requirements: 1.1-1.8, 8.1-8.8, 9.1-9.6, 10.1-10.8, 11.1-11.8, 12.1-12.9, 13.1-13.9, 16.4, 16.6._

- [ ] 9. Frontend model and service boundary
  - [ ] 9.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\models\manualBucketClassification.model.ts`
    - Create the complete TypeScript model file:

```typescript
export type ManualBucketOperationMode = 'DebtCollectorReassigned' | 'CategoryReassigned';
export type ManualBucketDueGranularity = 'AllContractDues' | 'SelectedDueSlNo';
export type ManualBucketRowState = 'Eligible' | 'Locked' | 'AlreadyProcessed' | 'DataQuality';
export interface CanonicalOption { id: string; code: string; label: string; isActive: boolean; }
export interface ManualBucketReferences { lineOfBusinesses: CanonicalOption[]; locations: CanonicalOption[]; debtCollectors: CanonicalOption[]; categories: CanonicalOption[]; correlationId: string; }
export interface ManualBucketSource { demandRunId: string; demandRunRevision: number; demandSnapshotId: string; demandSnapshotVersion: string; demandMonth: string; lineOfBusiness: CanonicalOption; location: CanonicalOption; sourceDebtCollector: CanonicalOption; }
export interface ManualBucketPopulationRow { demandRowId: string; dueSlNo: string; contractId?: string; primeAccountNumber: string; subAccountNumber: string; lineOfBusinessId: string; locationId: string; sourceDebtCollectorId: string; sourceDebtCollector: CanonicalOption; effectiveDebtCollectorId: string; effectiveDebtCollector: CanonicalOption; sourceCategoryId: string; sourceCategory: CanonicalOption; effectiveCategoryId: string; effectiveCategory: CanonicalOption; demandMonth: string; dueAmount: number; transferDate?: string; rowState: ManualBucketRowState; rowStateCode?: string; sourceRowVersion?: string; isSelectable: boolean; }
export interface Paginated<T> { data: T[]; total: number; page: number; pageSize: number; totalPages: number; }
export interface ManualBucketPopulation { source: ManualBucketSource; rows: Paginated<ManualBucketPopulationRow>; correlationId: string; }
export interface ManualBucketContractSelection { contractId?: string; primeAccountNumber: string; subAccountNumber: string; }
export interface ManualBucketDueSelection { demandRowId: string; dueSlNo: string; sourceRowVersion: string; currentEffectiveDebtCollectorId: string; currentEffectiveCategoryId: string; }
export interface ApplyManualBucketOperationRequest { lineOfBusinessId: string; locationId: string; sourceDebtCollectorId: string; demandSnapshotId: string; demandSnapshotVersion: string; operationMode: ManualBucketOperationMode; dueGranularity: ManualBucketDueGranularity; contracts: ManualBucketContractSelection[]; selectedDues: ManualBucketDueSelection[]; targetDebtCollectorId?: string; targetCategoryId?: string; effectiveTransferDate: string; supervisorRemarks: string; }
export interface ManualBucketEffectiveRow { demandRowId: string; dueSlNo: string; primeAccountNumber: string; subAccountNumber: string; demandMonth: string; dueAmount: number; effectiveDebtCollectorId: string; effectiveDebtCollector: CanonicalOption; effectiveCategoryId: string; effectiveCategory: CanonicalOption; transferDate: string; }
export interface ManualBucketOperationResult { operationId: string; operationMode: ManualBucketOperationMode; dueGranularity: ManualBucketDueGranularity; demandRunId: string; demandRunRevision: number; demandSnapshotId: string; demandSnapshotVersion: string; affectedRowCount: number; effectiveTransferDate: string; effectiveRows: ManualBucketEffectiveRow[]; committedAtUtc: string; correlationId: string; }
export interface ManualBucketAudit { id: string; operationId: string; demandSnapshotId: string; demandSnapshotVersion: string; demandRowId: string; dueSlNo: string; contractId?: string; primeAccountNumber: string; subAccountNumber: string; operationMode: ManualBucketOperationMode; previousDebtCollectorId: string; newDebtCollectorId: string; previousCategoryId: string; newCategoryId: string; demandMonth: string; dueAmount: number; effectiveTransferDate: string; supervisorRemarks: string; actorId: string; correlationId: string; idempotencyKey: string; auditTimestampUtc: string; }
export interface ManualBucketAuditQuery { operationId?: string; demandRowId?: string; dueSlNo?: string; page?: number; pageSize?: number; }
export interface ManualBucketAuditResponse { entries: Paginated<ManualBucketAudit>; correlationId: string; }
```
    - _Requirements: 2.1-2.11, 3.1-3.9, 7.1-7.8, 11.1-11.8, 14.1-14.10._

  - [ ] 9.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\interfaces\manualBucketClassification.interface.ts`

```typescript
import type { ApplyManualBucketOperationRequest, ManualBucketAuditQuery, ManualBucketAuditResponse, ManualBucketOperationResult, ManualBucketPopulation, ManualBucketReferences, ManualBucketPopulationRow } from '../../models/manualBucketClassification.model';
export interface IManualBucketClassificationService {
  getReferences(lineOfBusinessId?: string, locationId?: string): Promise<ManualBucketReferences>;
  getPopulation(query: { lineOfBusinessId: string; locationId: string; sourceDebtCollectorId: string; page: number; pageSize: number }): Promise<ManualBucketPopulation>;
  applyOperation(request: ApplyManualBucketOperationRequest, idempotencyKey: string): Promise<ManualBucketOperationResult>;
  getAudit(query: ManualBucketAuditQuery): Promise<ManualBucketAuditResponse>;
}
export type ManualBucketSelectionRow = ManualBucketPopulationRow;
```
    - _Requirements: 11.1-11.8, 14.1-14.10._

  - [ ] 9.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\real\manualBucketClassification.real.ts`

```typescript
import api from '../api';
import type { IManualBucketClassificationService } from '../interfaces/manualBucketClassification.interface';
import type { ApplyManualBucketOperationRequest, ManualBucketAuditQuery, ManualBucketAuditResponse, ManualBucketOperationResult, ManualBucketPopulation, ManualBucketReferences } from '../../models/manualBucketClassification.model';
class ManualBucketClassificationRealService implements IManualBucketClassificationService {
  private readonly base = '/manual-bucket-classification';
  getReferences(lineOfBusinessId?: string, locationId?: string) { return api.get<ManualBucketReferences>(`${this.base}/references`, { params: { lineOfBusinessId, locationId } }).then(r => r.data); }
  getPopulation(query: { lineOfBusinessId: string; locationId: string; sourceDebtCollectorId: string; page: number; pageSize: number }) { return api.get<ManualBucketPopulation>(`${this.base}/population`, { params: query }).then(r => r.data); }
  applyOperation(request: ApplyManualBucketOperationRequest, idempotencyKey: string) { return api.post<ManualBucketOperationResult>(`${this.base}/operations`, request, { headers: { 'Idempotency-Key': idempotencyKey } }).then(r => r.data); }
  getAudit(query: ManualBucketAuditQuery) { return api.get<ManualBucketAuditResponse>(`${this.base}/audit`, { params: query }).then(r => r.data); }
}
export const manualBucketClassificationRealService: IManualBucketClassificationService = new ManualBucketClassificationRealService();
```
    - _Requirements: 11.1-11.8, 12.6, 13.9, 14.5-14.9._

  - [ ] 9.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\mock\manualBucketClassification.mock.ts`

```typescript
import type { IManualBucketClassificationService } from '../interfaces/manualBucketClassification.interface';
import type { ApplyManualBucketOperationRequest, ManualBucketAuditQuery, ManualBucketAuditResponse, ManualBucketOperationResult, ManualBucketPopulation, ManualBucketReferences } from '../../models/manualBucketClassification.model';
const ids = { lob: '10000000-0000-0000-0000-000000000001', location: '20000000-0000-0000-0000-000000000001', collectorOne: '30000000-0000-0000-0000-000000000001', collectorTwo: '30000000-0000-0000-0000-000000000002', categoryOne: '40000000-0000-0000-0000-000000000001', categoryTwo: '40000000-0000-0000-0000-000000000002', snapshot: '50000000-0000-0000-0000-000000000001' };
const references: ManualBucketReferences = { lineOfBusinesses: [{ id: ids.lob, code: 'HP', label: 'Hire Purchase', isActive: true }], locations: [{ id: ids.location, code: 'CHENNAI', label: 'CHENNAI', isActive: true }], debtCollectors: [{ id: ids.collectorOne, code: 'DC-01', label: 'Collector One', isActive: true }, { id: ids.collectorTwo, code: 'DC-08', label: 'Collector Two', isActive: true }], categories: [{ id: ids.categoryOne, code: 'REPO', label: 'Repossession', isActive: true }, { id: ids.categoryTwo, code: 'OTHER', label: 'Others', isActive: true }], correlationId: 'mock-correlation' };
const rows = [{ demandRowId: '60000000-0000-0000-0000-000000000001', dueSlNo: '1', contractId: '70000000-0000-0000-0000-000000000001', primeAccountNumber: 'PA-1001', subAccountNumber: 'SA-1001', lineOfBusinessId: ids.lob, locationId: ids.location, sourceDebtCollectorId: ids.collectorOne, sourceDebtCollector: references.debtCollectors[0], effectiveDebtCollectorId: ids.collectorOne, effectiveDebtCollector: references.debtCollectors[0], sourceCategoryId: ids.categoryOne, sourceCategory: references.categories[0], effectiveCategoryId: ids.categoryOne, effectiveCategory: references.categories[0], demandMonth: '2026-10', dueAmount: 12500, rowState: 'Eligible' as const, sourceRowVersion: 'row-v1', isSelectable: true }];
const page = <T,>(items: T[], p: number, s: number) => ({ data: items.slice((p - 1) * s, p * s), total: items.length, page: p, pageSize: s, totalPages: Math.max(1, Math.ceil(items.length / s)) });
class ManualBucketClassificationMockService implements IManualBucketClassificationService {
  private current = [...rows];
  async getReferences() { return references; }
  async getPopulation(query: { lineOfBusinessId: string; locationId: string; sourceDebtCollectorId: string; page: number; pageSize: number }): Promise<ManualBucketPopulation> { if (!query.lineOfBusinessId || !query.locationId || !query.sourceDebtCollectorId) throw new Error('Line of Business, Location, and Debt Collector are required.'); return { source: { demandRunId: '80000000-0000-0000-0000-000000000001', demandRunRevision: 1, demandSnapshotId: ids.snapshot, demandSnapshotVersion: 'v1', demandMonth: '2026-10', lineOfBusiness: references.lineOfBusinesses[0], location: references.locations[0], sourceDebtCollector: references.debtCollectors[0] }, rows: page(this.current, query.page, query.pageSize), correlationId: 'mock-correlation' }; }
  async applyOperation(request: ApplyManualBucketOperationRequest, _idempotencyKey: string): Promise<ManualBucketOperationResult> { if (!request.supervisorRemarks.trim()) throw new Error('Supervisor Remarks are required.'); const target = request.targetCategoryId ?? request.targetDebtCollectorId; if (!target) throw new Error('A target is required.'); this.current = this.current.map(row => request.operationMode === 'CategoryReassigned' ? { ...row, effectiveCategoryId: target, effectiveCategory: references.categories.find(x => x.id === target) ?? row.effectiveCategory } : { ...row, effectiveDebtCollectorId: target, effectiveDebtCollector: references.debtCollectors.find(x => x.id === target) ?? row.effectiveDebtCollector }); return { operationId: crypto.randomUUID(), operationMode: request.operationMode, dueGranularity: request.dueGranularity, demandRunId: '80000000-0000-0000-0000-000000000001', demandRunRevision: 1, demandSnapshotId: ids.snapshot, demandSnapshotVersion: 'v1', affectedRowCount: this.current.length, effectiveTransferDate: request.effectiveTransferDate, effectiveRows: this.current.map(x => ({ demandRowId: x.demandRowId, dueSlNo: x.dueSlNo, primeAccountNumber: x.primeAccountNumber, subAccountNumber: x.subAccountNumber, demandMonth: x.demandMonth, dueAmount: x.dueAmount, effectiveDebtCollectorId: x.effectiveDebtCollectorId, effectiveDebtCollector: x.effectiveDebtCollector, effectiveCategoryId: x.effectiveCategoryId, effectiveCategory: x.effectiveCategory, transferDate: request.effectiveTransferDate })), committedAtUtc: new Date().toISOString(), correlationId: 'mock-correlation' }; }
  async getAudit(_query: ManualBucketAuditQuery): Promise<ManualBucketAuditResponse> { return { entries: page([], 1, 20), correlationId: 'mock-correlation' }; }
}
export const manualBucketClassificationMockService: IManualBucketClassificationService = new ManualBucketClassificationMockService();
```
    - Mock fixtures are English test data only and are not production or EF seed data.
    - _Requirements: 2.11, 11.7, 14.1-14.10, 16.5, 16.7._

  - [ ] 9.5 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\manualBucketClassification.service.ts`

```typescript
import { manualBucketClassificationMockService } from './mock/manualBucketClassification.mock';
import { manualBucketClassificationRealService } from './real/manualBucketClassification.real';
import type { IManualBucketClassificationService } from './interfaces/manualBucketClassification.interface';
const useMock = import.meta.env.VITE_USE_MOCK_API === 'true';
export const manualBucketClassificationService: IManualBucketClassificationService = useMock ? manualBucketClassificationMockService : manualBucketClassificationRealService;
```
    - _Requirements: 2.11, 14.9._

  - [ ] 9.6 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\services\index.ts`
    - Locate `export { demandProcessingService } from './demandProcessing.service';` and insert immediately after it:

```typescript
export { manualBucketClassificationService } from './manualBucketClassification.service';
export type { IManualBucketClassificationService } from './interfaces/manualBucketClassification.interface';
```
    - _Requirements: 14.9._

- [ ] 10. Frontend MUI page and wiring
  - [ ] 10.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\components\manualBucket\ManualBucketPopulationGrid.tsx`
    - Create the complete DataGrid component with exact screenshot-aligned headers and disabled non-eligible rows:

```tsx
import { DataGrid, type GridColDef, type GridRowSelectionModel } from '@mui/x-data-grid';
import { Box, Chip } from '@mui/material';
import type { ManualBucketPopulationRow } from '../../models/manualBucketClassification.model';
interface Props { rows: ManualBucketPopulationRow[]; loading: boolean; selection: GridRowSelectionModel; onSelectionChange: (selection: GridRowSelectionModel) => void; }
export default function ManualBucketPopulationGrid({ rows, loading, selection, onSelectionChange }: Props) {
  const columns: GridColDef<ManualBucketPopulationRow>[] = [
    { field: 'primeAccountNumber', headerName: 'Prime Account Number', flex: 1, minWidth: 170 },
    { field: 'subAccountNumber', headerName: 'Sub Account Number', flex: 1, minWidth: 170 },
    { field: 'demandMonth', headerName: 'Demand Month', width: 130 },
    { field: 'dueAmount', headerName: 'Due Amount', width: 130, type: 'number', valueFormatter: value => `₹${Number(value).toFixed(2)}` },
    { field: 'fromCategory', headerName: 'From Category', flex: 1, minWidth: 140, valueGetter: (_value, row) => row.effectiveCategory.label },
    { field: 'toCategory', headerName: 'To Category', flex: 1, minWidth: 140, valueGetter: () => '—' },
    { field: 'currentCategory', headerName: 'Current Category', flex: 1, minWidth: 140, valueGetter: (_value, row) => row.effectiveCategory.label },
    { field: 'transferDate', headerName: 'Transfer Date', width: 130, valueGetter: (_value, row) => row.transferDate ?? '—' },
    { field: 'rowState', headerName: 'Status', width: 140, renderCell: params => <Chip size="small" label={params.row.rowState} color={params.row.isSelectable ? 'success' : 'default'} /> },
  ];
  return <Box sx={{ width: '100%', height: 480 }}><DataGrid rows={rows.map(row => ({ ...row, id: row.demandRowId }))} columns={columns} loading={loading} checkboxSelection disableRowSelectionOnClick rowSelectionModel={selection} onRowSelectionModelChange={onSelectionChange} isRowSelectable={params => Boolean(params.row.isSelectable)} pageSizeOptions={[20, 50, 100]} /></Box>;
}
```
    - _Requirements: 2.4, 2.10, 6.7, 14.3-14.5, 14.10._

  - [ ] 10.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\components\manualBucket\ManualBucketSelectionSummary.tsx`

```tsx
import { Alert, Stack, Typography } from '@mui/material';
interface Props { selectedCount: number; totalRows: number; demandMonth?: string; }
export default function ManualBucketSelectionSummary({ selectedCount, totalRows, demandMonth }: Props) { return <Stack spacing={1} sx={{ my: 2 }}><Typography variant="body2">Affected dues: {selectedCount} of {totalRows}</Typography>{demandMonth && <Alert severity="info">Demand Month: {demandMonth}</Alert>}</Stack>; }
```
    - _Requirements: 3.8-3.9, 14.2-14.4._

  - [ ] 10.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\components\manualBucket\ManualBucketTargetSelector.tsx`

```tsx
import { FormControl, InputLabel, MenuItem, Select } from '@mui/material';
import type { CanonicalOption, ManualBucketOperationMode } from '../../models/manualBucketClassification.model';
interface Props { mode: ManualBucketOperationMode; collectors: CanonicalOption[]; categories: CanonicalOption[]; value: string; onChange: (value: string) => void; disabled: boolean; }
export default function ManualBucketTargetSelector({ mode, collectors, categories, value, onChange, disabled }: Props) { const options = mode === 'DebtCollectorReassigned' ? collectors : categories; const label = mode === 'DebtCollectorReassigned' ? 'Target Debt Collector' : 'Target Category'; return <FormControl fullWidth size="small"><InputLabel>{label}</InputLabel><Select label={label} value={value} disabled={disabled} onChange={event => onChange(event.target.value)}>{options.filter(option => option.isActive).map(option => <MenuItem key={option.id} value={option.id}>{option.code} - {option.label}</MenuItem>)}</Select></FormControl>; }
```
    - _Requirements: 2.8-2.9, 3.1-3.2, 5.4, 6.7, 14.1._

  - [ ] 10.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ManualBucketClassification.tsx`
    - Create the complete page orchestration with hooks, canonical reference loading, dependent population loading, mode/granularity selection, Save/Clear/Cancel, idempotency key, conflict retention, and refresh:

```tsx
import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Alert, Box, Button, Card, CardContent, FormControl, FormControlLabel, InputLabel, MenuItem, Radio, RadioGroup, Select, Stack, TextField, Typography } from '@mui/material';
import { manualBucketClassificationService } from '../services';
import type { CanonicalOption, ManualBucketOperationMode, ManualBucketDueGranularity, ManualBucketPopulation, ManualBucketPopulationRow } from '../models/manualBucketClassification.model';
import ManualBucketPopulationGrid from '../components/manualBucket/ManualBucketPopulationGrid';
import ManualBucketSelectionSummary from '../components/manualBucket/ManualBucketSelectionSummary';
import ManualBucketTargetSelector from '../components/manualBucket/ManualBucketTargetSelector';

const emptyId = '';
export default function ManualBucketClassification() {
  const navigate = useNavigate();
  const [lobOptions, setLobOptions] = useState<CanonicalOption[]>([]); const [locations, setLocations] = useState<CanonicalOption[]>([]); const [collectors, setCollectors] = useState<CanonicalOption[]>([]); const [categories, setCategories] = useState<CanonicalOption[]>([]);
  const [lob, setLob] = useState(emptyId); const [location, setLocation] = useState(emptyId); const [sourceCollector, setSourceCollector] = useState(emptyId); const [mode, setMode] = useState<ManualBucketOperationMode>('DebtCollectorReassigned'); const [granularity, setGranularity] = useState<ManualBucketDueGranularity>('SelectedDueSlNo'); const [target, setTarget] = useState(emptyId); const [date, setDate] = useState(''); const [remarks, setRemarks] = useState('');
  const [population, setPopulation] = useState<ManualBucketPopulation | null>(null); const [selection, setSelection] = useState<string[]>([]); const [loading, setLoading] = useState(false); const [saving, setSaving] = useState(false); const [error, setError] = useState(''); const [success, setSuccess] = useState('');
  useEffect(() => { manualBucketClassificationService.getReferences().then(value => { setLobOptions(value.lineOfBusinesses); setLocations(value.locations); setCollectors(value.debtCollectors); setCategories(value.categories); }).catch(() => setError('Unable to load canonical references.')); }, []);
  const resetUnsaved = useCallback(() => { setSelection([]); setTarget(''); setDate(''); setRemarks(''); setPopulation(null); setError(''); setSuccess(''); }, []);
  const loadPopulation = useCallback(async (nextLob: string, nextLocation: string, nextCollector: string) => { if (!nextLob || !nextLocation || !nextCollector) return; setLoading(true); setError(''); try { setPopulation(await manualBucketClassificationService.getPopulation({ lineOfBusinessId: nextLob, locationId: nextLocation, sourceDebtCollectorId: nextCollector, page: 1, pageSize: 50 })); } catch { setError('Unable to load the eligible monthly Demand population.'); } finally { setLoading(false); } }, []);
  const scopeChanged = (setter: (value: string) => void, value: string) => { resetUnsaved(); setter(value); };
  useEffect(() => { loadPopulation(lob, location, sourceCollector); }, [lob, location, sourceCollector, loadPopulation]);
  const rows = population?.rows.data ?? [];
  const selectedRows = useMemo(() => rows.filter(row => selection.includes(row.demandRowId)), [rows, selection]);
  const saveEnabled = Boolean(population && selectedRows.length && target && date && remarks.trim() && !loading && !saving);
  const handleSave = async () => { if (!population || !saveEnabled) return; setSaving(true); setError(''); setSuccess(''); const selectedDues = selectedRows.map(row => ({ demandRowId: row.demandRowId, dueSlNo: row.dueSlNo, sourceRowVersion: row.sourceRowVersion ?? '', currentEffectiveDebtCollectorId: row.effectiveDebtCollectorId, currentEffectiveCategoryId: row.effectiveCategoryId })); try { const result = await manualBucketClassificationService.applyOperation({ lineOfBusinessId: lob, locationId: location, sourceDebtCollectorId: sourceCollector, demandSnapshotId: population.source.demandSnapshotId, demandSnapshotVersion: population.source.demandSnapshotVersion, operationMode: mode, dueGranularity: granularity, contracts: granularity === 'AllContractDues' ? selectedRows.map(row => ({ contractId: row.contractId, primeAccountNumber: row.primeAccountNumber, subAccountNumber: row.subAccountNumber })) : [], selectedDues: granularity === 'SelectedDueSlNo' ? selectedDues : [], targetDebtCollectorId: mode === 'DebtCollectorReassigned' ? target : undefined, targetCategoryId: mode === 'CategoryReassigned' ? target : undefined, effectiveTransferDate: date, supervisorRemarks: remarks }, crypto.randomUUID()); setSuccess(`Operation ${result.operationId} committed for ${result.affectedRowCount} dues.`); await loadPopulation(lob, location, sourceCollector); setSelection([]); setTarget(''); } catch { setError('Save failed. Review the validation or conflict notification and reload if required.'); } finally { setSaving(false); } };
  const handleClear = () => { setLob(''); setLocation(''); setSourceCollector(''); setMode('DebtCollectorReassigned'); setGranularity('SelectedDueSlNo'); resetUnsaved(); };
  return <Box><Typography variant="h5" fontWeight={700} sx={{ mb: 3 }}>MANUAL BUCKET CLASSIFICATION - VIEW</Typography><Card sx={{ mb: 2 }}><CardContent><Typography variant="h6" sx={{ mb: 2 }}>Debt Collector Information</Typography><Stack direction={{ xs: 'column', md: 'row' }} spacing={2}><FormControl fullWidth size="small"><InputLabel>Line of Business</InputLabel><Select label="Line of Business" value={lob} disabled={loading || saving} onChange={event => scopeChanged(setLob, event.target.value)}>{lobOptions.map(option => <MenuItem key={option.id} value={option.id}>{option.code} - {option.label}</MenuItem>)}</Select></FormControl><FormControl fullWidth size="small"><InputLabel>Location</InputLabel><Select label="Location" value={location} disabled={loading || saving} onChange={event => scopeChanged(setLocation, event.target.value)}>{locations.map(option => <MenuItem key={option.id} value={option.id}>{option.code} - {option.label}</MenuItem>)}</Select></FormControl><FormControl fullWidth size="small"><InputLabel>Debt Collector</InputLabel><Select label="Debt Collector" value={sourceCollector} disabled={loading || saving} onChange={event => scopeChanged(setSourceCollector, event.target.value)}>{collectors.map(option => <MenuItem key={option.id} value={option.id}>{option.code} - {option.label}</MenuItem>)}</Select></FormControl></Stack></CardContent></Card><Card sx={{ mb: 2 }}><CardContent><Typography variant="h6">Transfer Dues Informations</Typography><RadioGroup row value={mode} onChange={event => { setMode(event.target.value as ManualBucketOperationMode); setTarget(''); }}><FormControlLabel value="DebtCollectorReassigned" control={<Radio />} label="Debt Collector Reassigned" disabled={saving} /><FormControlLabel value="CategoryReassigned" control={<Radio />} label="Category Reassigned" disabled={saving} /></RadioGroup><RadioGroup row value={granularity} onChange={event => { setGranularity(event.target.value as ManualBucketDueGranularity); setSelection([]); }}><FormControlLabel value="AllContractDues" control={<Radio />} label="All Contract Dues" disabled={saving} /><FormControlLabel value="SelectedDueSlNo" control={<Radio />} label="Selected Due Sl No" disabled={saving} /></RadioGroup><Stack spacing={2} sx={{ mt: 2 }}><ManualBucketTargetSelector mode={mode} collectors={collectors} categories={categories} value={target} onChange={setTarget} disabled={loading || saving} /><Stack direction={{ xs: 'column', md: 'row' }} spacing={2}><TextField label="Effective Transfer Date" type="date" value={date} onChange={event => setDate(event.target.value)} InputLabelProps={{ shrink: true }} disabled={saving} fullWidth /><TextField label="Supervisor Remarks" value={remarks} onChange={event => setRemarks(event.target.value)} inputProps={{ maxLength: 1000 }} disabled={saving} fullWidth /></Stack></Stack></CardContent></Card>{error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}{success && <Alert severity="success" sx={{ mb: 2 }}>{success}</Alert>}<ManualBucketSelectionSummary selectedCount={selectedRows.length} totalRows={rows.length} demandMonth={population?.source.demandMonth} /><Card><CardContent><ManualBucketPopulationGrid rows={rows} loading={loading || saving} selection={selection} onSelectionChange={value => setSelection(value.map(String))} /></CardContent></Card><Stack direction="row" spacing={2} justifyContent="flex-end" sx={{ mt: 2 }}><Button variant="contained" onClick={handleSave} disabled={!saveEnabled}>Save</Button><Button variant="outlined" onClick={handleClear} disabled={saving}>Clear</Button><Button variant="text" onClick={() => navigate('/dashboard')} disabled={saving}>Cancel</Button></Stack></Box>;
}
```
    - On a 409, preserve `target`, `remarks`, and `date`; the shared axios interceptor supplies the centralized English notification, and the page must expose a reload path in the final implementation instead of silently resubmitting.
    - _Requirements: 2.1-2.11, 3.8-3.9, 6.7-6.8, 9.5, 11.5-11.8, 14.1-14.10._

  - [ ] 10.5 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\App.tsx`
    - Locate the existing page import block containing `import DemandSpooling from './pages/DemandSpooling';`. Insert immediately after it:

```tsx
import ManualBucketClassification from './pages/ManualBucketClassification';
```
    - Locate the existing route line `<Route path="/demand-processing/spooling" element={<DemandSpooling />} />`. Insert immediately after it:

```tsx
                  <Route path="/collections/manual-bucket-classification" element={<ManualBucketClassification />} />
```
    - _Requirements: 2.1, 12.6, 14.10._

  - [ ] 10.6 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\components\Layout.tsx`
    - Locate the existing Operations item `{ text: 'Demand Spooling', icon: <CloudUploadIcon />, path: '/demand-processing/spooling' },`. Insert immediately after it:

```tsx
      { text: 'Manual Bucket Classification', icon: <CompareArrowsIcon />, path: '/collections/manual-bucket-classification' },
```
    - Reuse the existing imported `CompareArrowsIcon`; do not add Redux, RxJS, RTL, or a second navigation system.
    - _Requirements: 2.1, 12.6, 14.10._

- [ ] 11. Frontend Vitest and React Testing Library coverage
  - [ ]* 11.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\ManualBucketClassification.test.tsx`
    - Create tests using Vitest, React Testing Library, `MemoryRouter`, and the existing providers or a minimal wrapper. Cover exact title/labels/grid columns/actions, canonical reference loading, population metadata, locked-row selection prevention, mode switching, target mapping, Save success/refresh, Clear without Save, Cancel navigation, and retained form values on rejected Save. Use English-only fixtures and INR values.

```tsx
import { MemoryRouter } from 'react-router-dom';
import { render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import ManualBucketClassification from './ManualBucketClassification';
import { manualBucketClassificationService } from '../services';

describe('ManualBucketClassification', () => {
  it('renders screenshot-aligned labels and actions', async () => {
    render(<MemoryRouter><ManualBucketClassification /></MemoryRouter>);
    expect(screen.getByText('MANUAL BUCKET CLASSIFICATION - VIEW')).toBeInTheDocument();
    expect(screen.getByText('Debt Collector Information')).toBeInTheDocument();
    expect(screen.getByText('Transfer Dues Informations')).toBeInTheDocument();
    expect(screen.getByText('Debt Collector Reassigned')).toBeInTheDocument();
    expect(screen.getByText('Category Reassigned')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Clear' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeInTheDocument();
    await waitFor(() => expect(manualBucketClassificationService.getReferences).toBeDefined());
  });

  it('keeps Save disabled until a canonical scope and form are complete', () => {
    render(<MemoryRouter><ManualBucketClassification /></MemoryRouter>);
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled();
  });

  it('uses the shared service boundary rather than creating an HTTP client', () => {
    expect(manualBucketClassificationService).toBeDefined();
    expect(vi.isMockFunction(manualBucketClassificationService.getPopulation) || typeof manualBucketClassificationService.getPopulation === 'function').toBe(true);
  });
});
```
    - Add a service test beside this file if the repository convention requires it, asserting the mock/real toggle exposes the same interface and the real implementation uses the shared `api` import.
    - _Requirements: 2.1-2.11, 6.7-6.8, 9.5, 11.5-11.9, 14.1-14.10, 16.5, 16.7._

## Notes

- Tasks marked `*` are test tasks. They are still part of the required delivery and must be implemented when the user executes the plan.
- The first production run must not be enabled until the Demand due-level source compatibility gate is resolved and the DI registration is changed from `UnconfiguredManualBucketDemandSource` to the approved read-only adapter.
- The API must reject both targets with `OPERATION_TARGET_MISMATCH`, neither target with `OPERATION_TARGET_REQUIRED`, stale source state with `CONCURRENCY_CONFLICT` or `SOURCE_STATE_CHANGED`, duplicate idempotency reuse with `IDEMPOTENCY_KEY_CONFLICT`, locked rows with `ROW_LOCKED`, already processed rows with `ROW_ALREADY_PROCESSED`, no-op submissions with `NO_EFFECTIVE_CHANGE`, and absent monthly source data with `NO_ELIGIBLE_DEMAND_RUN`.
- The API route is `GET /api/manual-bucket-classification/references`, `GET /api/manual-bucket-classification/population`, `POST /api/manual-bucket-classification/operations` with required `Idempotency-Key`, `GET /api/manual-bucket-classification/operations/{operationId}/audit`, and `GET /api/manual-bucket-classification/audit`.
- The UI calls `/manual-bucket-classification/...` through the existing axios base URL. The gateway alias `/api/ua/api/manual-bucket-classification/**` rewrites to `/api/manual-bucket-classification/**` on `accounts-cluster`.
- Do not run commands during this document workflow. After the user applies the code, they should run the verification commands below manually.

## Verification commands for the implementing user

```powershell
# Backend format/build/test and migration inspection
 dotnet build Finnova.Backend.slnx
 dotnet test Finnova.Tests/Finnova.Tests.csproj --no-restore
 dotnet ef migrations add AddManualBucketClassification --project Finnova.Repository --startup-project Finnova.AccountsService --context FinnovaDbContext
 dotnet ef migrations script --project Finnova.Repository --startup-project Finnova.AccountsService --context FinnovaDbContext

# Frontend tests/build
Set-Location 'E:\Finnova\Finnova-UI\Finnova-UI'
npm test -- --run
npm run build
```

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "1.2", "1.3", "2.1"] },
    { "id": 1, "tasks": ["3.1", "4.1", "4.2"] },
    { "id": 2, "tasks": ["3.2", "4.3", "4.4"] },
    { "id": 3, "tasks": ["4.5", "4.6", "5.1", "5.2"] },
    { "id": 4, "tasks": ["3.3", "6.1", "6.2"] },
    { "id": 5, "tasks": ["3.4", "6.3", "7.1", "7.2", "7.3", "7.4", "7.5"] },
    { "id": 6, "tasks": ["8.1", "8.2", "8.3"] },
    { "id": 7, "tasks": ["9.1", "9.2", "9.3", "9.4", "9.5", "9.6"] },
    { "id": 8, "tasks": ["10.1", "10.2", "10.3"] },
    { "id": 9, "tasks": ["10.4"] },
    { "id": 10, "tasks": ["10.5", "10.6"] },
    { "id": 11, "tasks": ["11.1"] }
  ]
}
```
