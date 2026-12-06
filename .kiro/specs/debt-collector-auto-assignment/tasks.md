# Implementation Plan: Debt Collector Auto-Assignment

## Overview

Copy/paste plan. Backend root: `e:\Finnova\Finnova-API`. Frontend root: `E:\Finnova\Finnova-UI\Finnova-UI`. Apply tasks in order. `CREATE` blocks are full files. `MODIFY` blocks give an exact snippet and an anchor. Paths below use `/`; keep your OS separators.

**Apply first:** the `aging-bucket-parameter-master` spec (this plan uses `IAgingBucketRepository`, `AgingBucketSnapshot`, `ValueSeverity`, `ProgramAccessCatalog` additions, and the `validationAgingCode` middleware variable from it).

After backend task 9, run:

```
dotnet ef migrations add AddDebtCollectorAutoAssignment --project Finnova.Repository --startup-project Finnova.SystemAdminService
dotnet ef database update --project Finnova.Repository --startup-project Finnova.SystemAdminService
```

Before you start, confirm these two names in your tree (this plan assumes them):

- `FinnovaDbContext.Entities` is the `DbSet<EntityMaster>` (seen in the repo today).
- `ILineOfBusinessReferencePort` and `IBranchReferencePort` live in `Finnova.Repository.Interfaces` (seen in the repo today).

> **Implementation status (2026-12-06):** UI implemented in Finnova-UI on branch `feature/FINNOVA-29-debt-collection` (repo naming: `*.model.ts`, `interfaces/*.interface.ts`, `mock/*.mock.ts`, `real/*.real.ts`). API implemented on branch `feature/FINNOVA-29-debt-collection` together with `debt-collector-master`, `debt-collector-auto-assignment` and `debt-collector-dues-reassignment`, with one EF migration `AddDebtCollectionFeatures` (idempotent SQL in `docs/DebtCollection/AddDebtCollectionFeatures.sql`). Where the code in the repository differs from a block below, **the repository is authoritative**. Fixes made while implementing: engine and run read aging buckets through `AgingBucketResolver` (per-scope buckets); guard and references read day slab codes from every Current scope; rule unique index without NULL filter (EF otherwise filters NULL rows out and duplicates with blank criteria would pass); task 14 Region applied; integration tests in `Finnova.Tests/Integration/DebtCollectionApiTests.cs`.

## Tasks

- [ ] 1. Backend domain: enums, reason codes, entities
  - [ ] 1.1 CREATE `Finnova.Models/Domain/Enums/DebtCollectionEnums.cs`
    ```csharp
    namespace Finnova.Models.Domain.Enums;

    public enum AssignmentStatus { Active = 0, Superseded = 1, Released = 2 }

    public enum AssignmentSource { Auto = 0, Manual = 1 }

    public enum AssignmentAction
    {
        Assigned = 0,
        Reassigned = 1,
        Unchanged = 2,
        Released = 3,
        Unassigned = 4,
        ManualReassigned = 5   // written by FINNOVA-69
    }

    public enum AssignmentRunStatus { Running = 0, Completed = 1, CompletedWithExceptions = 2, Failed = 3 }

    public enum AssignmentRunTrigger { Manual = 0, Scheduler = 1 }

    public enum AllocationRuleAuditAction { Create = 0, Update = 1, Activate = 2, Deactivate = 3 }
    ```
  - [ ] 1.2 CREATE `Finnova.Models/Domain/ValueObjects/AssignmentReasonCodes.cs`
    ```csharp
    namespace Finnova.Models.Domain.ValueObjects;

    public static class AssignmentReasonCodes
    {
        public const string RuleMatch = "RULE_MATCH";
        public const string Sticky = "STICKY";
        public const string SameCollector = "SAME_COLLECTOR";
        public const string ManualLock = "MANUAL_LOCK";
        public const string BucketChanged = "BUCKET_CHANGED";
        public const string CollectorNotInPool = "COLLECTOR_NOT_IN_POOL";
        public const string CollectorInactive = "COLLECTOR_INACTIVE";
        public const string NoMatchingRule = "NO_MATCHING_RULE";
        public const string CapacityExhausted = "CAPACITY_EXHAUSTED";
        public const string NotClassifiable = "NOT_CLASSIFIABLE";
        public const string NoLongerOverdue = "NO_LONGER_OVERDUE";
    }
    ```
  - [ ] 1.3 CREATE `Finnova.Models/Domain/Entities/DebtCollectionEntities.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Domain.Entities;

    /// <summary>Maps criteria (day slab, optional severity, LOB, branch) to one Debt Collector.</summary>
    public class DebtCollectorAllocationRule
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Code { get; set; } = string.Empty;              // max 30, unique, trimmed
        public Guid DebtCollectorId { get; set; }                     // EntityMaster.Id (type DebtCollector)
        public string DaySlabCode { get; set; } = string.Empty;       // max 20, from the Aging Bucket configuration
        public ValueSeverity? Severity { get; set; }
        public Guid? LineOfBusinessId { get; set; }
        public Guid? BranchId { get; set; }
        public int Priority { get; set; } = 100;                      // lower wins ties
        public int? MaxActiveAccounts { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
        public string CreatedBy { get; set; } = string.Empty;
        public string UpdatedBy { get; set; } = string.Empty;
    }

    public class DebtCollectorRuleAuditEntry
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid RuleId { get; set; }
        public AllocationRuleAuditAction Action { get; set; }
        public string? OldValues { get; set; }                        // JSON, max 2000
        public string? NewValues { get; set; }                        // JSON, max 2000
        public string Summary { get; set; } = string.Empty;           // max 300
        public string ChangedBy { get; set; } = string.Empty;         // max 100
        public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Account to Debt Collector link. At most one Active row per account.</summary>
    public class DebtCollectorAssignment
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid AccountId { get; set; }
        public Guid CustomerId { get; set; }
        public Guid BranchId { get; set; }
        public Guid LineOfBusinessId { get; set; }
        public Guid DebtCollectorId { get; set; }
        public string DaySlabCode { get; set; } = string.Empty;
        public ValueSeverity Severity { get; set; }
        public int OverdueDays { get; set; }
        public decimal OverdueAmount { get; set; }
        public int DemandPeriodYear { get; set; }
        public int DemandPeriodMonth { get; set; }
        public AssignmentStatus Status { get; set; } = AssignmentStatus.Active;
        public AssignmentSource Source { get; set; } = AssignmentSource.Auto;
        public Guid? RuleId { get; set; }
        public Guid? AssignmentRunId { get; set; }
        public int BucketConfigVersion { get; set; }
        public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime? ReleasedAtUtc { get; set; }
        public string AssignedBy { get; set; } = string.Empty;
    }

    /// <summary>Append-only log of every assignment change (shared with FINNOVA-69).</summary>
    public class DebtCollectorAssignmentHistory
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid? AssignmentId { get; set; }
        public Guid AccountId { get; set; }
        public Guid? PreviousDebtCollectorId { get; set; }
        public Guid? NewDebtCollectorId { get; set; }
        public AssignmentAction Action { get; set; }
        public AssignmentSource Source { get; set; } = AssignmentSource.Auto;
        public string ReasonCode { get; set; } = string.Empty;       // max 40
        public string? Remarks { get; set; }                          // max 500
        public Guid? RunId { get; set; }
        public string ActorId { get; set; } = string.Empty;           // max 100
        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
        public string? DaySlabCode { get; set; }
        public int? OverdueDays { get; set; }
    }

    public class DebtCollectorAssignmentRun
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string IdempotencyKey { get; set; } = string.Empty;    // max 200, unique
        public AssignmentRunTrigger Trigger { get; set; }
        public AssignmentRunStatus Status { get; set; } = AssignmentRunStatus.Running;
        public Guid LineOfBusinessId { get; set; }
        public Guid? BranchId { get; set; }
        public int PeriodYear { get; set; }
        public int PeriodMonth { get; set; }
        public DateOnly AsOfDate { get; set; }                        // business date overdue days were counted to
        public string DemandSourceKey { get; set; } = string.Empty;   // max 64
        public int BucketConfigVersion { get; set; }
        public int Evaluated { get; set; }
        public int Assigned { get; set; }
        public int Reassigned { get; set; }
        public int Unchanged { get; set; }
        public int Released { get; set; }
        public int Unassigned { get; set; }
        public string ActorId { get; set; } = string.Empty;
        public string CorrelationId { get; set; } = string.Empty;
        public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime? CompletedAtUtc { get; set; }
        public string? FailureReason { get; set; }                    // max 300
    }
    ```

- [ ] 2. Backend pure helper: overdue age
  - [ ] 2.1 CREATE `Finnova.Models/Domain/ValueObjects/OverdueAgeCalculator.cs`
    ```csharp
    namespace Finnova.Models.Domain.ValueObjects;

    /// <summary>
    /// Pure overdue-days rule (Assumption A2): days from the Demand Run Date of the oldest period in the
    /// account's unbroken chain of monthly periods with arrears, up to the as-of date. The Days Past Due
    /// report must call this same function so both always agree.
    /// </summary>
    public static class OverdueAgeCalculator
    {
        public const int LookBackPeriods = 36;

        public static int PeriodIndex(int year, int month) => year * 12 + (month - 1);

        /// <param name="currentPeriodIndex">Index of the period being assigned (the account has arrears in it).</param>
        /// <param name="currentRunDate">Demand Run Date (business date) of the current period.</param>
        /// <param name="earlierArrearsRunDates">Earlier periods with arrears: period index to Demand Run Date.</param>
        /// <param name="asOf">Business date the days are counted to.</param>
        public static int ComputeDays(
            int currentPeriodIndex, DateOnly currentRunDate,
            IReadOnlyDictionary<int, DateOnly> earlierArrearsRunDates, DateOnly asOf)
        {
            var start = currentPeriodIndex;
            var startDate = currentRunDate;
            while (currentPeriodIndex - (start - 1) <= LookBackPeriods
                   && earlierArrearsRunDates.TryGetValue(start - 1, out var earlier))
            {
                start--;
                startDate = earlier;
            }
            return Math.Max(0, asOf.DayNumber - startDate.DayNumber);
        }
    }
    ```

- [ ] 3. Backend domain: exceptions
  - [ ] 3.1 CREATE `Finnova.Models/Domain/Exceptions/DebtCollectionExceptions.cs`
    ```csharp
    namespace Finnova.Models.Domain.Exceptions;

    /// <summary>Maps to ERR-DCA-400.</summary>
    public class DebtCollectionValidationException(string message) : Exception(message);

    /// <summary>Maps to ERR-DCA-404.</summary>
    public class DebtCollectionNotFoundException(string message) : Exception(message);

    /// <summary>Maps to ERR-DCA-409.</summary>
    public class DebtCollectionConflictException(string message) : Exception(message);
    ```

- [ ] 4. Backend contracts
  - [ ] 4.1 CREATE `Finnova.Models/Contracts/DebtCollection/DebtCollectionContracts.cs`
    ```csharp
    using System.Security.Cryptography;
    using System.Text;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Contracts.DebtCollection;

    // ---- Source records (shared by the repository and the engine) ----

    /// <summary>The completed Demand run revisions of one LOB and period.</summary>
    public sealed record DemandPeriodRef(
        Guid LineOfBusinessId, int Year, int Month, bool IsFullyCompleted, IReadOnlyList<Guid> RevisionIds,
        DateOnly RunDate)   // Demand Run Date: business date (Asia/Kolkata) the monthly Demand run was requested
    {
        public string SourceKey => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Join("|", RevisionIds.OrderBy(x => x)))))[..16];

        /// <summary>One assignment run per LOB, period, and set of Demand revisions.</summary>
        public string IdempotencyKey => $"demand:{LineOfBusinessId:N}:{Year:D4}{Month:D2}:{SourceKey}";
    }

    public sealed record OverdueAccount(
        Guid AccountId, Guid CustomerId, Guid BranchId, Guid LineOfBusinessId,
        int OverdueDays, decimal OverdueAmount, int PeriodYear, int PeriodMonth);

    // ---- Rules ----

    public sealed record CreateAllocationRuleRequest(
        string Code, Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
        Guid? LineOfBusinessId, Guid? BranchId, int? Priority, int? MaxActiveAccounts, bool? IsActive);

    public sealed record UpdateAllocationRuleRequest(
        Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
        Guid? LineOfBusinessId, Guid? BranchId, int Priority, int? MaxActiveAccounts, bool IsActive);

    public sealed record AllocationRuleResponse(
        Guid Id, string Code, Guid DebtCollectorId, string DebtCollectorCode, string DebtCollectorName,
        string DaySlabCode, ValueSeverity? Severity, Guid? LineOfBusinessId, Guid? BranchId,
        int Priority, int? MaxActiveAccounts, bool IsActive, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

    public sealed record AllocationRuleAuditResponse(
        Guid Id, Guid RuleId, string Action, string? OldValues, string? NewValues,
        string Summary, string ChangedBy, DateTime ChangedAtUtc);

    // ---- Runs ----

    public sealed record StartAssignmentRunRequest(
        Guid LineOfBusinessId, int? PeriodYear, int? PeriodMonth, Guid? BranchId, bool DryRun);

    public sealed record AssignmentRunResponse(
        Guid Id, string IdempotencyKey, string Trigger, string Status, bool IsDryRun,
        Guid LineOfBusinessId, Guid? BranchId, int PeriodYear, int PeriodMonth, DateOnly AsOfDate, string DemandSourceKey,
        int BucketConfigVersion, int Evaluated, int Assigned, int Reassigned, int Unchanged,
        int Released, int Unassigned, string ActorId, string CorrelationId,
        DateTime StartedAtUtc, DateTime? CompletedAtUtc, string? FailureReason);

    public sealed record AssignmentDecisionResponse(
        Guid AccountId, string Action, Guid? DebtCollectorId, string? DebtCollectorCode, string? RuleCode,
        string? DaySlabCode, ValueSeverity? Severity, string ReasonCode, int OverdueDays, decimal OverdueAmount);

    public sealed record AssignmentRunResultResponse(AssignmentRunResponse Run, List<AssignmentDecisionResponse> Decisions);

    public sealed record AssignmentRunDetailResponse(AssignmentRunResponse Run, List<AssignmentHistoryResponse> Exceptions);

    // ---- Assignments ----

    public sealed record AssignmentResponse(
        Guid Id, Guid AccountId, Guid CustomerId, Guid BranchId, Guid LineOfBusinessId,
        Guid DebtCollectorId, string DebtCollectorCode, string DebtCollectorName,
        string DaySlabCode, ValueSeverity Severity, int OverdueDays, decimal OverdueAmount,
        int DemandPeriodYear, int DemandPeriodMonth, string Status, string Source,
        DateTime AssignedAtUtc, DateTime? ReleasedAtUtc);

    public sealed record AssignmentHistoryResponse(
        Guid Id, Guid AccountId, Guid? PreviousDebtCollectorId, string? PreviousDebtCollectorCode,
        Guid? NewDebtCollectorId, string? NewDebtCollectorCode, string Action, string Source,
        string ReasonCode, string? Remarks, Guid? RunId, string ActorId, DateTime OccurredAtUtc,
        string? DaySlabCode, int? OverdueDays);

    // ---- References for the UI ----

    public sealed record CollectorOption(Guid Id, string Code, string Name);
    public sealed record ReferenceOption(Guid Id, string Code, string Label);
    public sealed record DebtCollectionReferencesResponse(
        List<CollectorOption> Collectors, List<string> DaySlabCodes,
        List<ReferenceOption> LinesOfBusiness, List<ReferenceOption> Branches, List<string> Severities);
    ```

- [ ] 5. Backend EF configuration, DbContext, program seeds
  - [ ] 5.1 CREATE `Finnova.Repository/Configuration/DebtCollectionConfigurations.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    namespace Finnova.Repository.Configuration;

    public class DebtCollectorAllocationRuleConfiguration : IEntityTypeConfiguration<DebtCollectorAllocationRule>
    {
        public void Configure(EntityTypeBuilder<DebtCollectorAllocationRule> b)
        {
            b.ToTable("debt_collector_allocation_rules");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).IsRequired().HasMaxLength(30);
            b.Property(x => x.DaySlabCode).IsRequired().HasMaxLength(20);
            b.Property(x => x.CreatedBy).IsRequired().HasMaxLength(100);
            b.Property(x => x.UpdatedBy).IsRequired().HasMaxLength(100);
            b.HasIndex(x => x.Code).IsUnique();
            // Same collector + same criteria is a duplicate. SQL Server treats NULLs as equal in a unique index.
            b.HasIndex(x => new { x.DebtCollectorId, x.DaySlabCode, x.Severity, x.LineOfBusinessId, x.BranchId }).IsUnique();
            b.HasIndex(x => new { x.DaySlabCode, x.IsActive });
        }
    }

    public class DebtCollectorRuleAuditEntryConfiguration : IEntityTypeConfiguration<DebtCollectorRuleAuditEntry>
    {
        public void Configure(EntityTypeBuilder<DebtCollectorRuleAuditEntry> b)
        {
            b.ToTable("debt_collector_rule_audit");
            b.HasKey(x => x.Id);
            b.Property(x => x.OldValues).HasMaxLength(2000);
            b.Property(x => x.NewValues).HasMaxLength(2000);
            b.Property(x => x.Summary).IsRequired().HasMaxLength(300);
            b.Property(x => x.ChangedBy).IsRequired().HasMaxLength(100);
            b.HasIndex(x => new { x.RuleId, x.ChangedAtUtc });
        }
    }

    public class DebtCollectorAssignmentConfiguration : IEntityTypeConfiguration<DebtCollectorAssignment>
    {
        public void Configure(EntityTypeBuilder<DebtCollectorAssignment> b)
        {
            b.ToTable("debt_collector_assignments");
            b.HasKey(x => x.Id);
            b.Property(x => x.DaySlabCode).IsRequired().HasMaxLength(20);
            b.Property(x => x.OverdueAmount).HasColumnType("decimal(19,2)");
            b.Property(x => x.AssignedBy).IsRequired().HasMaxLength(100);
            // At most one Active assignment per account (Status 0 = Active).
            b.HasIndex(x => x.AccountId).IsUnique().HasFilter("[Status] = 0");
            b.HasIndex(x => new { x.DebtCollectorId, x.Status });
            b.HasIndex(x => new { x.LineOfBusinessId, x.BranchId, x.Status });
        }
    }

    public class DebtCollectorAssignmentHistoryConfiguration : IEntityTypeConfiguration<DebtCollectorAssignmentHistory>
    {
        public void Configure(EntityTypeBuilder<DebtCollectorAssignmentHistory> b)
        {
            b.ToTable("debt_collector_assignment_history");
            b.HasKey(x => x.Id);
            b.Property(x => x.ReasonCode).IsRequired().HasMaxLength(40);
            b.Property(x => x.Remarks).HasMaxLength(500);
            b.Property(x => x.ActorId).IsRequired().HasMaxLength(100);
            b.Property(x => x.DaySlabCode).HasMaxLength(20);
            b.HasIndex(x => new { x.AccountId, x.OccurredAtUtc });
            b.HasIndex(x => new { x.RunId, x.Action });
        }
    }

    public class DebtCollectorAssignmentRunConfiguration : IEntityTypeConfiguration<DebtCollectorAssignmentRun>
    {
        public void Configure(EntityTypeBuilder<DebtCollectorAssignmentRun> b)
        {
            b.ToTable("debt_collector_assignment_runs");
            b.HasKey(x => x.Id);
            b.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(200);
            b.Property(x => x.DemandSourceKey).IsRequired().HasMaxLength(64);
            b.Property(x => x.ActorId).IsRequired().HasMaxLength(100);
            b.Property(x => x.CorrelationId).IsRequired().HasMaxLength(100);
            b.Property(x => x.FailureReason).HasMaxLength(300);
            b.HasIndex(x => x.IdempotencyKey).IsUnique();
            b.HasIndex(x => new { x.LineOfBusinessId, x.StartedAtUtc });
        }
    }
    ```
  - [ ] 5.2 MODIFY `Finnova.Repository/Context/FinnovaDbContext.cs`. Insert after the `AgingValueSlabs` DbSet (or after `CourtAuditEntries` if the aging spec was not applied):
    ```csharp
    public DbSet<DebtCollectorAllocationRule> DebtCollectorAllocationRules => Set<DebtCollectorAllocationRule>();
    public DbSet<DebtCollectorRuleAuditEntry> DebtCollectorRuleAuditEntries => Set<DebtCollectorRuleAuditEntry>();
    public DbSet<DebtCollectorAssignment> DebtCollectorAssignments => Set<DebtCollectorAssignment>();
    public DbSet<DebtCollectorAssignmentHistory> DebtCollectorAssignmentHistory => Set<DebtCollectorAssignmentHistory>();
    public DbSet<DebtCollectorAssignmentRun> DebtCollectorAssignmentRuns => Set<DebtCollectorAssignmentRun>();
    ```
  - [ ] 5.3 MODIFY `Finnova.Repository/Configuration/ScreenProgramConfiguration.cs`. Replace the last seed line (the one that ends the `HasData(...)` list, `Seed(26, "AgingBucketMaster", ...));` if the aging spec was applied) with these lines. Use the next free numbers if 27 and 28 are taken:
    ```csharp
            Seed(26, "AgingBucketMaster", "Aging Bucket Master", seeded, "Collections"),
            Seed(27, "DebtCollectorAllocationRule", "Debt Collector Allocation Rules", seeded, "Collections"),
            Seed(28, "DebtCollectorAssignment", "Debt Collector Assignments", seeded, "Collections"));
    ```

- [ ] 6. Backend repositories and DI
  - [ ] 6.1 CREATE `Finnova.Repository/Interfaces/IDebtCollectionRepository.cs`
    ```csharp
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Repository.Interfaces;

    public sealed record AllocationRuleFilter(
        Guid? DebtCollectorId, string? DaySlabCode, Guid? BranchId, Guid? LineOfBusinessId, bool? IsActive);

    public sealed record AssignmentFilter(
        Guid? DebtCollectorId, Guid? BranchId, Guid? LineOfBusinessId, string? DaySlabCode,
        AssignmentStatus Status, AssignmentSource? Source, Guid? AccountId);

    public interface IDebtCollectionTransaction : IAsyncDisposable
    {
        Task CommitAsync(CancellationToken ct);
    }

    /// <summary>Reads overdue accounts of completed Demand runs (read only).</summary>
    public interface IOverdueAccountSource
    {
        Task<DemandPeriodRef?> GetLatestCompletedAsync(Guid lineOfBusinessId, CancellationToken ct);
        Task<DemandPeriodRef?> FindCompletedAsync(Guid lineOfBusinessId, int year, int month, CancellationToken ct);
        /// <summary>The latest completed period of every LOB that has one.</summary>
        Task<IReadOnlyList<DemandPeriodRef>> ListLatestCompletedPerLobAsync(CancellationToken ct);
        Task<IReadOnlyList<OverdueAccount>> ReadAsync(DemandPeriodRef period, Guid? branchId, DateOnly asOf, CancellationToken ct);
    }

    public interface IDebtCollectionRepository
    {
        // collectors (Entity Master, type DebtCollector)
        Task<EntityMaster?> GetCollectorAsync(Guid id, CancellationToken ct);
        Task<List<EntityMaster>> GetActiveCollectorsAsync(CancellationToken ct);
        Task<Dictionary<Guid, EntityMaster>> GetCollectorsByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct);

        // rules
        Task<DebtCollectorAllocationRule?> GetRuleAsync(Guid id, CancellationToken ct);   // tracked
        Task<bool> RuleCodeExistsAsync(string code, Guid? excludeId, CancellationToken ct);
        Task<bool> RuleCriteriaExistsAsync(Guid collectorId, string daySlabCode, ValueSeverity? severity,
            Guid? lineOfBusinessId, Guid? branchId, Guid? excludeId, CancellationToken ct);
        Task AddRuleAsync(DebtCollectorAllocationRule rule, CancellationToken ct);
        Task AddRuleAuditAsync(DebtCollectorRuleAuditEntry entry, CancellationToken ct);
        Task<(List<DebtCollectorAllocationRule> Items, int Total)> SearchRulesAsync(
            AllocationRuleFilter filter, int page, int pageSize, CancellationToken ct);
        Task<List<DebtCollectorAllocationRule>> GetActiveRulesAsync(CancellationToken ct);
        Task<List<DebtCollectorRuleAuditEntry>> GetRuleAuditAsync(Guid ruleId, CancellationToken ct);

        // assignments
        Task<List<DebtCollectorAssignment>> GetActiveAssignmentsAsync(Guid lineOfBusinessId, Guid? branchId, CancellationToken ct); // tracked
        Task<Dictionary<Guid, int>> GetActiveLoadByCollectorAsync(CancellationToken ct);
        Task<(List<DebtCollectorAssignment> Items, int Total)> SearchAssignmentsAsync(
            AssignmentFilter filter, int page, int pageSize, CancellationToken ct);
        Task<List<DebtCollectorAssignmentHistory>> GetHistoryAsync(Guid accountId, CancellationToken ct);
        Task<List<DebtCollectorAssignmentHistory>> GetRunExceptionsAsync(Guid runId, CancellationToken ct);
        void AddAssignment(DebtCollectorAssignment assignment);
        void AddHistory(DebtCollectorAssignmentHistory history);

        // runs
        Task<DebtCollectorAssignmentRun?> GetRunByKeyAsync(string idempotencyKey, CancellationToken ct);   // tracked
        Task<DebtCollectorAssignmentRun?> GetRunAsync(Guid id, CancellationToken ct);
        Task<(List<DebtCollectorAssignmentRun> Items, int Total)> SearchRunsAsync(
            Guid? lineOfBusinessId, int page, int pageSize, CancellationToken ct);
        /// <summary>Inserts the run and saves. Returns false when the idempotency key already exists.</summary>
        Task<bool> TryAddRunAsync(DebtCollectorAssignmentRun run, CancellationToken ct);
        Task MarkRunFailedAsync(Guid runId, string reason, CancellationToken ct);

        Task SaveChangesAsync(CancellationToken ct);
        Task<IDebtCollectionTransaction> BeginTransactionAsync(CancellationToken ct);
    }
    ```
  - [ ] 6.2 CREATE `Finnova.Repository/Repositories/DebtCollectionRepository.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Storage;

    namespace Finnova.Repository.Repositories;

    public class DebtCollectionRepository(FinnovaDbContext db) : IDebtCollectionRepository
    {
        // ---- collectors ----
        public Task<EntityMaster?> GetCollectorAsync(Guid id, CancellationToken ct) =>
            db.Entities.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.EntityType == EntityType.DebtCollector, ct);

        public Task<List<EntityMaster>> GetActiveCollectorsAsync(CancellationToken ct) =>
            db.Entities.AsNoTracking()
                .Where(x => x.EntityType == EntityType.DebtCollector && x.IsActive)
                .OrderBy(x => x.Name).ThenBy(x => x.Code).ToListAsync(ct);

        public async Task<Dictionary<Guid, EntityMaster>> GetCollectorsByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct)
        {
            var list = ids.Distinct().ToList();
            if (list.Count == 0) return new();
            return await db.Entities.AsNoTracking().Where(x => list.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        }

        // ---- rules ----
        public Task<DebtCollectorAllocationRule?> GetRuleAsync(Guid id, CancellationToken ct) =>
            db.DebtCollectorAllocationRules.FirstOrDefaultAsync(x => x.Id == id, ct);

        public Task<bool> RuleCodeExistsAsync(string code, Guid? excludeId, CancellationToken ct)
        {
            var c = code.Trim();
            return db.DebtCollectorAllocationRules.AsNoTracking()
                .AnyAsync(x => x.Code == c && (excludeId == null || x.Id != excludeId), ct);
        }

        public Task<bool> RuleCriteriaExistsAsync(Guid collectorId, string daySlabCode, ValueSeverity? severity,
            Guid? lineOfBusinessId, Guid? branchId, Guid? excludeId, CancellationToken ct) =>
            db.DebtCollectorAllocationRules.AsNoTracking().AnyAsync(x =>
                x.DebtCollectorId == collectorId && x.DaySlabCode == daySlabCode && x.Severity == severity
                && x.LineOfBusinessId == lineOfBusinessId && x.BranchId == branchId
                && (excludeId == null || x.Id != excludeId), ct);

        public async Task AddRuleAsync(DebtCollectorAllocationRule rule, CancellationToken ct)
        {
            db.DebtCollectorAllocationRules.Add(rule);
            await db.SaveChangesAsync(ct);
        }

        public async Task AddRuleAuditAsync(DebtCollectorRuleAuditEntry entry, CancellationToken ct)
        {
            db.DebtCollectorRuleAuditEntries.Add(entry);
            await db.SaveChangesAsync(ct);
        }

        public async Task<(List<DebtCollectorAllocationRule> Items, int Total)> SearchRulesAsync(
            AllocationRuleFilter f, int page, int pageSize, CancellationToken ct)
        {
            var q = db.DebtCollectorAllocationRules.AsNoTracking().AsQueryable();
            if (f.DebtCollectorId is { } c) q = q.Where(x => x.DebtCollectorId == c);
            if (!string.IsNullOrWhiteSpace(f.DaySlabCode)) { var s = f.DaySlabCode.Trim(); q = q.Where(x => x.DaySlabCode == s); }
            if (f.BranchId is { } b) q = q.Where(x => x.BranchId == b);
            if (f.LineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
            if (f.IsActive is { } a) q = q.Where(x => x.IsActive == a);

            var total = await q.CountAsync(ct);
            var items = await q.OrderBy(x => x.DaySlabCode).ThenBy(x => x.Priority).ThenBy(x => x.Code)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return (items, total);
        }

        public Task<List<DebtCollectorAllocationRule>> GetActiveRulesAsync(CancellationToken ct) =>
            db.DebtCollectorAllocationRules.AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);

        public Task<List<DebtCollectorRuleAuditEntry>> GetRuleAuditAsync(Guid ruleId, CancellationToken ct) =>
            db.DebtCollectorRuleAuditEntries.AsNoTracking().Where(x => x.RuleId == ruleId)
                .OrderByDescending(x => x.ChangedAtUtc).ToListAsync(ct);

        // ---- assignments ----
        public Task<List<DebtCollectorAssignment>> GetActiveAssignmentsAsync(Guid lineOfBusinessId, Guid? branchId, CancellationToken ct)
        {
            var q = db.DebtCollectorAssignments
                .Where(x => x.Status == AssignmentStatus.Active && x.LineOfBusinessId == lineOfBusinessId);
            if (branchId is { } b) q = q.Where(x => x.BranchId == b);
            return q.ToListAsync(ct);
        }

        public async Task<Dictionary<Guid, int>> GetActiveLoadByCollectorAsync(CancellationToken ct) =>
            await db.DebtCollectorAssignments.AsNoTracking()
                .Where(x => x.Status == AssignmentStatus.Active)
                .GroupBy(x => x.DebtCollectorId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        public async Task<(List<DebtCollectorAssignment> Items, int Total)> SearchAssignmentsAsync(
            AssignmentFilter f, int page, int pageSize, CancellationToken ct)
        {
            var q = db.DebtCollectorAssignments.AsNoTracking().Where(x => x.Status == f.Status);
            if (f.DebtCollectorId is { } c) q = q.Where(x => x.DebtCollectorId == c);
            if (f.BranchId is { } b) q = q.Where(x => x.BranchId == b);
            if (f.LineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
            if (!string.IsNullOrWhiteSpace(f.DaySlabCode)) { var s = f.DaySlabCode.Trim(); q = q.Where(x => x.DaySlabCode == s); }
            if (f.Source is { } src) q = q.Where(x => x.Source == src);
            if (f.AccountId is { } a) q = q.Where(x => x.AccountId == a);

            var total = await q.CountAsync(ct);
            var items = await q.OrderByDescending(x => x.OverdueDays).ThenBy(x => x.AccountId)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return (items, total);
        }

        public Task<List<DebtCollectorAssignmentHistory>> GetHistoryAsync(Guid accountId, CancellationToken ct) =>
            db.DebtCollectorAssignmentHistory.AsNoTracking().Where(x => x.AccountId == accountId)
                .OrderByDescending(x => x.OccurredAtUtc).ToListAsync(ct);

        public Task<List<DebtCollectorAssignmentHistory>> GetRunExceptionsAsync(Guid runId, CancellationToken ct) =>
            db.DebtCollectorAssignmentHistory.AsNoTracking()
                .Where(x => x.RunId == runId && x.Action == AssignmentAction.Unassigned)
                .OrderBy(x => x.AccountId).Take(5000).ToListAsync(ct);

        public void AddAssignment(DebtCollectorAssignment assignment) => db.DebtCollectorAssignments.Add(assignment);
        public void AddHistory(DebtCollectorAssignmentHistory history) => db.DebtCollectorAssignmentHistory.Add(history);

        // ---- runs ----
        public Task<DebtCollectorAssignmentRun?> GetRunByKeyAsync(string idempotencyKey, CancellationToken ct) =>
            db.DebtCollectorAssignmentRuns.FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);

        public Task<DebtCollectorAssignmentRun?> GetRunAsync(Guid id, CancellationToken ct) =>
            db.DebtCollectorAssignmentRuns.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

        public async Task<(List<DebtCollectorAssignmentRun> Items, int Total)> SearchRunsAsync(
            Guid? lineOfBusinessId, int page, int pageSize, CancellationToken ct)
        {
            var q = db.DebtCollectorAssignmentRuns.AsNoTracking().AsQueryable();
            if (lineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
            var total = await q.CountAsync(ct);
            var items = await q.OrderByDescending(x => x.StartedAtUtc)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return (items, total);
        }

        public async Task<bool> TryAddRunAsync(DebtCollectorAssignmentRun run, CancellationToken ct)
        {
            db.DebtCollectorAssignmentRuns.Add(run);
            try
            {
                await db.SaveChangesAsync(ct);
                return true;
            }
            catch (DbUpdateException)
            {
                db.Entry(run).State = EntityState.Detached;   // lost the race on the unique key
                return false;
            }
        }

        public async Task MarkRunFailedAsync(Guid runId, string reason, CancellationToken ct)
        {
            db.ChangeTracker.Clear();   // drop the rolled-back work
            var run = await db.DebtCollectorAssignmentRuns.FirstOrDefaultAsync(x => x.Id == runId, ct);
            if (run is null) return;
            run.Status = AssignmentRunStatus.Failed;
            run.FailureReason = reason.Length > 300 ? reason[..300] : reason;
            run.CompletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

        public async Task<IDebtCollectionTransaction> BeginTransactionAsync(CancellationToken ct) =>
            new EfTransaction(await db.Database.BeginTransactionAsync(ct));

        private sealed class EfTransaction(IDbContextTransaction inner) : IDebtCollectionTransaction
        {
            public Task CommitAsync(CancellationToken ct) => inner.CommitAsync(ct);
            public ValueTask DisposeAsync() => inner.DisposeAsync();
        }
    }
    ```
  - [ ] 6.3 CREATE `Finnova.Repository/Repositories/OverdueAccountSource.cs`
    ```csharp
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;

    namespace Finnova.Repository.Repositories;

    /// <summary>
    /// Default overdue source: Demand rows with arrears (A1), ageing from the Demand Run Date (A2),
    /// monthly runs only (A16). All reads are set-based; there are no per-account queries (R12).
    /// </summary>
    public class OverdueAccountSource(FinnovaDbContext db) : IOverdueAccountSource
    {
        private static readonly TimeZoneInfo BusinessZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

        private static DateOnly RunDateOf(DateTime requestedAtUtc) =>
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.SpecifyKind(requestedAtUtc, DateTimeKind.Utc), BusinessZone));

        private IQueryable<DemandRun> CompletedRuns() => db.DemandRuns.AsNoTracking()
            .Where(r => r.Frequency == "Monthly"
                        && (r.Status == DemandRunStatus.Completed || r.Status == DemandRunStatus.PartiallyFailed));

        public async Task<DemandPeriodRef?> GetLatestCompletedAsync(Guid lineOfBusinessId, CancellationToken ct)
        {
            var latest = await CompletedRuns().Where(r => r.LineOfBusinessId == lineOfBusinessId)
                .OrderByDescending(r => r.PeriodYear).ThenByDescending(r => r.PeriodMonth)
                .Select(r => new { r.PeriodYear, r.PeriodMonth })
                .FirstOrDefaultAsync(ct);
            return latest is null ? null : await FindCompletedAsync(lineOfBusinessId, latest.PeriodYear, latest.PeriodMonth, ct);
        }

        public async Task<DemandPeriodRef?> FindCompletedAsync(Guid lineOfBusinessId, int year, int month, CancellationToken ct)
        {
            var runs = await (
                from r in CompletedRuns()
                join v in db.DemandRunRevisions.AsNoTracking()
                    on new { RunId = r.Id, Rev = r.CurrentRevisionNumber }
                    equals new { RunId = v.DemandRunId, Rev = v.RevisionNumber }
                where r.LineOfBusinessId == lineOfBusinessId && r.PeriodYear == year && r.PeriodMonth == month
                select new { RevisionId = v.Id, r.Status, r.RequestedAtUtc }).ToListAsync(ct);
            if (runs.Count == 0) return null;

            // Demand Run Date: earliest run date of the period (a period can hold several branch-scoped runs).
            var runDate = runs.Min(r => RunDateOf(r.RequestedAtUtc));
            return new DemandPeriodRef(lineOfBusinessId, year, month,
                runs.All(r => r.Status == DemandRunStatus.Completed),
                runs.Select(r => r.RevisionId).ToList(), runDate);
        }

        public async Task<IReadOnlyList<DemandPeriodRef>> ListLatestCompletedPerLobAsync(CancellationToken ct)
        {
            var lobIds = await CompletedRuns().Select(r => r.LineOfBusinessId).Distinct().ToListAsync(ct);
            var result = new List<DemandPeriodRef>();
            foreach (var lob in lobIds)   // few LOBs; each call is set-based
            {
                var period = await GetLatestCompletedAsync(lob, ct);
                if (period is not null) result.Add(period);
            }
            return result;
        }

        public async Task<IReadOnlyList<OverdueAccount>> ReadAsync(
            DemandPeriodRef period, Guid? branchId, DateOnly asOf, CancellationToken ct)
        {
            var revisionIds = period.RevisionIds.ToList();
            var rows = db.DemandRows.AsNoTracking().Where(x =>
                revisionIds.Contains(x.DemandRunRevisionId) && x.Status == DemandRowStatus.Completed && x.Arrears > 0);
            if (branchId is { } b) rows = rows.Where(x => x.BranchId == b);

            // One grouped query: one row per account crosses the wire.
            var current = await rows
                .GroupBy(x => new { x.AccountId, x.CustomerId, x.BranchId, x.LineOfBusinessId })
                .Select(g => new { g.Key.AccountId, g.Key.CustomerId, g.Key.BranchId, g.Key.LineOfBusinessId, Arrears = g.Sum(x => x.Arrears) })
                .ToListAsync(ct);
            if (current.Count == 0) return Array.Empty<OverdueAccount>();

            var currentIndex = OverdueAgeCalculator.PeriodIndex(period.Year, period.Month);
            var minIndex = currentIndex - OverdueAgeCalculator.LookBackPeriods;

            // Earlier monthly periods of this LOB inside the look-back window, with their Demand Run Dates.
            var earlier = await (
                from r in CompletedRuns()
                join v in db.DemandRunRevisions.AsNoTracking()
                    on new { RunId = r.Id, Rev = r.CurrentRevisionNumber }
                    equals new { RunId = v.DemandRunId, Rev = v.RevisionNumber }
                where r.LineOfBusinessId == period.LineOfBusinessId
                      && r.PeriodYear * 12 + (r.PeriodMonth - 1) >= minIndex
                      && r.PeriodYear * 12 + (r.PeriodMonth - 1) < currentIndex
                select new { RevisionId = v.Id, r.PeriodYear, r.PeriodMonth, r.RequestedAtUtc }).ToListAsync(ct);

            var periodOfRevision = earlier.ToDictionary(
                x => x.RevisionId, x => OverdueAgeCalculator.PeriodIndex(x.PeriodYear, x.PeriodMonth));
            var runDateOfPeriod = earlier
                .GroupBy(x => OverdueAgeCalculator.PeriodIndex(x.PeriodYear, x.PeriodMonth))
                .ToDictionary(g => g.Key, g => g.Min(x => RunDateOf(x.RequestedAtUtc)));

            var priorByAccount = new Dictionary<Guid, Dictionary<int, DateOnly>>();
            if (periodOfRevision.Count > 0)
            {
                var earlierIds = periodOfRevision.Keys.ToList();
                // Chunk the account ids so the IN list stays small and the plan stays an index seek.
                foreach (var chunk in current.Select(x => x.AccountId).Chunk(2000))
                {
                    var prior = await db.DemandRows.AsNoTracking()
                        .Where(x => earlierIds.Contains(x.DemandRunRevisionId)
                                    && x.Status == DemandRowStatus.Completed && x.Arrears > 0
                                    && chunk.Contains(x.AccountId))
                        .Select(x => new { x.AccountId, x.DemandRunRevisionId })
                        .Distinct()
                        .ToListAsync(ct);
                    foreach (var p in prior)
                    {
                        var idx = periodOfRevision[p.DemandRunRevisionId];
                        if (!priorByAccount.TryGetValue(p.AccountId, out var map))
                            priorByAccount[p.AccountId] = map = new Dictionary<int, DateOnly>();
                        map[idx] = runDateOfPeriod[idx];
                    }
                }
            }

            var empty = new Dictionary<int, DateOnly>();
            return current
                .Select(x => new OverdueAccount(
                    x.AccountId, x.CustomerId, x.BranchId, x.LineOfBusinessId,
                    OverdueAgeCalculator.ComputeDays(currentIndex, period.RunDate,
                        priorByAccount.TryGetValue(x.AccountId, out var m) ? m : empty, asOf),
                    x.Arrears, period.Year, period.Month))
                .OrderBy(x => x.AccountId)
                .ToList();
        }
    }
    ```

  - [ ] 6.4 MODIFY `Finnova.Repository/DependencyInjection.cs`. Insert before `return services;`:
    ```csharp
    services.AddScoped<IDebtCollectionRepository, DebtCollectionRepository>();
    services.AddScoped<IOverdueAccountSource, OverdueAccountSource>();
    ```

- [ ] 7. Backend engine and options
  - [ ] 7.1 CREATE `Finnova.Service/DebtCollection/DebtCollectionOptions.cs`
    ```csharp
    namespace Finnova.Service.DebtCollection;

    public sealed class DebtCollectionOptions
    {
        public const string SectionName = "DebtCollection:AutoAssignment";

        /// <summary>When false the worker does nothing. Manual runs still work.</summary>
        public bool Enabled { get; set; } = true;
        public int PollIntervalSeconds { get; set; } = 300;
        /// <summary>A Running run older than this is treated as dead and retried.</summary>
        public int StaleRunMinutes { get; set; } = 30;
        public int BatchSize { get; set; } = 1000;
        public int DryRunDecisionLimit { get; set; } = 500;
        /// <summary>
        /// The worker starts a period's run only on a business day AFTER the Demand Run Date and not before
        /// this local (Asia/Kolkata) time, so Days Past Due and assignment reports are ready by the afternoon.
        /// </summary>
        public string StartAfterLocalTime { get; set; } = "01:00";
        /// <summary>A run longer than this logs a warning.</summary>
        public int SlowRunWarnMinutes { get; set; } = 30;
    }
    ```
  - [ ] 7.2 CREATE `Finnova.Service/DebtCollection/Engine/DebtCollectorAllocationEngine.cs`
    ```csharp
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Service.AgingBucket.Resolution;

    namespace Finnova.Service.DebtCollection.Engine;

    public sealed record AllocationRuleView(
        Guid Id, string Code, Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
        Guid? LineOfBusinessId, Guid? BranchId, int Priority, int? MaxActiveAccounts);

    public sealed record CurrentAssignmentView(
        Guid AssignmentId, Guid AccountId, Guid DebtCollectorId, AssignmentSource Source,
        string DaySlabCode, int PeriodIndex);

    public sealed record AllocationDecision(
        OverdueAccount Account, AssignmentAction Action, Guid? DebtCollectorId, Guid? RuleId, string? RuleCode,
        string ReasonCode, string? DaySlabCode, ValueSeverity? Severity, int? ConfigVersion,
        Guid? PreviousAssignmentId, Guid? PreviousDebtCollectorId);

    public sealed record ReleaseDecision(Guid AssignmentId, Guid AccountId, Guid DebtCollectorId);

    /// <summary>
    /// Pure allocation engine (requirements R2, R3, R4). No I/O. Deterministic: accounts are processed
    /// in a total order and all ties break on ordinal keys.
    /// </summary>
    public sealed class DebtCollectorAllocationEngine
    {
        public IReadOnlyList<AllocationDecision> Decide(
            IReadOnlyList<OverdueAccount> accounts,
            AgingBucketSnapshot snapshot,
            IReadOnlyList<AllocationRuleView> rules,
            IReadOnlyDictionary<Guid, CurrentAssignmentView> currentByAccount,
            IReadOnlySet<Guid> activeCollectorIds,
            IReadOnlyDictionary<Guid, int> startingLoad)
        {
            var load = new Dictionary<Guid, int>(startingLoad);
            int LoadOf(Guid id) => load.GetValueOrDefault(id);
            var decisions = new List<AllocationDecision>(accounts.Count);

            foreach (var account in accounts.OrderByDescending(a => a.OverdueDays).ThenBy(a => a.AccountId))
            {
                currentByAccount.TryGetValue(account.AccountId, out var current);
                var cls = snapshot.Classify(account.OverdueDays, account.OverdueAmount);

                if (cls is null)
                {
                    decisions.Add(Unassign(account, null, current, AssignmentReasonCodes.NotClassifiable, load));
                    continue;
                }

                // Manual assignments are never changed while their collector is active (A9).
                if (current is { Source: AssignmentSource.Manual } && activeCollectorIds.Contains(current.DebtCollectorId))
                {
                    decisions.Add(Make(account, AssignmentAction.Unchanged, current.DebtCollectorId, null,
                        AssignmentReasonCodes.ManualLock, cls, current));
                    continue;
                }

                var pool = BuildPool(account, cls, rules, activeCollectorIds);
                if (pool.Count == 0)
                {
                    decisions.Add(Unassign(account, cls, current, AssignmentReasonCodes.NoMatchingRule, load));
                    continue;
                }

                // Sticky: same slab and the current collector is still in the winning pool (A7).
                if (current is not null && current.DaySlabCode == cls.DaySlabCode)
                {
                    var keep = pool.FirstOrDefault(p => p.DebtCollectorId == current.DebtCollectorId);
                    if (keep is not null)
                    {
                        decisions.Add(Make(account, AssignmentAction.Unchanged, current.DebtCollectorId, keep,
                            AssignmentReasonCodes.Sticky, cls, current));
                        continue;
                    }
                }

                var open = pool.Where(r => r.MaxActiveAccounts is null || LoadOf(r.DebtCollectorId) < r.MaxActiveAccounts).ToList();
                if (open.Count == 0)
                {
                    decisions.Add(Unassign(account, cls, current, AssignmentReasonCodes.CapacityExhausted, load));
                    continue;
                }

                var pick = open
                    .OrderBy(r => LoadOf(r.DebtCollectorId))
                    .ThenBy(r => r.Priority)
                    .ThenBy(r => r.Code, StringComparer.Ordinal)
                    .First();

                if (current is not null && current.DebtCollectorId == pick.DebtCollectorId)
                {
                    decisions.Add(Make(account, AssignmentAction.Unchanged, pick.DebtCollectorId, pick,
                        AssignmentReasonCodes.SameCollector, cls, current));
                    continue;
                }

                if (current is not null)
                    load[current.DebtCollectorId] = Math.Max(0, LoadOf(current.DebtCollectorId) - 1);
                load[pick.DebtCollectorId] = LoadOf(pick.DebtCollectorId) + 1;

                if (current is null)
                {
                    decisions.Add(Make(account, AssignmentAction.Assigned, pick.DebtCollectorId, pick,
                        AssignmentReasonCodes.RuleMatch, cls, null));
                }
                else
                {
                    var reason = current.DaySlabCode != cls.DaySlabCode ? AssignmentReasonCodes.BucketChanged
                        : activeCollectorIds.Contains(current.DebtCollectorId) ? AssignmentReasonCodes.CollectorNotInPool
                        : AssignmentReasonCodes.CollectorInactive;
                    decisions.Add(Make(account, AssignmentAction.Reassigned, pick.DebtCollectorId, pick, reason, cls, current));
                }
            }

            return decisions;
        }

        /// <summary>
        /// Assignments in scope whose account is no longer overdue (A10). Only for assignments from
        /// the run period or earlier.
        /// </summary>
        public IReadOnlyList<ReleaseDecision> DecideReleases(
            IEnumerable<CurrentAssignmentView> current, IReadOnlySet<Guid> overdueAccountIds, int runPeriodIndex) =>
            current.Where(c => !overdueAccountIds.Contains(c.AccountId) && c.PeriodIndex <= runPeriodIndex)
                .OrderBy(c => c.AccountId)
                .Select(c => new ReleaseDecision(c.AssignmentId, c.AccountId, c.DebtCollectorId))
                .ToList();

        public static int Specificity(AllocationRuleView r) =>
            (r.BranchId is null ? 0 : 4) + (r.LineOfBusinessId is null ? 0 : 2) + (r.Severity is null ? 0 : 1);

        private static List<AllocationRuleView> BuildPool(
            OverdueAccount a, AgingClassification cls, IReadOnlyList<AllocationRuleView> rules, IReadOnlySet<Guid> activeCollectors)
        {
            var matching = rules.Where(r =>
                    activeCollectors.Contains(r.DebtCollectorId)
                    && r.DaySlabCode == cls.DaySlabCode
                    && (r.Severity is null || r.Severity == cls.Severity)
                    && (r.LineOfBusinessId is null || r.LineOfBusinessId == a.LineOfBusinessId)
                    && (r.BranchId is null || r.BranchId == a.BranchId))
                .ToList();
            if (matching.Count == 0) return matching;

            var top = matching.Max(Specificity);
            return matching.Where(r => Specificity(r) == top)
                .GroupBy(r => r.DebtCollectorId)
                .Select(g => g.OrderBy(r => r.Priority).ThenBy(r => r.Code, StringComparer.Ordinal).First())
                .ToList();
        }

        private static AllocationDecision Make(
            OverdueAccount a, AssignmentAction action, Guid? collectorId, AllocationRuleView? rule, string reason,
            AgingClassification? cls, CurrentAssignmentView? current) =>
            new(a, action, collectorId, rule?.Id, rule?.Code, reason, cls?.DaySlabCode, cls?.Severity,
                cls?.ConfigVersion, current?.AssignmentId, current?.DebtCollectorId);

        private static AllocationDecision Unassign(
            OverdueAccount a, AgingClassification? cls, CurrentAssignmentView? current, string reason,
            Dictionary<Guid, int> load)
        {
            if (current is not null)
                load[current.DebtCollectorId] = Math.Max(0, load.GetValueOrDefault(current.DebtCollectorId) - 1);
            return Make(a, AssignmentAction.Unassigned, null, null, reason, cls, current);
        }
    }
    ```

- [ ] 8. Backend service slice (`Finnova.Service`)
  - [ ] 8.1 CREATE `Finnova.Service/Mappers/DebtCollectionMapper.cs`
    ```csharp
    using System.Text.Json;
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Service.DebtCollection.Engine;

    namespace Finnova.Service.Mappers;

    public static class DebtCollectionMapper
    {
        public static string? CodeOf(IReadOnlyDictionary<Guid, EntityMaster> map, Guid? id) =>
            id is { } g && map.TryGetValue(g, out var e) ? e.Code : null;

        private static string NameOf(IReadOnlyDictionary<Guid, EntityMaster> map, Guid id) =>
            map.TryGetValue(id, out var e) ? e.Name : string.Empty;

        public static AllocationRuleResponse ToResponse(
            this DebtCollectorAllocationRule r, IReadOnlyDictionary<Guid, EntityMaster> collectors) => new(
            r.Id, r.Code, r.DebtCollectorId, CodeOf(collectors, r.DebtCollectorId) ?? string.Empty,
            NameOf(collectors, r.DebtCollectorId), r.DaySlabCode, r.Severity, r.LineOfBusinessId, r.BranchId,
            r.Priority, r.MaxActiveAccounts, r.IsActive, r.CreatedAtUtc, r.UpdatedAtUtc);

        public static AllocationRuleAuditResponse ToResponse(this DebtCollectorRuleAuditEntry e) => new(
            e.Id, e.RuleId, e.Action.ToString(), e.OldValues, e.NewValues, e.Summary, e.ChangedBy, e.ChangedAtUtc);

        public static AssignmentRunResponse ToResponse(this DebtCollectorAssignmentRun r, bool dryRun = false) => new(
            r.Id, r.IdempotencyKey, r.Trigger.ToString(), dryRun ? "DryRun" : r.Status.ToString(), dryRun,
            r.LineOfBusinessId, r.BranchId, r.PeriodYear, r.PeriodMonth, r.AsOfDate, r.DemandSourceKey, r.BucketConfigVersion,
            r.Evaluated, r.Assigned, r.Reassigned, r.Unchanged, r.Released, r.Unassigned,
            r.ActorId, r.CorrelationId, r.StartedAtUtc, r.CompletedAtUtc, r.FailureReason);

        public static AssignmentResponse ToResponse(
            this DebtCollectorAssignment a, IReadOnlyDictionary<Guid, EntityMaster> collectors) => new(
            a.Id, a.AccountId, a.CustomerId, a.BranchId, a.LineOfBusinessId, a.DebtCollectorId,
            CodeOf(collectors, a.DebtCollectorId) ?? string.Empty, NameOf(collectors, a.DebtCollectorId),
            a.DaySlabCode, a.Severity, a.OverdueDays, a.OverdueAmount, a.DemandPeriodYear, a.DemandPeriodMonth,
            a.Status.ToString(), a.Source.ToString(), a.AssignedAtUtc, a.ReleasedAtUtc);

        public static AssignmentHistoryResponse ToResponse(
            this DebtCollectorAssignmentHistory h, IReadOnlyDictionary<Guid, EntityMaster> collectors) => new(
            h.Id, h.AccountId, h.PreviousDebtCollectorId, CodeOf(collectors, h.PreviousDebtCollectorId),
            h.NewDebtCollectorId, CodeOf(collectors, h.NewDebtCollectorId), h.Action.ToString(), h.Source.ToString(),
            h.ReasonCode, h.Remarks, h.RunId, h.ActorId, h.OccurredAtUtc, h.DaySlabCode, h.OverdueDays);

        public static AssignmentDecisionResponse ToResponse(
            this AllocationDecision d, IReadOnlyDictionary<Guid, EntityMaster> collectors) => new(
            d.Account.AccountId, d.Action.ToString(), d.DebtCollectorId, CodeOf(collectors, d.DebtCollectorId),
            d.RuleCode, d.DaySlabCode, d.Severity, d.ReasonCode, d.Account.OverdueDays, d.Account.OverdueAmount);

        /// <summary>Compact JSON of the editable rule fields for the audit trail.</summary>
        public static string AuditSnapshot(DebtCollectorAllocationRule r) => JsonSerializer.Serialize(new
        {
            r.Code, r.DebtCollectorId, r.DaySlabCode, Severity = r.Severity?.ToString(),
            r.LineOfBusinessId, r.BranchId, r.Priority, r.MaxActiveAccounts, r.IsActive,
        });
    }
    ```
  - [ ] 8.2 CREATE `Finnova.Service/DebtCollection/AllocationRuleGuard.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;

    namespace Finnova.Service.DebtCollection;

    /// <summary>Reference checks shared by rule create and update (R1.2 to R1.4).</summary>
    public sealed class AllocationRuleGuard(
        IDebtCollectionRepository repository,
        IAgingBucketRepository agingRepository,
        ILineOfBusinessReferencePort lobPort,
        IBranchReferencePort branchPort)
    {
        public async Task<EntityMaster> EnsureValidAsync(
            Guid collectorId, string daySlabCode, Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct)
        {
            var collector = await repository.GetCollectorAsync(collectorId, ct);
            if (collector is null || !collector.IsActive)
                throw new DebtCollectionValidationException("Debt Collector was not found or is inactive.");

            var config = await agingRepository.GetCurrentAsync(ct)
                ?? throw new DebtCollectionConflictException("Aging buckets are not configured. Publish an Aging Bucket configuration first.");
            if (!config.DaySlabs.Any(d => d.Code == daySlabCode))
                throw new DebtCollectionValidationException($"Day slab '{daySlabCode}' does not exist in the current Aging Bucket configuration.");

            if (lineOfBusinessId is { } lob && !await lobPort.ExistsActiveAsync(lob, ct))
                throw new DebtCollectionValidationException("Line of Business was not found or is inactive.");
            if (branchId is { } branch && !await branchPort.ExistsActiveAsync(branch, ct))
                throw new DebtCollectionValidationException("Branch was not found or is inactive.");

            return collector;
        }
    }
    ```
  - [ ] 8.3 CREATE `Finnova.Service/DebtCollection/Commands/AllocationRuleCommands.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.Mappers;
    using MediatR;

    namespace Finnova.Service.DebtCollection.Commands;

    // ---------- Create ----------
    public sealed record CreateAllocationRuleCommand(
        string Code, Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
        Guid? LineOfBusinessId, Guid? BranchId, int? Priority, int? MaxActiveAccounts, bool? IsActive,
        string ActingUser) : IRequest<AllocationRuleResponse>;

    public class CreateAllocationRuleCommandValidator : AbstractValidator<CreateAllocationRuleCommand>
    {
        public CreateAllocationRuleCommandValidator()
        {
            RuleFor(x => x.Code).NotEmpty().WithMessage("Rule code is required.")
                .MaximumLength(30).WithMessage("Rule code must not exceed 30 characters.");
            RuleFor(x => x.DebtCollectorId).NotEmpty().WithMessage("Debt Collector is required.");
            RuleFor(x => x.DaySlabCode).NotEmpty().WithMessage("Day slab is required.")
                .MaximumLength(20).WithMessage("Day slab code must not exceed 20 characters.");
            RuleFor(x => x.Severity).IsInEnum().When(x => x.Severity.HasValue).WithMessage("Severity is invalid.");
            RuleFor(x => x.Priority).InclusiveBetween(1, 9999).When(x => x.Priority.HasValue)
                .WithMessage("Priority must be from 1 to 9999.");
            RuleFor(x => x.MaxActiveAccounts).GreaterThanOrEqualTo(1).When(x => x.MaxActiveAccounts.HasValue)
                .WithMessage("Maximum active accounts must be 1 or more.");
            RuleFor(x => x.ActingUser).NotEmpty();
        }
    }

    public class CreateAllocationRuleCommandHandler(IDebtCollectionRepository repository, AllocationRuleGuard guard)
        : IRequestHandler<CreateAllocationRuleCommand, AllocationRuleResponse>
    {
        public async Task<AllocationRuleResponse> Handle(CreateAllocationRuleCommand request, CancellationToken ct)
        {
            var code = request.Code.Trim();
            var slab = request.DaySlabCode.Trim();
            var collector = await guard.EnsureValidAsync(
                request.DebtCollectorId, slab, request.LineOfBusinessId, request.BranchId, ct);

            if (await repository.RuleCodeExistsAsync(code, null, ct))
                throw new DebtCollectionConflictException("Rule code must be unique.");
            if (await repository.RuleCriteriaExistsAsync(
                    request.DebtCollectorId, slab, request.Severity, request.LineOfBusinessId, request.BranchId, null, ct))
                throw new DebtCollectionConflictException("An identical rule already exists for this Debt Collector.");

            var now = DateTime.UtcNow;
            var rule = new DebtCollectorAllocationRule
            {
                Code = code, DebtCollectorId = request.DebtCollectorId, DaySlabCode = slab,
                Severity = request.Severity, LineOfBusinessId = request.LineOfBusinessId, BranchId = request.BranchId,
                Priority = request.Priority ?? 100, MaxActiveAccounts = request.MaxActiveAccounts,
                IsActive = request.IsActive ?? true, CreatedAtUtc = now, UpdatedAtUtc = now,
                CreatedBy = request.ActingUser, UpdatedBy = request.ActingUser,
            };
            await repository.AddRuleAsync(rule, ct);
            await repository.AddRuleAuditAsync(new DebtCollectorRuleAuditEntry
            {
                RuleId = rule.Id, Action = AllocationRuleAuditAction.Create, OldValues = null,
                NewValues = DebtCollectionMapper.AuditSnapshot(rule),
                Summary = $"Created rule '{rule.Code}'.", ChangedBy = request.ActingUser, ChangedAtUtc = now,
            }, ct);

            return rule.ToResponse(new Dictionary<Guid, EntityMaster> { [collector.Id] = collector });
        }
    }

    // ---------- Update ----------
    public sealed record UpdateAllocationRuleCommand(
        Guid Id, Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
        Guid? LineOfBusinessId, Guid? BranchId, int Priority, int? MaxActiveAccounts, bool IsActive,
        string ActingUser) : IRequest<AllocationRuleResponse>;

    public class UpdateAllocationRuleCommandValidator : AbstractValidator<UpdateAllocationRuleCommand>
    {
        public UpdateAllocationRuleCommandValidator()
        {
            RuleFor(x => x.DebtCollectorId).NotEmpty().WithMessage("Debt Collector is required.");
            RuleFor(x => x.DaySlabCode).NotEmpty().WithMessage("Day slab is required.")
                .MaximumLength(20).WithMessage("Day slab code must not exceed 20 characters.");
            RuleFor(x => x.Severity).IsInEnum().When(x => x.Severity.HasValue).WithMessage("Severity is invalid.");
            RuleFor(x => x.Priority).InclusiveBetween(1, 9999).WithMessage("Priority must be from 1 to 9999.");
            RuleFor(x => x.MaxActiveAccounts).GreaterThanOrEqualTo(1).When(x => x.MaxActiveAccounts.HasValue)
                .WithMessage("Maximum active accounts must be 1 or more.");
            RuleFor(x => x.ActingUser).NotEmpty();
        }
    }

    public class UpdateAllocationRuleCommandHandler(IDebtCollectionRepository repository, AllocationRuleGuard guard)
        : IRequestHandler<UpdateAllocationRuleCommand, AllocationRuleResponse>
    {
        public async Task<AllocationRuleResponse> Handle(UpdateAllocationRuleCommand request, CancellationToken ct)
        {
            var rule = await repository.GetRuleAsync(request.Id, ct)
                ?? throw new DebtCollectionNotFoundException($"Allocation rule '{request.Id}' was not found.");
            var slab = request.DaySlabCode.Trim();
            var collector = await guard.EnsureValidAsync(
                request.DebtCollectorId, slab, request.LineOfBusinessId, request.BranchId, ct);

            if (await repository.RuleCriteriaExistsAsync(
                    request.DebtCollectorId, slab, request.Severity, request.LineOfBusinessId, request.BranchId, rule.Id, ct))
                throw new DebtCollectionConflictException("An identical rule already exists for this Debt Collector.");

            var before = DebtCollectionMapper.AuditSnapshot(rule);
            rule.DebtCollectorId = request.DebtCollectorId;
            rule.DaySlabCode = slab;
            rule.Severity = request.Severity;
            rule.LineOfBusinessId = request.LineOfBusinessId;
            rule.BranchId = request.BranchId;
            rule.Priority = request.Priority;
            rule.MaxActiveAccounts = request.MaxActiveAccounts;
            rule.IsActive = request.IsActive;
            rule.UpdatedAtUtc = DateTime.UtcNow;
            rule.UpdatedBy = request.ActingUser;
            await repository.SaveChangesAsync(ct);

            await repository.AddRuleAuditAsync(new DebtCollectorRuleAuditEntry
            {
                RuleId = rule.Id, Action = AllocationRuleAuditAction.Update, OldValues = before,
                NewValues = DebtCollectionMapper.AuditSnapshot(rule),
                Summary = $"Updated rule '{rule.Code}'.", ChangedBy = request.ActingUser, ChangedAtUtc = rule.UpdatedAtUtc,
            }, ct);

            return rule.ToResponse(new Dictionary<Guid, EntityMaster> { [collector.Id] = collector });
        }
    }

    // ---------- Activate / deactivate ----------
    public sealed record SetAllocationRuleActiveCommand(Guid Id, bool IsActive, string ActingUser)
        : IRequest<AllocationRuleResponse>;

    public class SetAllocationRuleActiveCommandHandler(IDebtCollectionRepository repository)
        : IRequestHandler<SetAllocationRuleActiveCommand, AllocationRuleResponse>
    {
        public async Task<AllocationRuleResponse> Handle(SetAllocationRuleActiveCommand request, CancellationToken ct)
        {
            var rule = await repository.GetRuleAsync(request.Id, ct)
                ?? throw new DebtCollectionNotFoundException($"Allocation rule '{request.Id}' was not found.");

            if (rule.IsActive != request.IsActive)
            {
                var before = DebtCollectionMapper.AuditSnapshot(rule);
                rule.IsActive = request.IsActive;
                rule.UpdatedAtUtc = DateTime.UtcNow;
                rule.UpdatedBy = request.ActingUser;
                await repository.SaveChangesAsync(ct);
                await repository.AddRuleAuditAsync(new DebtCollectorRuleAuditEntry
                {
                    RuleId = rule.Id,
                    Action = request.IsActive ? AllocationRuleAuditAction.Activate : AllocationRuleAuditAction.Deactivate,
                    OldValues = before, NewValues = DebtCollectionMapper.AuditSnapshot(rule),
                    Summary = $"{(request.IsActive ? "Activated" : "Deactivated")} rule '{rule.Code}'.",
                    ChangedBy = request.ActingUser, ChangedAtUtc = rule.UpdatedAtUtc,
                }, ct);
            }

            var map = await repository.GetCollectorsByIdsAsync(new[] { rule.DebtCollectorId }, ct);
            return rule.ToResponse(map);
        }
    }
    ```
  - [ ] 8.4 CREATE `Finnova.Service/DebtCollection/Queries/DebtCollectionQueries.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Models.Contracts.Common;
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.Mappers;
    using MediatR;

    namespace Finnova.Service.DebtCollection.Queries;

    // ---------- References ----------
    public sealed record GetAllocationReferencesQuery(Guid? LineOfBusinessId) : IRequest<DebtCollectionReferencesResponse>;

    public class GetAllocationReferencesQueryHandler(
        IDebtCollectionRepository repository, IAgingBucketRepository aging,
        ILineOfBusinessReferencePort lobPort, IBranchReferencePort branchPort)
        : IRequestHandler<GetAllocationReferencesQuery, DebtCollectionReferencesResponse>
    {
        public async Task<DebtCollectionReferencesResponse> Handle(GetAllocationReferencesQuery request, CancellationToken ct)
        {
            var collectors = await repository.GetActiveCollectorsAsync(ct);
            var config = await aging.GetCurrentAsync(ct);
            var lobs = await lobPort.GetActiveAsync(ct);
            var branches = await branchPort.GetActiveAsync(request.LineOfBusinessId, ct);
            return new DebtCollectionReferencesResponse(
                collectors.Select(c => new CollectorOption(c.Id, c.Code, c.Name)).ToList(),
                config?.DaySlabs.OrderBy(d => d.FromDay).Select(d => d.Code).ToList() ?? new(),
                lobs.Select(l => new ReferenceOption(l.Id, l.LobName, l.LobName)).ToList(),
                branches.Select(b => new ReferenceOption(b.Id, b.Code, b.Label)).ToList(),
                Enum.GetNames<ValueSeverity>().ToList());
        }
    }

    // ---------- Rules ----------
    public sealed record GetRulesPagedQuery(
        Guid? DebtCollectorId, string? DaySlabCode, Guid? BranchId, Guid? LineOfBusinessId, bool? IsActive,
        int Page, int PageSize) : IRequest<PaginatedResponse<AllocationRuleResponse>>;

    public class GetRulesPagedQueryValidator : AbstractValidator<GetRulesPagedQuery>
    {
        public GetRulesPagedQueryValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        }
    }

    public class GetRulesPagedQueryHandler(IDebtCollectionRepository repository)
        : IRequestHandler<GetRulesPagedQuery, PaginatedResponse<AllocationRuleResponse>>
    {
        public async Task<PaginatedResponse<AllocationRuleResponse>> Handle(GetRulesPagedQuery request, CancellationToken ct)
        {
            var (items, total) = await repository.SearchRulesAsync(
                new AllocationRuleFilter(request.DebtCollectorId, request.DaySlabCode, request.BranchId, request.LineOfBusinessId, request.IsActive),
                request.Page, request.PageSize, ct);
            var map = await repository.GetCollectorsByIdsAsync(items.Select(i => i.DebtCollectorId), ct);
            return new PaginatedResponse<AllocationRuleResponse>(
                items.Select(i => i.ToResponse(map)).ToList(), total, request.Page, request.PageSize,
                (int)Math.Ceiling(total / (double)request.PageSize));
        }
    }

    public sealed record GetAllocationRuleByIdQuery(Guid Id) : IRequest<AllocationRuleResponse>;

    public class GetAllocationRuleByIdQueryHandler(IDebtCollectionRepository repository)
        : IRequestHandler<GetAllocationRuleByIdQuery, AllocationRuleResponse>
    {
        public async Task<AllocationRuleResponse> Handle(GetAllocationRuleByIdQuery request, CancellationToken ct)
        {
            var rule = await repository.GetRuleAsync(request.Id, ct)
                ?? throw new DebtCollectionNotFoundException($"Allocation rule '{request.Id}' was not found.");
            var map = await repository.GetCollectorsByIdsAsync(new[] { rule.DebtCollectorId }, ct);
            return rule.ToResponse(map);
        }
    }

    public sealed record GetAllocationRuleAuditQuery(Guid RuleId) : IRequest<List<AllocationRuleAuditResponse>>;

    public class GetAllocationRuleAuditQueryHandler(IDebtCollectionRepository repository)
        : IRequestHandler<GetAllocationRuleAuditQuery, List<AllocationRuleAuditResponse>>
    {
        public async Task<List<AllocationRuleAuditResponse>> Handle(GetAllocationRuleAuditQuery request, CancellationToken ct)
            => (await repository.GetRuleAuditAsync(request.RuleId, ct)).Select(x => x.ToResponse()).ToList();
    }

    // ---------- Assignments ----------
    public sealed record SearchAssignmentsQuery(
        Guid? DebtCollectorId, Guid? BranchId, Guid? LineOfBusinessId, string? DaySlabCode,
        AssignmentStatus? Status, AssignmentSource? Source, Guid? AccountId, int Page, int PageSize)
        : IRequest<PaginatedResponse<AssignmentResponse>>;

    public class SearchAssignmentsQueryValidator : AbstractValidator<SearchAssignmentsQuery>
    {
        public SearchAssignmentsQueryValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        }
    }

    public class SearchAssignmentsQueryHandler(IDebtCollectionRepository repository)
        : IRequestHandler<SearchAssignmentsQuery, PaginatedResponse<AssignmentResponse>>
    {
        public async Task<PaginatedResponse<AssignmentResponse>> Handle(SearchAssignmentsQuery request, CancellationToken ct)
        {
            var (items, total) = await repository.SearchAssignmentsAsync(
                new AssignmentFilter(request.DebtCollectorId, request.BranchId, request.LineOfBusinessId, request.DaySlabCode,
                    request.Status ?? AssignmentStatus.Active, request.Source, request.AccountId),
                request.Page, request.PageSize, ct);
            var map = await repository.GetCollectorsByIdsAsync(items.Select(i => i.DebtCollectorId), ct);
            return new PaginatedResponse<AssignmentResponse>(
                items.Select(i => i.ToResponse(map)).ToList(), total, request.Page, request.PageSize,
                (int)Math.Ceiling(total / (double)request.PageSize));
        }
    }

    public sealed record GetAssignmentHistoryQuery(Guid AccountId) : IRequest<List<AssignmentHistoryResponse>>;

    public class GetAssignmentHistoryQueryHandler(IDebtCollectionRepository repository)
        : IRequestHandler<GetAssignmentHistoryQuery, List<AssignmentHistoryResponse>>
    {
        public async Task<List<AssignmentHistoryResponse>> Handle(GetAssignmentHistoryQuery request, CancellationToken ct)
        {
            var rows = await repository.GetHistoryAsync(request.AccountId, ct);
            var map = await repository.GetCollectorsByIdsAsync(
                rows.SelectMany(r => new[] { r.PreviousDebtCollectorId, r.NewDebtCollectorId })
                    .Where(x => x.HasValue).Select(x => x!.Value), ct);
            return rows.Select(r => r.ToResponse(map)).ToList();
        }
    }

    // ---------- Runs ----------
    public sealed record SearchRunsQuery(Guid? LineOfBusinessId, int Page, int PageSize)
        : IRequest<PaginatedResponse<AssignmentRunResponse>>;

    public class SearchRunsQueryValidator : AbstractValidator<SearchRunsQuery>
    {
        public SearchRunsQueryValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        }
    }

    public class SearchRunsQueryHandler(IDebtCollectionRepository repository)
        : IRequestHandler<SearchRunsQuery, PaginatedResponse<AssignmentRunResponse>>
    {
        public async Task<PaginatedResponse<AssignmentRunResponse>> Handle(SearchRunsQuery request, CancellationToken ct)
        {
            var (items, total) = await repository.SearchRunsAsync(request.LineOfBusinessId, request.Page, request.PageSize, ct);
            return new PaginatedResponse<AssignmentRunResponse>(
                items.Select(i => i.ToResponse()).ToList(), total, request.Page, request.PageSize,
                (int)Math.Ceiling(total / (double)request.PageSize));
        }
    }

    public sealed record GetRunDetailQuery(Guid Id) : IRequest<AssignmentRunDetailResponse>;

    public class GetRunDetailQueryHandler(IDebtCollectionRepository repository)
        : IRequestHandler<GetRunDetailQuery, AssignmentRunDetailResponse>
    {
        public async Task<AssignmentRunDetailResponse> Handle(GetRunDetailQuery request, CancellationToken ct)
        {
            var run = await repository.GetRunAsync(request.Id, ct)
                ?? throw new DebtCollectionNotFoundException($"Assignment run '{request.Id}' was not found.");
            var exceptions = await repository.GetRunExceptionsAsync(run.Id, ct);
            var map = await repository.GetCollectorsByIdsAsync(
                exceptions.Where(e => e.PreviousDebtCollectorId.HasValue).Select(e => e.PreviousDebtCollectorId!.Value), ct);
            return new AssignmentRunDetailResponse(run.ToResponse(), exceptions.Select(e => e.ToResponse(map)).ToList());
        }
    }
    ```
  - [ ] 8.5 CREATE `Finnova.Service/DebtCollection/Commands/StartAssignmentRunCommand.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.AgingBucket.Resolution;
    using Finnova.Service.DebtCollection.Engine;
    using Finnova.Service.DemandProcessing.Ports;
    using Finnova.Service.Mappers;
    using MediatR;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.DebtCollection.Commands;

    public sealed record StartAssignmentRunCommand(
        Guid LineOfBusinessId, int? PeriodYear, int? PeriodMonth, Guid? BranchId, bool DryRun,
        string? IdempotencyKey, AssignmentRunTrigger Trigger, string ActorId, string CorrelationId)
        : IRequest<AssignmentRunResultResponse>;

    public class StartAssignmentRunCommandValidator : AbstractValidator<StartAssignmentRunCommand>
    {
        public StartAssignmentRunCommandValidator()
        {
            RuleFor(x => x.LineOfBusinessId).NotEmpty().WithMessage("Line of Business is required.");
            RuleFor(x => x.PeriodYear).InclusiveBetween(2000, 2100).When(x => x.PeriodYear.HasValue)
                .WithMessage("Period year is invalid.");
            RuleFor(x => x.PeriodMonth).InclusiveBetween(1, 12).When(x => x.PeriodMonth.HasValue)
                .WithMessage("Period month must be from 1 to 12.");
            RuleFor(x => x).Must(x => x.PeriodYear.HasValue == x.PeriodMonth.HasValue)
                .WithMessage("Period year and month must be supplied together.");
            RuleFor(x => x.IdempotencyKey).MaximumLength(200).WithMessage("Idempotency key must not exceed 200 characters.");
            RuleFor(x => x.ActorId).NotEmpty();
        }
    }

    public sealed class StartAssignmentRunCommandHandler(
        IAgingBucketRepository agingRepository,
        IOverdueAccountSource source,
        IDebtCollectionRepository repository,
        ILineOfBusinessReferencePort lobPort,
        IBranchReferencePort branchPort,
        IClock clock,
        IOptions<DebtCollectionOptions> options,
        ILogger<StartAssignmentRunCommandHandler> logger)
        : IRequestHandler<StartAssignmentRunCommand, AssignmentRunResultResponse>
    {
        private static readonly DebtCollectorAllocationEngine Engine = new();
        private static readonly TimeZoneInfo BusinessZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

        public async Task<AssignmentRunResultResponse> Handle(StartAssignmentRunCommand request, CancellationToken ct)
        {
            var opt = options.Value;
            var now = clock.UtcNow;

            if (!await lobPort.ExistsActiveAsync(request.LineOfBusinessId, ct))
                throw new DebtCollectionValidationException("Line of Business was not found or is inactive.");
            if (request.BranchId is { } branchId && !await branchPort.ExistsActiveAsync(branchId, ct))
                throw new DebtCollectionValidationException("Branch was not found or is inactive.");

            // Idempotent replay (R5.6). A Failed or stale Running run is retried on the same row.
            var key = request.IdempotencyKey ?? $"manual:{Guid.NewGuid():N}";
            DebtCollectorAssignmentRun? run = null;
            if (!request.DryRun)
            {
                var existing = await repository.GetRunByKeyAsync(key, ct);
                if (existing is not null)
                {
                    var stale = existing.Status == AssignmentRunStatus.Running
                                && existing.StartedAtUtc < now.AddMinutes(-opt.StaleRunMinutes);
                    if (existing.Status != AssignmentRunStatus.Failed && !stale)
                        return new AssignmentRunResultResponse(existing.ToResponse(), new());
                    run = existing;
                }
            }

            var config = await agingRepository.GetCurrentAsync(ct)
                ?? throw new DebtCollectionConflictException("Aging buckets are not configured. Publish an Aging Bucket configuration first.");
            var snapshot = AgingBucketSnapshot.From(config);

            var period = request.PeriodYear is { } y && request.PeriodMonth is { } m
                ? await source.FindCompletedAsync(request.LineOfBusinessId, y, m, ct)
                : await source.GetLatestCompletedAsync(request.LineOfBusinessId, ct);
            if (period is null)
                throw new DebtCollectionNotFoundException("No completed Demand run was found for the Line of Business and period.");

            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, BusinessZone));
            var accounts = await source.ReadAsync(period, request.BranchId, today, ct);
            var rules = (await repository.GetActiveRulesAsync(ct))
                .Select(r => new AllocationRuleView(r.Id, r.Code, r.DebtCollectorId, r.DaySlabCode, r.Severity,
                    r.LineOfBusinessId, r.BranchId, r.Priority, r.MaxActiveAccounts))
                .ToList();
            var collectors = await repository.GetActiveCollectorsAsync(ct);
            var collectorMap = collectors.ToDictionary(c => c.Id);
            var activeIds = collectors.Select(c => c.Id).ToHashSet();

            var currentEntities = await repository.GetActiveAssignmentsAsync(request.LineOfBusinessId, request.BranchId, ct);
            var currentByAccount = currentEntities.ToDictionary(x => x.AccountId);
            var views = currentEntities.ToDictionary(x => x.AccountId, x => new CurrentAssignmentView(
                x.Id, x.AccountId, x.DebtCollectorId, x.Source, x.DaySlabCode,
                OverdueAgeCalculator.PeriodIndex(x.DemandPeriodYear, x.DemandPeriodMonth)));
            var load = await repository.GetActiveLoadByCollectorAsync(ct);

            var decisions = Engine.Decide(accounts, snapshot, rules, views, activeIds, load);
            var releases = period.IsFullyCompleted
                ? Engine.DecideReleases(views.Values, accounts.Select(a => a.AccountId).ToHashSet(),
                    OverdueAgeCalculator.PeriodIndex(period.Year, period.Month))
                : Array.Empty<ReleaseDecision>();

            var isRetry = run is not null;
            run ??= new DebtCollectorAssignmentRun();
            Fill(run, request, period, snapshot.Version, key, now, today);
            SetCounts(run, accounts.Count, decisions, releases.Count);
            run.Status = run.Unassigned > 0 ? AssignmentRunStatus.CompletedWithExceptions : AssignmentRunStatus.Completed;

            if (request.DryRun)
            {
                run.CompletedAtUtc = clock.UtcNow;
                var shown = decisions
                    .OrderBy(d => d.Action == AssignmentAction.Unchanged)
                    .Take(opt.DryRunDecisionLimit)
                    .Select(d => d.ToResponse(collectorMap)).ToList();
                return new AssignmentRunResultResponse(run.ToResponse(dryRun: true), shown);
            }

            // Register the run first (own commit) so the unique key blocks a concurrent duplicate (R5.9).
            var finalStatus = run.Status;
            run.Status = AssignmentRunStatus.Running;
            if (isRetry)
                await repository.SaveChangesAsync(ct);
            else if (!await repository.TryAddRunAsync(run, ct))
                return new AssignmentRunResultResponse((await repository.GetRunByKeyAsync(key, ct) ?? run).ToResponse(), new());

            try
            {
                await using var tx = await repository.BeginTransactionAsync(ct);
                await ApplyAsync(run, request.ActorId, now, period, snapshot.Version, decisions, releases,
                    currentByAccount, Math.Max(100, opt.BatchSize), ct);
                run.Status = finalStatus;
                run.CompletedAtUtc = clock.UtcNow;
                await repository.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Debt collector assignment run {RunId} failed (correlation {CorrelationId}).",
                    run.Id, request.CorrelationId);
                await repository.MarkRunFailedAsync(run.Id,
                    "Assignment run failed. See the server log for the correlation id.", ct);
                throw;
            }

            var elapsed = clock.UtcNow - now;
            if (elapsed.TotalMinutes > opt.SlowRunWarnMinutes)
                logger.LogWarning("Assignment run {RunId} took {Minutes:F1} min; reports are due by next afternoon.",
                    run.Id, elapsed.TotalMinutes);

            return new AssignmentRunResultResponse(run.ToResponse(), new());
        }

        private static void Fill(DebtCollectorAssignmentRun run, StartAssignmentRunCommand request,
            DemandPeriodRef period, int bucketVersion, string key, DateTime now, DateOnly asOf)
        {
            run.IdempotencyKey = key;
            run.Trigger = request.Trigger;
            run.LineOfBusinessId = request.LineOfBusinessId;
            run.BranchId = request.BranchId;
            run.PeriodYear = period.Year;
            run.PeriodMonth = period.Month;
            run.AsOfDate = asOf;
            run.DemandSourceKey = period.SourceKey;
            run.BucketConfigVersion = bucketVersion;
            run.ActorId = request.ActorId;
            run.CorrelationId = request.CorrelationId;
            run.StartedAtUtc = now;
            run.CompletedAtUtc = null;
            run.FailureReason = null;
        }

        private static void SetCounts(DebtCollectorAssignmentRun run, int evaluated,
            IReadOnlyList<AllocationDecision> decisions, int released)
        {
            run.Evaluated = evaluated;
            run.Assigned = decisions.Count(d => d.Action == AssignmentAction.Assigned);
            run.Reassigned = decisions.Count(d => d.Action == AssignmentAction.Reassigned);
            run.Unchanged = decisions.Count(d => d.Action == AssignmentAction.Unchanged);
            run.Unassigned = decisions.Count(d => d.Action == AssignmentAction.Unassigned);
            run.Released = released;
        }

        private async Task ApplyAsync(
            DebtCollectorAssignmentRun run, string actor, DateTime now, DemandPeriodRef period, int bucketVersion,
            IReadOnlyList<AllocationDecision> decisions, IReadOnlyList<ReleaseDecision> releases,
            IReadOnlyDictionary<Guid, DebtCollectorAssignment> currentByAccount, int batchSize, CancellationToken ct)
        {
            var pending = 0;
            async Task FlushAsync(bool force = false)
            {
                if (pending >= batchSize || (force && pending > 0))
                {
                    await repository.SaveChangesAsync(ct);
                    pending = 0;
                }
            }

            // Phase 1: close old assignments and refresh unchanged ones. Saved before any insert so the
            // unique filtered index never sees two Active rows for one account.
            foreach (var d in decisions)
            {
                if (d.PreviousAssignmentId is null) continue;
                var old = currentByAccount[d.Account.AccountId];
                switch (d.Action)
                {
                    case AssignmentAction.Reassigned:
                        old.Status = AssignmentStatus.Superseded; old.ReleasedAtUtc = now; break;
                    case AssignmentAction.Unassigned:
                        old.Status = AssignmentStatus.Released; old.ReleasedAtUtc = now; break;
                    case AssignmentAction.Unchanged:
                        Refresh(old, d, period); break;
                }
                pending++;
                await FlushAsync();
            }

            foreach (var r in releases)
            {
                var old = currentByAccount[r.AccountId];
                old.Status = AssignmentStatus.Released;
                old.ReleasedAtUtc = now;
                repository.AddHistory(History(run.Id, actor, now, old.Id, r.AccountId, r.DebtCollectorId, null,
                    AssignmentAction.Released, AssignmentReasonCodes.NoLongerOverdue, old.DaySlabCode, old.OverdueDays));
                pending += 2;
                await FlushAsync();
            }
            await FlushAsync(force: true);

            // Phase 2: new assignments and history rows.
            foreach (var d in decisions)
            {
                switch (d.Action)
                {
                    case AssignmentAction.Assigned:
                    case AssignmentAction.Reassigned:
                        var a = new DebtCollectorAssignment
                        {
                            AccountId = d.Account.AccountId, CustomerId = d.Account.CustomerId,
                            BranchId = d.Account.BranchId, LineOfBusinessId = d.Account.LineOfBusinessId,
                            DebtCollectorId = d.DebtCollectorId!.Value, DaySlabCode = d.DaySlabCode!,
                            Severity = d.Severity!.Value, OverdueDays = d.Account.OverdueDays,
                            OverdueAmount = d.Account.OverdueAmount, DemandPeriodYear = period.Year,
                            DemandPeriodMonth = period.Month, Status = AssignmentStatus.Active,
                            Source = AssignmentSource.Auto, RuleId = d.RuleId, AssignmentRunId = run.Id,
                            BucketConfigVersion = bucketVersion, AssignedAtUtc = now, AssignedBy = actor,
                        };
                        repository.AddAssignment(a);
                        repository.AddHistory(History(run.Id, actor, now, a.Id, a.AccountId,
                            d.PreviousDebtCollectorId, a.DebtCollectorId, d.Action, d.ReasonCode, a.DaySlabCode, a.OverdueDays));
                        pending += 2;
                        break;
                    case AssignmentAction.Unassigned:
                        repository.AddHistory(History(run.Id, actor, now, null, d.Account.AccountId,
                            d.PreviousDebtCollectorId, null, AssignmentAction.Unassigned, d.ReasonCode,
                            d.DaySlabCode, d.Account.OverdueDays));
                        pending++;
                        break;
                }
                await FlushAsync();
            }
            await FlushAsync(force: true);
        }

        private static void Refresh(DebtCollectorAssignment a, AllocationDecision d, DemandPeriodRef period)
        {
            if (d.DaySlabCode is null || d.Severity is null || d.ConfigVersion is null) return;
            a.DaySlabCode = d.DaySlabCode;
            a.Severity = d.Severity.Value;
            a.OverdueDays = d.Account.OverdueDays;
            a.OverdueAmount = d.Account.OverdueAmount;
            a.DemandPeriodYear = period.Year;
            a.DemandPeriodMonth = period.Month;
            a.BucketConfigVersion = d.ConfigVersion.Value;
        }

        private static DebtCollectorAssignmentHistory History(
            Guid runId, string actor, DateTime now, Guid? assignmentId, Guid accountId,
            Guid? previous, Guid? next, AssignmentAction action, string reason, string? slab, int? days) => new()
        {
            RunId = runId, ActorId = actor, OccurredAtUtc = now, AssignmentId = assignmentId, AccountId = accountId,
            PreviousDebtCollectorId = previous, NewDebtCollectorId = next, Action = action,
            Source = AssignmentSource.Auto, ReasonCode = reason, DaySlabCode = slab, OverdueDays = days,
        };
    }
    ```
  - [ ] 8.6 CREATE `Finnova.Service/DebtCollection/DebtCollectorAutoAssignmentWorker.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.DebtCollection.Commands;
    using Finnova.Service.DemandProcessing.Ports;
    using MediatR;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.DebtCollection;

    /// <summary>
    /// Polls for the latest completed Demand period of each LOB and starts one assignment run per
    /// Demand revision set (Assumption A12). Safe with several instances: the run key is unique.
    /// </summary>
    public sealed class DebtCollectorAutoAssignmentWorker(
        IServiceScopeFactory scopes,
        IOptions<DebtCollectionOptions> options,
        ILogger<DebtCollectorAutoAssignmentWorker> logger) : BackgroundService
    {
        public const string SystemActor = "system:auto-assignment";

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var opt = options.Value;
            if (!opt.Enabled)
            {
                logger.LogInformation("Debt collector auto-assignment worker is disabled.");
                return;
            }

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(30, opt.PollIntervalSeconds)));
            try
            {
                do { await PollOnceAsync(stoppingToken); }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        }

        public async Task PollOnceAsync(CancellationToken ct)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var source = scope.ServiceProvider.GetRequiredService<IOverdueAccountSource>();
                var repository = scope.ServiceProvider.GetRequiredService<IDebtCollectionRepository>();
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

                var clock = scope.ServiceProvider.GetRequiredService<IClock>();
                var local = TimeZoneInfo.ConvertTimeFromUtc(clock.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));
                var today = DateOnly.FromDateTime(local);
                var startAfter = TimeOnly.TryParse(options.Value.StartAfterLocalTime, out var t) ? t : new TimeOnly(1, 0);
                if (TimeOnly.FromDateTime(local) < startAfter) return;   // too early in the day

                foreach (var period in await source.ListLatestCompletedPerLobAsync(ct))
                {
                    if (period.RunDate >= today) continue;   // wait for the day after the Demand Run Date
                    var key = period.IdempotencyKey;
                    var existing = await repository.GetRunByKeyAsync(key, ct);
                    if (existing is { Status: AssignmentRunStatus.Completed or AssignmentRunStatus.CompletedWithExceptions })
                        continue;

                    try
                    {
                        await mediator.Send(new StartAssignmentRunCommand(
                            period.LineOfBusinessId, period.Year, period.Month, null, false, key,
                            AssignmentRunTrigger.Scheduler, SystemActor, Guid.NewGuid().ToString("N")), ct);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogError(ex, "Auto-assignment run failed for LOB {Lob} period {Year}-{Month}.",
                            period.LineOfBusinessId, period.Year, period.Month);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Debt collector auto-assignment poll failed.");
            }
        }
    }
    ```
  - [ ] 8.7 MODIFY `Finnova.Service/DependencyInjection.cs`. Add this using at the top: `using Finnova.Service.DebtCollection;`. Insert in `AddFinnovaServices` next to the other scoped registrations (for example after `services.AddScoped<IAssetCodeGenerator, AssetCodeGenerator>();`):
    ```csharp
    services.AddScoped<AllocationRuleGuard>();
    ```

- [ ] 9. Backend authorization, controller, middleware, gateway, host wiring
  - [ ] 9.1 MODIFY `Finnova.Service/Authorization/ProgramAccessPolicyNames.cs`. Insert after the aging bucket constants (or after `CourtModify`):
    ```csharp
    public const string DebtCollectorRuleQuery = "ProgramAccess.DebtCollectorAllocationRule.Query";
    public const string DebtCollectorRuleAdd = "ProgramAccess.DebtCollectorAllocationRule.Add";
    public const string DebtCollectorRuleModify = "ProgramAccess.DebtCollectorAllocationRule.Modify";
    public const string DebtCollectorAssignmentQuery = "ProgramAccess.DebtCollectorAssignment.Query";
    public const string DebtCollectorAssignmentAdd = "ProgramAccess.DebtCollectorAssignment.Add";
    ```
  - [ ] 9.2 MODIFY `Finnova.Service/Authorization/ProgramAccessCatalog.cs`
    - After the aging bucket requirement fields add:
    ```csharp
    public static readonly ProgramAccessRequirement DebtCollectorRuleQuery = Create("DebtCollectorAllocationRule", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement DebtCollectorRuleAdd = Create("DebtCollectorAllocationRule", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement DebtCollectorRuleModify = Create("DebtCollectorAllocationRule", ProgramAccessAction.Modify);
    public static readonly ProgramAccessRequirement DebtCollectorAssignmentQuery = Create("DebtCollectorAssignment", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement DebtCollectorAssignmentAdd = Create("DebtCollectorAssignment", ProgramAccessAction.Add);
    ```
    - In `Policies()` add after the aging bucket yields:
    ```csharp
    yield return (ProgramAccessPolicyNames.DebtCollectorRuleQuery, DebtCollectorRuleQuery);
    yield return (ProgramAccessPolicyNames.DebtCollectorRuleAdd, DebtCollectorRuleAdd);
    yield return (ProgramAccessPolicyNames.DebtCollectorRuleModify, DebtCollectorRuleModify);
    yield return (ProgramAccessPolicyNames.DebtCollectorAssignmentQuery, DebtCollectorAssignmentQuery);
    yield return (ProgramAccessPolicyNames.DebtCollectorAssignmentAdd, DebtCollectorAssignmentAdd);
    ```
  - [ ] 9.3 CREATE `Finnova.SystemAdminService/Controllers/DebtCollectorAssignmentController.cs`
    ```csharp
    using System.Security.Claims;
    using Finnova.Models.Contracts.Common;
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Enums;
    using Finnova.Service.Authorization;
    using Finnova.Service.DebtCollection.Commands;
    using Finnova.Service.DebtCollection.Queries;
    using MediatR;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    namespace Finnova.SystemAdminService.Controllers;

    /// <summary>Debt Collector allocation rules, assignment runs, and assignments (Epic FINNOVA-29).</summary>
    [ApiController]
    [Route("api/debt-collector-assignment")]
    public class DebtCollectorAssignmentController(IMediator mediator) : ControllerBase
    {
        // ---- references ----
        [HttpGet("references")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleQuery)]
        public async Task<ActionResult<DebtCollectionReferencesResponse>> GetReferences([FromQuery] Guid? lineOfBusinessId)
            => Ok(await mediator.Send(new GetAllocationReferencesQuery(lineOfBusinessId)));

        // ---- rules ----
        [HttpGet("rules")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleQuery)]
        public async Task<ActionResult<PaginatedResponse<AllocationRuleResponse>>> GetRules(
            [FromQuery] Guid? debtCollectorId, [FromQuery] string? daySlabCode, [FromQuery] Guid? branchId,
            [FromQuery] Guid? lineOfBusinessId, [FromQuery] bool? isActive,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
            => Ok(await mediator.Send(new GetRulesPagedQuery(
                debtCollectorId, daySlabCode, branchId, lineOfBusinessId, isActive, page, pageSize)));

        [HttpGet("rules/{id:guid}")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleQuery)]
        public async Task<ActionResult<AllocationRuleResponse>> GetRule(Guid id)
            => Ok(await mediator.Send(new GetAllocationRuleByIdQuery(id)));

        [HttpGet("rules/{id:guid}/audit")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleQuery)]
        public async Task<ActionResult<List<AllocationRuleAuditResponse>>> GetRuleAudit(Guid id)
            => Ok(await mediator.Send(new GetAllocationRuleAuditQuery(id)));

        [HttpPost("rules")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleAdd)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<AllocationRuleResponse>> CreateRule([FromBody] CreateAllocationRuleRequest r)
        {
            var result = await mediator.Send(new CreateAllocationRuleCommand(
                r.Code, r.DebtCollectorId, r.DaySlabCode, r.Severity, r.LineOfBusinessId, r.BranchId,
                r.Priority, r.MaxActiveAccounts, r.IsActive, GetActor()));
            return CreatedAtAction(nameof(GetRule), new { id = result.Id }, result);
        }

        [HttpPut("rules/{id:guid}")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleModify)]
        public async Task<ActionResult<AllocationRuleResponse>> UpdateRule(Guid id, [FromBody] UpdateAllocationRuleRequest r)
            => Ok(await mediator.Send(new UpdateAllocationRuleCommand(
                id, r.DebtCollectorId, r.DaySlabCode, r.Severity, r.LineOfBusinessId, r.BranchId,
                r.Priority, r.MaxActiveAccounts, r.IsActive, GetActor())));

        [HttpPost("rules/{id:guid}/activate")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleModify)]
        public async Task<ActionResult<AllocationRuleResponse>> Activate(Guid id)
            => Ok(await mediator.Send(new SetAllocationRuleActiveCommand(id, true, GetActor())));

        [HttpPost("rules/{id:guid}/deactivate")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRuleModify)]
        public async Task<ActionResult<AllocationRuleResponse>> Deactivate(Guid id)
            => Ok(await mediator.Send(new SetAllocationRuleActiveCommand(id, false, GetActor())));

        // ---- runs ----
        /// <summary>Start (or dry-run) an assignment run. Repeating the same Idempotency-Key returns the stored run.</summary>
        [HttpPost("runs")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentAdd)]
        public async Task<ActionResult<AssignmentRunResultResponse>> StartRun(
            [FromBody] StartAssignmentRunRequest r,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
            => Ok(await mediator.Send(new StartAssignmentRunCommand(
                r.LineOfBusinessId, r.PeriodYear, r.PeriodMonth, r.BranchId, r.DryRun,
                string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
                AssignmentRunTrigger.Manual, GetActor(), HttpContext.TraceIdentifier)));

        [HttpGet("runs")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentQuery)]
        public async Task<ActionResult<PaginatedResponse<AssignmentRunResponse>>> GetRuns(
            [FromQuery] Guid? lineOfBusinessId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
            => Ok(await mediator.Send(new SearchRunsQuery(lineOfBusinessId, page, pageSize)));

        [HttpGet("runs/{id:guid}")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentQuery)]
        public async Task<ActionResult<AssignmentRunDetailResponse>> GetRun(Guid id)
            => Ok(await mediator.Send(new GetRunDetailQuery(id)));

        // ---- assignments ----
        [HttpGet("assignments")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentQuery)]
        public async Task<ActionResult<PaginatedResponse<AssignmentResponse>>> GetAssignments(
            [FromQuery] Guid? debtCollectorId, [FromQuery] Guid? branchId, [FromQuery] Guid? lineOfBusinessId,
            [FromQuery] string? daySlabCode, [FromQuery] AssignmentStatus? status, [FromQuery] AssignmentSource? source,
            [FromQuery] Guid? accountId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
            => Ok(await mediator.Send(new SearchAssignmentsQuery(
                debtCollectorId, branchId, lineOfBusinessId, daySlabCode, status, source, accountId, page, pageSize)));

        [HttpGet("assignments/history/{accountId:guid}")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorAssignmentQuery)]
        public async Task<ActionResult<List<AssignmentHistoryResponse>>> GetHistory(Guid accountId)
            => Ok(await mediator.Send(new GetAssignmentHistoryQuery(accountId)));

        private string GetActor()
            => User.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? User.FindFirstValue("sub")
               ?? User.FindFirstValue(ClaimTypes.Name)
               ?? User.Identity?.Name
               ?? string.Empty;
    }
    ```
  - [ ] 9.4 MODIFY `Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs`
    - After the `fallbackAgingCode` line (added by the aging bucket spec) insert:
    ```csharp
    var isDebtCollection = ctx.Request.Path.StartsWithSegments("/api/debt-collector-assignment", StringComparison.OrdinalIgnoreCase);
    var validationDcaCode = isDebtCollection ? "ERR-DCA-400" : validationAgingCode;
    var fallbackDcaCode = isDebtCollection ? "ERR-DCA-500" : fallbackAgingCode;
    ```
    - Before the comment `// ---- shared: validation failures and unhandled fallback (path-scoped code) ----` insert:
    ```csharp
                // ---- Debt Collector assignment (typed, no message sniffing) ----
                DebtCollectionNotFoundException => (404, "ERR-DCA-404", ex.Message),
                DebtCollectionConflictException => (409, "ERR-DCA-409", ex.Message),
                DebtCollectionValidationException => (400, "ERR-DCA-400", ex.Message),
    ```
    - In the last two switch arms replace `validationAgingCode` with `validationDcaCode` and `fallbackAgingCode` with `fallbackDcaCode`.
  - [ ] 9.5 MODIFY `Finnova.ApiGateway/appsettings.json`. Insert in `ReverseProxy:Routes`, before `"ua-route"`:
    ```json
          "ua-debt-collector-assignment-alias-route": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/debt-collector-assignment/{**catch-all}" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
          "ua-debt-collector-assignment-alias-root": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/debt-collector-assignment" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
    ```
  - [ ] 9.6 MODIFY `Finnova.SystemAdminService/Program.cs`. Insert before `// Health checks`:
    ```csharp
    // Debt Collector auto-assignment: options and the polling worker (disable with DebtCollection:AutoAssignment:Enabled=false).
    builder.Services.Configure<Finnova.Service.DebtCollection.DebtCollectionOptions>(
        builder.Configuration.GetSection(Finnova.Service.DebtCollection.DebtCollectionOptions.SectionName));
    builder.Services.AddHostedService<Finnova.Service.DebtCollection.DebtCollectorAutoAssignmentWorker>();
    ```
  - [ ] 9.7 MODIFY `Finnova.SystemAdminService/appsettings.json`. Add this section next to `"IdentityVerification"`:
    ```json
      "DebtCollection": {
        "AutoAssignment": {
          "Enabled": true,
          "PollIntervalSeconds": 300,
          "StaleRunMinutes": 30,
          "BatchSize": 1000,
          "DryRunDecisionLimit": 500,
          "StartAfterLocalTime": "01:00",
          "SlowRunWarnMinutes": 30
        }
      },
    ```
    For integration tests that boot this host with `WebApplicationFactory`, set `DebtCollection:AutoAssignment:Enabled` to `false` in the factory's configuration so the worker does not poll the test database.

- [ ] 10. Backend tests (`Finnova.Tests`)
  - [ ] 10.1 CREATE `Finnova.Tests/Unit/OverdueAgeCalculatorTests.cs`
    ```csharp
    using Finnova.Models.Domain.ValueObjects;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class OverdueAgeCalculatorTests
    {
        private static readonly DateOnly AsOf = new(2026, 12, 2);        // the day after the Demand Run Date
        private static readonly DateOnly CurrentRun = new(2026, 12, 1);
        private static readonly int Idx = OverdueAgeCalculator.PeriodIndex(2026, 12);

        [Fact]
        public void NoEarlierArrears_CountsFromCurrentDemandRunDate()
            => Assert.Equal(1, OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, new Dictionary<int, DateOnly>(), AsOf));

        [Fact]
        public void UnbrokenChain_CountsFromOldestDemandRunDate()
        {
            var earlier = new Dictionary<int, DateOnly> { [Idx - 1] = new(2026, 11, 1), [Idx - 2] = new(2026, 10, 1) };
            Assert.Equal(AsOf.DayNumber - new DateOnly(2026, 10, 1).DayNumber,
                OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, earlier, AsOf));
        }

        [Fact]
        public void BrokenChain_StopsAtTheGap()
        {
            var earlier = new Dictionary<int, DateOnly> { [Idx - 1] = new(2026, 11, 1), [Idx - 3] = new(2026, 9, 1) };
            Assert.Equal(AsOf.DayNumber - new DateOnly(2026, 11, 1).DayNumber,
                OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, earlier, AsOf));
        }

        [Fact]
        public void LookBackIsLimited()
        {
            var earlier = Enumerable.Range(1, 100).ToDictionary(i => Idx - i, i => new DateOnly(2026, 12, 1).AddMonths(-i));
            var expected = AsOf.DayNumber - new DateOnly(2026, 12, 1).AddMonths(-OverdueAgeCalculator.LookBackPeriods).DayNumber;
            Assert.Equal(expected, OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, earlier, AsOf));
        }

        [Fact]
        public void AsOfBeforeRunDate_IsZero()
            => Assert.Equal(0, OverdueAgeCalculator.ComputeDays(Idx, CurrentRun, new Dictionary<int, DateOnly>(), new DateOnly(2026, 11, 30)));
    }
    ```

  - [ ] 10.2 CREATE `Finnova.Tests/Unit/DebtCollectorAllocationEngineTests.cs`
    ```csharp
    using FsCheck;
    using FsCheck.Xunit;
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Service.AgingBucket.Resolution;
    using Finnova.Service.DebtCollection.Engine;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class DebtCollectorAllocationEngineTests
    {
        private static readonly DebtCollectorAllocationEngine Engine = new();
        private static readonly Guid Lob = new(1, 0, 0, new byte[8]);
        private static readonly Guid BranchA = new(2, 0, 0, new byte[8]);
        private static readonly Guid BranchB = new(3, 0, 0, new byte[8]);
        private static readonly Guid C1 = new(11, 0, 0, new byte[8]);
        private static readonly Guid C2 = new(12, 0, 0, new byte[8]);
        private static readonly Guid C3 = new(13, 0, 0, new byte[8]);
        private static readonly IReadOnlyDictionary<Guid, CurrentAssignmentView> NoCurrent = new Dictionary<Guid, CurrentAssignmentView>();
        private static readonly IReadOnlyDictionary<Guid, int> NoLoad = new Dictionary<Guid, int>();

        private static AgingBucketSnapshot Snapshot() => AgingBucketSnapshot.From(new AgingBucketConfig
        {
            VersionNumber = 1, IsCurrent = true,
            DaySlabs =
            {
                new AgingDaySlab { Code = "B1", FromDay = 0, ToDay = 30, Category = BucketCategory.Dlinq },
                new AgingDaySlab { Code = "B2", FromDay = 31, ToDay = 90, Category = BucketCategory.Dlinq },
                new AgingDaySlab { Code = "B3", FromDay = 91, ToDay = 999, Category = BucketCategory.Legal },
            },
            ValueSlabs =
            {
                new AgingValueSlab { Severity = ValueSeverity.Low, FromValue = 0, ToValue = 10_000 },
                new AgingValueSlab { Severity = ValueSeverity.Medium, FromValue = 10_001, ToValue = 50_000 },
                new AgingValueSlab { Severity = ValueSeverity.High, FromValue = 50_001, ToValue = 200_000 },
                new AgingValueSlab { Severity = ValueSeverity.VeryHigh, FromValue = 200_001, ToValue = null },
            },
        });

        private static OverdueAccount Account(int n, int days = 10, decimal amount = 5_000m, Guid? branch = null) =>
            new(new Guid(100 + n, 0, 0, new byte[8]), Guid.Empty, branch ?? BranchA, Lob, days, amount, 2026, 12);

        private static AllocationRuleView Rule(string code, Guid collector, string slab = "B1", ValueSeverity? sev = null,
            Guid? branch = null, Guid? lob = null, int priority = 100, int? cap = null) =>
            new(Guid.NewGuid(), code, collector, slab, sev, lob, branch, priority, cap);

        private static IReadOnlyList<AllocationDecision> Run(
            IReadOnlyList<OverdueAccount> accounts, IReadOnlyList<AllocationRuleView> rules,
            IReadOnlyDictionary<Guid, CurrentAssignmentView>? current = null,
            IReadOnlyDictionary<Guid, int>? load = null, params Guid[] active) =>
            Engine.Decide(accounts, Snapshot(), rules, current ?? NoCurrent,
                (active.Length == 0 ? new[] { C1, C2, C3 } : active).ToHashSet(), load ?? NoLoad);

        [Fact]
        public void NoMatchingRule_IsUnassigned()
        {
            var d = Assert.Single(Run(new[] { Account(1) }, new[] { Rule("R1", C1, slab: "B2") }));
            Assert.Equal(AssignmentAction.Unassigned, d.Action);
            Assert.Equal(AssignmentReasonCodes.NoMatchingRule, d.ReasonCode);
        }

        [Fact]
        public void MoreSpecificRule_BeatsGeneralPool()
        {
            var rules = new[] { Rule("GEN", C1), Rule("BR", C2, branch: BranchA) };
            var d = Assert.Single(Run(new[] { Account(1) }, rules));
            Assert.Equal(C2, d.DebtCollectorId);
        }

        [Fact]
        public void SeverityRule_OnlyMatchesItsSeverity()
        {
            var rules = new[] { Rule("HI", C1, sev: ValueSeverity.High) };
            Assert.Equal(AssignmentAction.Unassigned, Run(new[] { Account(1, amount: 5_000m) }, rules)[0].Action);
            Assert.Equal(C1, Run(new[] { Account(1, amount: 60_000m) }, rules)[0].DebtCollectorId);
        }

        [Fact]
        public void PoolIsBalancedByLoad()
        {
            var rules = new[] { Rule("R1", C1), Rule("R2", C2) };
            var decisions = Run(Enumerable.Range(1, 6).Select(i => Account(i)).ToList(), rules);
            Assert.Equal(3, decisions.Count(d => d.DebtCollectorId == C1));
            Assert.Equal(3, decisions.Count(d => d.DebtCollectorId == C2));
        }

        [Fact]
        public void ExistingLoad_IsRespected()
        {
            var rules = new[] { Rule("R1", C1), Rule("R2", C2) };
            var d = Assert.Single(Run(new[] { Account(1) }, rules, load: new Dictionary<Guid, int> { [C1] = 5 }));
            Assert.Equal(C2, d.DebtCollectorId);
        }

        [Fact]
        public void Capacity_IsNeverExceeded_AndOverflowIsUnassigned()
        {
            var rules = new[] { Rule("R1", C1, cap: 2) };
            var decisions = Run(Enumerable.Range(1, 4).Select(i => Account(i)).ToList(), rules);
            Assert.Equal(2, decisions.Count(d => d.Action == AssignmentAction.Assigned));
            Assert.Equal(2, decisions.Count(d => d.ReasonCode == AssignmentReasonCodes.CapacityExhausted));
        }

        [Fact]
        public void InactiveCollector_IsSkipped()
        {
            var rules = new[] { Rule("R1", C1), Rule("R2", C2) };
            var d = Assert.Single(Run(new[] { Account(1) }, rules, active: new[] { C2 }));
            Assert.Equal(C2, d.DebtCollectorId);
        }

        [Fact]
        public void SameSlabAndCollectorInPool_IsSticky()
        {
            var a = Account(1);
            var rules = new[] { Rule("R1", C1), Rule("R2", C2) };
            var current = new Dictionary<Guid, CurrentAssignmentView>
            {
                [a.AccountId] = new(Guid.NewGuid(), a.AccountId, C2, AssignmentSource.Auto, "B1", 0),
            };
            var d = Assert.Single(Run(new[] { a }, rules, current));
            Assert.Equal(AssignmentAction.Unchanged, d.Action);
            Assert.Equal(AssignmentReasonCodes.Sticky, d.ReasonCode);
        }

        [Fact]
        public void BucketChange_Reassigns()
        {
            var a = Account(1, days: 45);                                  // now B2
            var rules = new[] { Rule("R1", C1), Rule("R2", C2, slab: "B2") };
            var current = new Dictionary<Guid, CurrentAssignmentView>
            {
                [a.AccountId] = new(Guid.NewGuid(), a.AccountId, C1, AssignmentSource.Auto, "B1", 0),
            };
            var d = Assert.Single(Run(new[] { a }, rules, current));
            Assert.Equal(AssignmentAction.Reassigned, d.Action);
            Assert.Equal(C2, d.DebtCollectorId);
            Assert.Equal(C1, d.PreviousDebtCollectorId);
            Assert.Equal(AssignmentReasonCodes.BucketChanged, d.ReasonCode);
        }

        [Fact]
        public void ManualAssignment_IsLocked_UnlessCollectorInactive()
        {
            var a = Account(1);
            var rules = new[] { Rule("R1", C1) };
            var current = new Dictionary<Guid, CurrentAssignmentView>
            {
                [a.AccountId] = new(Guid.NewGuid(), a.AccountId, C3, AssignmentSource.Manual, "B1", 0),
            };

            var locked = Assert.Single(Run(new[] { a }, rules, current));                       // C3 active
            Assert.Equal(AssignmentReasonCodes.ManualLock, locked.ReasonCode);

            var moved = Assert.Single(Run(new[] { a }, rules, current, active: new[] { C1 }));   // C3 inactive
            Assert.Equal(AssignmentAction.Reassigned, moved.Action);
            Assert.Equal(AssignmentReasonCodes.CollectorInactive, moved.ReasonCode);
        }

        [Fact]
        public void Unassign_OfExistingAssignment_CarriesPreviousAssignmentId()
        {
            var a = Account(1);
            var current = new Dictionary<Guid, CurrentAssignmentView>
            {
                [a.AccountId] = new(Guid.NewGuid(), a.AccountId, C1, AssignmentSource.Auto, "B1", 0),
            };
            var d = Assert.Single(Run(new[] { a }, Array.Empty<AllocationRuleView>(), current));
            Assert.Equal(AssignmentAction.Unassigned, d.Action);
            Assert.Equal(current[a.AccountId].AssignmentId, d.PreviousAssignmentId);
        }

        [Fact]
        public void Releases_OnlyForOverdueGoneAssignmentsOfOlderOrSamePeriod()
        {
            var gone = new CurrentAssignmentView(Guid.NewGuid(), Guid.NewGuid(), C1, AssignmentSource.Auto, "B1", 100);
            var still = new CurrentAssignmentView(Guid.NewGuid(), Guid.NewGuid(), C1, AssignmentSource.Auto, "B1", 100);
            var newer = new CurrentAssignmentView(Guid.NewGuid(), Guid.NewGuid(), C1, AssignmentSource.Auto, "B1", 101);

            var releases = Engine.DecideReleases(new[] { gone, still, newer },
                new HashSet<Guid> { still.AccountId }, runPeriodIndex: 100);

            Assert.Equal(gone.AccountId, Assert.Single(releases).AccountId);
        }

        // ---------- properties ----------
        private static (List<OverdueAccount> Accounts, List<AllocationRuleView> Rules, HashSet<Guid> Active) Scenario(int seed)
        {
            var rnd = new Random(seed);
            var collectors = new[] { C1, C2, C3 };
            var branches = new[] { BranchA, BranchB, new Guid(4, 0, 0, new byte[8]) };
            var slabs = new[] { "B1", "B2", "B3" };
            var severities = new ValueSeverity?[] { null, ValueSeverity.Low, ValueSeverity.Medium, ValueSeverity.High, ValueSeverity.VeryHigh };

            var rules = Enumerable.Range(0, 6).Select(i => new AllocationRuleView(
                Guid.NewGuid(), $"R{i}", collectors[rnd.Next(3)], slabs[rnd.Next(3)], severities[rnd.Next(severities.Length)],
                rnd.Next(2) == 0 ? null : Lob, rnd.Next(2) == 0 ? null : branches[rnd.Next(3)],
                rnd.Next(1, 6), rnd.Next(2) == 0 ? null : rnd.Next(1, 7))).ToList();

            var accounts = Enumerable.Range(0, 40).Select(i => new OverdueAccount(
                new Guid(1000 + i, 0, 0, new byte[8]), Guid.Empty, branches[rnd.Next(3)], Lob,
                rnd.Next(1, 400), rnd.Next(100, 300_000), 2026, 12)).ToList();

            var active = collectors.Where(_ => rnd.Next(5) != 0).ToHashSet();
            return (accounts, rules, active);
        }

        // Feature: debt-collector-auto-assignment, Property 1: criteria, capacity, determinism, idempotence.
        [Property(MaxTest = 100)]
        public Property Engine_Satisfies_Criteria_Capacity_Determinism_And_Idempotence(int seed)
        {
            var (accounts, rules, active) = Scenario(seed);
            var snapshot = Snapshot();
            var first = Engine.Decide(accounts, snapshot, rules, NoCurrent, active, NoLoad);
            var again = Engine.Decide(accounts, snapshot, rules, NoCurrent, active, NoLoad);

            var deterministic = first.SequenceEqual(again);

            var byId = rules.ToDictionary(r => r.Id);
            var criteria = first.Where(d => d.Action == AssignmentAction.Assigned).All(d =>
            {
                var r = byId[d.RuleId!.Value];
                var c = snapshot.Classify(d.Account.OverdueDays, d.Account.OverdueAmount)!;
                return active.Contains(r.DebtCollectorId) && d.DebtCollectorId == r.DebtCollectorId
                    && r.DaySlabCode == c.DaySlabCode && (r.Severity is null || r.Severity == c.Severity)
                    && (r.LineOfBusinessId is null || r.LineOfBusinessId == d.Account.LineOfBusinessId)
                    && (r.BranchId is null || r.BranchId == d.Account.BranchId);
            });

            var running = new Dictionary<Guid, int>();
            var capacity = true;
            foreach (var d in first.Where(x => x.Action == AssignmentAction.Assigned))
            {
                var c = d.DebtCollectorId!.Value;
                running[c] = running.GetValueOrDefault(c) + 1;
                var cap = byId[d.RuleId!.Value].MaxActiveAccounts;
                if (cap is not null && running[c] > cap) capacity = false;
            }

            // Idempotence: feed the result back as current state; nothing may move.
            var current = first.Where(d => d.Action == AssignmentAction.Assigned).ToDictionary(
                d => d.Account.AccountId,
                d => new CurrentAssignmentView(Guid.NewGuid(), d.Account.AccountId, d.DebtCollectorId!.Value,
                    AssignmentSource.Auto, d.DaySlabCode!, OverdueAgeCalculator.PeriodIndex(2026, 12)));
            var second = Engine.Decide(accounts, snapshot, rules, current, active, running);
            var stable = second.All(d => d.Action is AssignmentAction.Unchanged or AssignmentAction.Unassigned);

            return (deterministic && criteria && capacity && stable).ToProperty();
        }
    }
    ```
  - [ ] 10.3 CREATE `Finnova.Tests/Unit/StartAssignmentRunHandlerTests.cs`
    ```csharp
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Finnova.Repository.Repositories;
    using Finnova.Service.DebtCollection;
    using Finnova.Service.DebtCollection.Commands;
    using Finnova.Service.DemandProcessing.Ports;
    using Finnova.Tests.Infrastructure;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Diagnostics;
    using Microsoft.Extensions.Logging.Abstractions;
    using Microsoft.Extensions.Options;
    using Moq;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class StartAssignmentRunHandlerTests
    {
        private static readonly Guid Lob = Guid.NewGuid();

        private sealed class FixedClock : IClock
        {
            public DateTime UtcNow { get; set; } = new(2026, 12, 5, 6, 0, 0, DateTimeKind.Utc);
        }

        private sealed class Host
        {
            public required FinnovaDbContext Db { get; init; }
            public required DebtCollectionRepository Repo { get; init; }
            public required Mock<IOverdueAccountSource> Source { get; init; }
            public required StartAssignmentRunCommandHandler Handler { get; init; }
            public required EntityMaster Collector { get; init; }
            public required List<OverdueAccount> Accounts { get; init; }
        }

        private static async Task<Host> NewHostAsync(int accountCount = 3)
        {
            var db = new FinnovaDbContext(new DbContextOptionsBuilder<FinnovaDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
            var repo = new DebtCollectionRepository(db);

            var collector = new EntityMaster { Code = "DC-01", Name = "Collector One", EntityType = EntityType.DebtCollector };
            db.Entities.Add(collector);
            await db.SaveChangesAsync();

            var aging = new InMemoryAgingBucketRepository();
            await aging.PublishAsync(new AgingBucketConfig
            {
                DaySlabs = { new AgingDaySlab { Code = "B1", FromDay = 0, ToDay = 999, Category = BucketCategory.Dlinq } },
                ValueSlabs =
                {
                    new AgingValueSlab { Severity = ValueSeverity.Low, FromValue = 0, ToValue = 10 },
                    new AgingValueSlab { Severity = ValueSeverity.Medium, FromValue = 11, ToValue = 20 },
                    new AgingValueSlab { Severity = ValueSeverity.High, FromValue = 21, ToValue = 30 },
                    new AgingValueSlab { Severity = ValueSeverity.VeryHigh, FromValue = 31, ToValue = null },
                },
            }, null, CancellationToken.None);

            await repo.AddRuleAsync(new DebtCollectorAllocationRule
            {
                Code = "R1", DebtCollectorId = collector.Id, DaySlabCode = "B1", CreatedBy = "t", UpdatedBy = "t",
            }, CancellationToken.None);

            var period = new DemandPeriodRef(Lob, 2026, 12, true, new[] { Guid.NewGuid() }, new DateOnly(2026, 12, 1));
            var accounts = Enumerable.Range(1, accountCount).Select(i => new OverdueAccount(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Lob, 20 + i, 1_000m, 2026, 12)).ToList();

            var source = new Mock<IOverdueAccountSource>();
            source.Setup(s => s.GetLatestCompletedAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(period);
            source.Setup(s => s.ReadAsync(period, null, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(accounts);

            var lob = new Mock<ILineOfBusinessReferencePort>();
            lob.Setup(p => p.ExistsActiveAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(true);
            var branch = new Mock<IBranchReferencePort>();

            var handler = new StartAssignmentRunCommandHandler(aging, source.Object, repo, lob.Object, branch.Object,
                new FixedClock(), Options.Create(new DebtCollectionOptions()),
                NullLogger<StartAssignmentRunCommandHandler>.Instance);

            return new Host { Db = db, Repo = repo, Source = source, Handler = handler, Collector = collector, Accounts = accounts };
        }

        private static StartAssignmentRunCommand Command(string? key = "k1", bool dryRun = false) =>
            new(Lob, null, null, null, dryRun, key, AssignmentRunTrigger.Manual, "admin-1", "corr-1");

        [Fact]
        public async Task Run_CreatesAssignmentsAndHistory()
        {
            var h = await NewHostAsync();
            var result = await h.Handler.Handle(Command(), CancellationToken.None);

            Assert.Equal("Completed", result.Run.Status);
            Assert.Equal(3, result.Run.Assigned);
            Assert.Equal(3, await h.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Active));
            Assert.Equal(3, await h.Db.DebtCollectorAssignmentHistory.CountAsync(x => x.Action == AssignmentAction.Assigned));
            Assert.All(h.Db.DebtCollectorAssignments, a => Assert.Equal(h.Collector.Id, a.DebtCollectorId));
        }

        [Fact]
        public async Task SameKey_ReturnsStoredRun_AndWritesNothingMore()
        {
            var h = await NewHostAsync();
            var first = await h.Handler.Handle(Command("same"), CancellationToken.None);
            var second = await h.Handler.Handle(Command("same"), CancellationToken.None);

            Assert.Equal(first.Run.Id, second.Run.Id);
            Assert.Equal(3, await h.Db.DebtCollectorAssignments.CountAsync());
            Assert.Equal(1, await h.Db.DebtCollectorAssignmentRuns.CountAsync());
        }

        [Fact]
        public async Task SecondRunWithNewKey_ChangesNothing()
        {
            var h = await NewHostAsync();
            await h.Handler.Handle(Command("a"), CancellationToken.None);
            var again = await h.Handler.Handle(Command("b"), CancellationToken.None);

            Assert.Equal(0, again.Run.Assigned);
            Assert.Equal(3, again.Run.Unchanged);
            Assert.Equal(3, await h.Db.DebtCollectorAssignments.CountAsync());
            Assert.Equal(3, await h.Db.DebtCollectorAssignmentHistory.CountAsync());
        }

        [Fact]
        public async Task DryRun_ReturnsDecisions_AndSavesNothing()
        {
            var h = await NewHostAsync();
            var result = await h.Handler.Handle(Command(dryRun: true), CancellationToken.None);

            Assert.True(result.Run.IsDryRun);
            Assert.Equal(3, result.Decisions.Count);
            Assert.Equal(0, await h.Db.DebtCollectorAssignments.CountAsync());
            Assert.Equal(0, await h.Db.DebtCollectorAssignmentRuns.CountAsync());
        }

        [Fact]
        public async Task AccountWithoutArrears_IsReleased()
        {
            var h = await NewHostAsync();
            await h.Handler.Handle(Command("a"), CancellationToken.None);

            var period = new DemandPeriodRef(Lob, 2026, 12, true, new[] { Guid.NewGuid() }, new DateOnly(2026, 12, 1));
            h.Source.Setup(s => s.GetLatestCompletedAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(period);
            h.Source.Setup(s => s.ReadAsync(period, null, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(h.Accounts.Skip(1).ToList());                       // first account cured

            var result = await h.Handler.Handle(Command("b"), CancellationToken.None);

            Assert.Equal(1, result.Run.Released);
            Assert.Equal(1, await h.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Released));
            Assert.Equal(1, await h.Db.DebtCollectorAssignmentHistory.CountAsync(x => x.Action == AssignmentAction.Released));
        }

        [Fact]
        public async Task PartiallyFailedDemandRun_DoesNotRelease()
        {
            var h = await NewHostAsync();
            await h.Handler.Handle(Command("a"), CancellationToken.None);

            var period = new DemandPeriodRef(Lob, 2026, 12, false, new[] { Guid.NewGuid() }, new DateOnly(2026, 12, 1));
            h.Source.Setup(s => s.GetLatestCompletedAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(period);
            h.Source.Setup(s => s.ReadAsync(period, null, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<OverdueAccount>());

            var result = await h.Handler.Handle(Command("b"), CancellationToken.None);

            Assert.Equal(0, result.Run.Released);
            Assert.Equal(3, await h.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Active));
        }

        [Fact]
        public async Task NoAgingConfiguration_IsConflict()
        {
            var h = await NewHostAsync();
            var handler = new StartAssignmentRunCommandHandler(new InMemoryAgingBucketRepository(), h.Source.Object, h.Repo,
                Mock.Of<ILineOfBusinessReferencePort>(p => p.ExistsActiveAsync(Lob, It.IsAny<CancellationToken>()) == Task.FromResult(true)),
                Mock.Of<IBranchReferencePort>(), new FixedClock(), Options.Create(new DebtCollectionOptions()),
                NullLogger<StartAssignmentRunCommandHandler>.Instance);

            await Assert.ThrowsAsync<DebtCollectionConflictException>(() => handler.Handle(Command(), CancellationToken.None));
        }
    }
    ```
    `InMemoryAgingBucketRepository` comes from the aging bucket spec (task 9.1 there).
  - [ ] 10.4 CREATE `Finnova.Tests/Unit/AllocationRuleHandlerTests.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Finnova.Repository.Repositories;
    using Finnova.Service.DebtCollection;
    using Finnova.Service.DebtCollection.Commands;
    using Finnova.Tests.Infrastructure;
    using Microsoft.EntityFrameworkCore;
    using Moq;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class AllocationRuleHandlerTests
    {
        private static async Task<(CreateAllocationRuleCommandHandler Handler, FinnovaDbContext Db, EntityMaster Collector, DebtCollectionRepository Repo)> NewAsync()
        {
            var db = new FinnovaDbContext(new DbContextOptionsBuilder<FinnovaDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            var collector = new EntityMaster { Code = "DC-01", Name = "Collector One", EntityType = EntityType.DebtCollector };
            db.Entities.Add(collector);
            await db.SaveChangesAsync();

            var aging = new InMemoryAgingBucketRepository();
            await aging.PublishAsync(new AgingBucketConfig
            {
                DaySlabs = { new AgingDaySlab { Code = "B1", FromDay = 0, ToDay = 30, Category = BucketCategory.Dlinq } },
            }, null, CancellationToken.None);

            var repo = new DebtCollectionRepository(db);
            var guard = new AllocationRuleGuard(repo, aging, Mock.Of<ILineOfBusinessReferencePort>(), Mock.Of<IBranchReferencePort>());
            return (new CreateAllocationRuleCommandHandler(repo, guard), db, collector, repo);
        }

        private static CreateAllocationRuleCommand Cmd(Guid collector, string code = "R1", string slab = "B1") =>
            new(code, collector, slab, null, null, null, null, null, null, "admin-1");

        [Fact]
        public async Task Create_PersistsWithDefaults_AndWritesAudit()
        {
            var (handler, db, collector, _) = await NewAsync();
            var result = await handler.Handle(Cmd(collector.Id), CancellationToken.None);

            Assert.Equal(100, result.Priority);
            Assert.True(result.IsActive);
            Assert.Equal("DC-01", result.DebtCollectorCode);
            Assert.Equal(1, await db.DebtCollectorRuleAuditEntries.CountAsync(x => x.Action == AllocationRuleAuditAction.Create));
        }

        [Fact]
        public async Task DuplicateCode_IsConflict()
        {
            var (handler, _, collector, _) = await NewAsync();
            await handler.Handle(Cmd(collector.Id), CancellationToken.None);
            await Assert.ThrowsAsync<DebtCollectionConflictException>(() =>
                handler.Handle(Cmd(collector.Id), CancellationToken.None));   // same code and same criteria
        }

        [Fact]
        public async Task UnknownSlab_IsValidationError()
        {
            var (handler, _, collector, _) = await NewAsync();
            await Assert.ThrowsAsync<DebtCollectionValidationException>(() =>
                handler.Handle(Cmd(collector.Id, slab: "NOPE"), CancellationToken.None));
        }

        [Fact]
        public async Task InactiveCollector_IsValidationError()
        {
            var (handler, db, collector, _) = await NewAsync();
            collector.IsActive = false;
            db.Entities.Update(collector);
            await db.SaveChangesAsync();
            await Assert.ThrowsAsync<DebtCollectionValidationException>(() =>
                handler.Handle(Cmd(collector.Id), CancellationToken.None));
        }

        [Fact]
        public void Validator_RejectsBadPriorityAndCapacity()
        {
            var cmd = new CreateAllocationRuleCommand("R1", Guid.NewGuid(), "B1", null, null, null, 0, 0, null, "admin-1");
            var result = new CreateAllocationRuleCommandValidator().Validate(cmd);
            Assert.False(result.IsValid);
            Assert.Equal(2, result.Errors.Count);
        }
    }
    ```

- [ ] 11. Frontend model, service interface, real, mock, toggle (`E:\Finnova\Finnova-UI\Finnova-UI\src`)
  - Check `src/services/real/lookup.service.ts` and `src/services/lookup.service.ts` first and mirror them if they differ. This plan assumes `import api from '../api'` (the shared axios instance, base URL already `.../api/ua/api`).
  - [ ] 11.1 CREATE `src/models/debtCollection.ts`
    ```ts
    export type Severity = 'Low' | 'Medium' | 'High' | 'VeryHigh';
    export type AssignmentAction = 'Assigned' | 'Reassigned' | 'Unchanged' | 'Released' | 'Unassigned' | 'ManualReassigned';

    export interface Paged<T> { data: T[]; total: number; page: number; pageSize: number; totalPages: number }

    export interface AllocationRule {
      id: string; code: string; debtCollectorId: string; debtCollectorCode: string; debtCollectorName: string;
      daySlabCode: string; severity: Severity | null; lineOfBusinessId: string | null; branchId: string | null;
      priority: number; maxActiveAccounts: number | null; isActive: boolean; createdAtUtc: string; updatedAtUtc: string;
    }
    export interface CreateRuleRequest {
      code: string; debtCollectorId: string; daySlabCode: string; severity: Severity | null;
      lineOfBusinessId: string | null; branchId: string | null; priority: number | null;
      maxActiveAccounts: number | null; isActive: boolean | null;
    }
    export interface UpdateRuleRequest {
      debtCollectorId: string; daySlabCode: string; severity: Severity | null; lineOfBusinessId: string | null;
      branchId: string | null; priority: number; maxActiveAccounts: number | null; isActive: boolean;
    }
    export interface RuleAudit {
      id: string; ruleId: string; action: string; oldValues: string | null; newValues: string | null;
      summary: string; changedBy: string; changedAtUtc: string;
    }
    export interface RuleFilter {
      debtCollectorId?: string; daySlabCode?: string; branchId?: string; lineOfBusinessId?: string;
      isActive?: boolean; page: number; pageSize: number;
    }

    export interface CollectorOption { id: string; code: string; name: string }
    export interface ReferenceOption { id: string; code: string; label: string }
    export interface References {
      collectors: CollectorOption[]; daySlabCodes: string[]; linesOfBusiness: ReferenceOption[];
      branches: ReferenceOption[]; severities: string[];
    }

    export interface StartRunRequest {
      lineOfBusinessId: string; periodYear: number | null; periodMonth: number | null;
      branchId: string | null; dryRun: boolean;
    }
    export interface AssignmentRun {
      id: string; idempotencyKey: string; trigger: string; status: string; isDryRun: boolean;
      lineOfBusinessId: string; branchId: string | null; periodYear: number; periodMonth: number; asOfDate: string;
      demandSourceKey: string; bucketConfigVersion: number; evaluated: number; assigned: number;
      reassigned: number; unchanged: number; released: number; unassigned: number; actorId: string;
      correlationId: string; startedAtUtc: string; completedAtUtc: string | null; failureReason: string | null;
    }
    export interface AssignmentDecision {
      accountId: string; action: AssignmentAction; debtCollectorId: string | null; debtCollectorCode: string | null;
      ruleCode: string | null; daySlabCode: string | null; severity: Severity | null; reasonCode: string;
      overdueDays: number; overdueAmount: number;
    }
    export interface RunResult { run: AssignmentRun; decisions: AssignmentDecision[] }
    export interface RunDetail { run: AssignmentRun; exceptions: AssignmentHistory[] }

    export interface Assignment {
      id: string; accountId: string; customerId: string; branchId: string; lineOfBusinessId: string;
      debtCollectorId: string; debtCollectorCode: string; debtCollectorName: string; daySlabCode: string;
      severity: Severity; overdueDays: number; overdueAmount: number; demandPeriodYear: number;
      demandPeriodMonth: number; status: string; source: string; assignedAtUtc: string; releasedAtUtc: string | null;
    }
    export interface AssignmentFilter {
      debtCollectorId?: string; branchId?: string; lineOfBusinessId?: string; daySlabCode?: string;
      status?: 'Active' | 'Superseded' | 'Released'; source?: 'Auto' | 'Manual'; accountId?: string;
      page: number; pageSize: number;
    }
    export interface AssignmentHistory {
      id: string; accountId: string; previousDebtCollectorId: string | null; previousDebtCollectorCode: string | null;
      newDebtCollectorId: string | null; newDebtCollectorCode: string | null; action: string; source: string;
      reasonCode: string; remarks: string | null; runId: string | null; actorId: string; occurredAtUtc: string;
      daySlabCode: string | null; overdueDays: number | null;
    }

    /** Plain English text for engine reason codes (R11.4). */
    export const REASON_TEXT: Record<string, string> = {
      RULE_MATCH: 'A rule matched.',
      STICKY: 'Kept with the same collector.',
      SAME_COLLECTOR: 'Same collector chosen again.',
      MANUAL_LOCK: 'Set by hand, not changed.',
      BUCKET_CHANGED: 'Moved to a new bucket.',
      COLLECTOR_NOT_IN_POOL: 'Old collector no longer fits any rule.',
      COLLECTOR_INACTIVE: 'Old collector is inactive.',
      NO_MATCHING_RULE: 'No rule matches this account.',
      CAPACITY_EXHAUSTED: 'All matching collectors are full.',
      NOT_CLASSIFIABLE: 'Could not place the account in a bucket.',
      NO_LONGER_OVERDUE: 'Account has no overdue amount now.',
    };
    export const reasonText = (code: string) => REASON_TEXT[code] ?? code;
    ```
  - [ ] 11.2 CREATE `src/services/interfaces/debtCollection.service.interface.ts`
    ```ts
    import type {
      AllocationRule, Assignment, AssignmentFilter, AssignmentHistory, AssignmentRun, CreateRuleRequest, Paged,
      References, RuleAudit, RuleFilter, RunDetail, RunResult, StartRunRequest, UpdateRuleRequest,
    } from '../../models/debtCollection';

    export interface IDebtCollectionService {
      getReferences(lineOfBusinessId?: string): Promise<References>;
      getRules(filter: RuleFilter): Promise<Paged<AllocationRule>>;
      createRule(request: CreateRuleRequest): Promise<AllocationRule>;
      updateRule(id: string, request: UpdateRuleRequest): Promise<AllocationRule>;
      setRuleActive(id: string, active: boolean): Promise<AllocationRule>;
      getRuleAudit(id: string): Promise<RuleAudit[]>;
      startRun(request: StartRunRequest, idempotencyKey?: string): Promise<RunResult>;
      getRuns(page: number, pageSize: number, lineOfBusinessId?: string): Promise<Paged<AssignmentRun>>;
      getRun(id: string): Promise<RunDetail>;
      getAssignments(filter: AssignmentFilter): Promise<Paged<Assignment>>;
      getHistory(accountId: string): Promise<AssignmentHistory[]>;
    }
    ```
  - [ ] 11.3 CREATE `src/services/real/debtCollection.service.ts`
    ```ts
    import api from '../api';
    import type {
      AllocationRule, Assignment, AssignmentFilter, AssignmentHistory, AssignmentRun, CreateRuleRequest, Paged,
      References, RuleAudit, RuleFilter, RunDetail, RunResult, StartRunRequest, UpdateRuleRequest,
    } from '../../models/debtCollection';
    import type { IDebtCollectionService } from '../interfaces/debtCollection.service.interface';

    const BASE = '/debt-collector-assignment';

    /** Drops undefined and empty-string values so they are not sent as query parameters. */
    const clean = (params: object) =>
      Object.fromEntries(Object.entries(params).filter(([, v]) => v !== undefined && v !== ''));

    export class DebtCollectionService implements IDebtCollectionService {
      async getReferences(lineOfBusinessId?: string): Promise<References> {
        return (await api.get<References>(`${BASE}/references`, { params: clean({ lineOfBusinessId }) })).data;
      }
      async getRules(filter: RuleFilter): Promise<Paged<AllocationRule>> {
        return (await api.get<Paged<AllocationRule>>(`${BASE}/rules`, { params: clean(filter) })).data;
      }
      async createRule(request: CreateRuleRequest): Promise<AllocationRule> {
        return (await api.post<AllocationRule>(`${BASE}/rules`, request)).data;
      }
      async updateRule(id: string, request: UpdateRuleRequest): Promise<AllocationRule> {
        return (await api.put<AllocationRule>(`${BASE}/rules/${id}`, request)).data;
      }
      async setRuleActive(id: string, active: boolean): Promise<AllocationRule> {
        return (await api.post<AllocationRule>(`${BASE}/rules/${id}/${active ? 'activate' : 'deactivate'}`)).data;
      }
      async getRuleAudit(id: string): Promise<RuleAudit[]> {
        return (await api.get<RuleAudit[]>(`${BASE}/rules/${id}/audit`)).data;
      }
      async startRun(request: StartRunRequest, idempotencyKey?: string): Promise<RunResult> {
        const headers = idempotencyKey ? { 'Idempotency-Key': idempotencyKey } : undefined;
        return (await api.post<RunResult>(`${BASE}/runs`, request, { headers })).data;
      }
      async getRuns(page: number, pageSize: number, lineOfBusinessId?: string): Promise<Paged<AssignmentRun>> {
        return (await api.get<Paged<AssignmentRun>>(`${BASE}/runs`, { params: clean({ page, pageSize, lineOfBusinessId }) })).data;
      }
      async getRun(id: string): Promise<RunDetail> {
        return (await api.get<RunDetail>(`${BASE}/runs/${id}`)).data;
      }
      async getAssignments(filter: AssignmentFilter): Promise<Paged<Assignment>> {
        return (await api.get<Paged<Assignment>>(`${BASE}/assignments`, { params: clean(filter) })).data;
      }
      async getHistory(accountId: string): Promise<AssignmentHistory[]> {
        return (await api.get<AssignmentHistory[]>(`${BASE}/assignments/history/${accountId}`)).data;
      }
    }
    ```
  - [ ] 11.4 CREATE `src/services/mock/debtCollection.service.ts`
    ```ts
    import type {
      AllocationRule, Assignment, AssignmentFilter, AssignmentHistory, AssignmentRun, CreateRuleRequest, Paged,
      References, RuleAudit, RuleFilter, RunDetail, RunResult, StartRunRequest, UpdateRuleRequest,
    } from '../../models/debtCollection';
    import type { IDebtCollectionService } from '../interfaces/debtCollection.service.interface';

    const COLLECTORS = [
      { id: 'c1', code: 'DC-01', name: 'Collector One' },
      { id: 'c2', code: 'DC-02', name: 'Collector Two' },
    ];
    const page = <T,>(items: T[], p: number, size: number): Paged<T> => ({
      data: items.slice((p - 1) * size, p * size), total: items.length, page: p, pageSize: size,
      totalPages: Math.max(1, Math.ceil(items.length / size)),
    });

    export class MockDebtCollectionService implements IDebtCollectionService {
      private rules: AllocationRule[] = [];
      private audits: RuleAudit[] = [];
      private runs: AssignmentRun[] = [];

      async getReferences(): Promise<References> {
        return {
          collectors: COLLECTORS, daySlabCodes: ['B1', 'B2', 'B3'],
          linesOfBusiness: [{ id: 'lob1', code: 'Retail', label: 'Retail' }],
          branches: [{ id: 'br1', code: 'BR1', label: 'Branch 1' }],
          severities: ['Low', 'Medium', 'High', 'VeryHigh'],
        };
      }

      async getRules(f: RuleFilter): Promise<Paged<AllocationRule>> {
        const items = this.rules
          .filter((r) => (!f.debtCollectorId || r.debtCollectorId === f.debtCollectorId)
            && (!f.daySlabCode || r.daySlabCode === f.daySlabCode)
            && (!f.branchId || r.branchId === f.branchId)
            && (!f.lineOfBusinessId || r.lineOfBusinessId === f.lineOfBusinessId)
            && (f.isActive === undefined || r.isActive === f.isActive))
          .sort((a, b) => a.daySlabCode.localeCompare(b.daySlabCode) || a.priority - b.priority || a.code.localeCompare(b.code));
        return page(items, f.page, f.pageSize);
      }

      async createRule(req: CreateRuleRequest): Promise<AllocationRule> {
        const code = req.code.trim();
        if (this.rules.some((r) => r.code.toLowerCase() === code.toLowerCase()))
          throw new Error('Rule code must be unique.');
        const c = COLLECTORS.find((x) => x.id === req.debtCollectorId);
        if (!c) throw new Error('Debt Collector was not found or is inactive.');
        const now = new Date().toISOString();
        const rule: AllocationRule = {
          id: crypto.randomUUID(), code, debtCollectorId: c.id, debtCollectorCode: c.code, debtCollectorName: c.name,
          daySlabCode: req.daySlabCode, severity: req.severity, lineOfBusinessId: req.lineOfBusinessId,
          branchId: req.branchId, priority: req.priority ?? 100, maxActiveAccounts: req.maxActiveAccounts,
          isActive: req.isActive ?? true, createdAtUtc: now, updatedAtUtc: now,
        };
        this.rules.push(rule);
        this.audit(rule.id, 'Create', `Created rule '${code}'.`);
        return rule;
      }

      async updateRule(id: string, req: UpdateRuleRequest): Promise<AllocationRule> {
        const rule = this.rules.find((r) => r.id === id);
        if (!rule) throw new Error(`Allocation rule '${id}' was not found.`);
        const c = COLLECTORS.find((x) => x.id === req.debtCollectorId);
        if (!c) throw new Error('Debt Collector was not found or is inactive.');
        Object.assign(rule, {
          debtCollectorId: c.id, debtCollectorCode: c.code, debtCollectorName: c.name,
          daySlabCode: req.daySlabCode, severity: req.severity, lineOfBusinessId: req.lineOfBusinessId,
          branchId: req.branchId, priority: req.priority, maxActiveAccounts: req.maxActiveAccounts,
          isActive: req.isActive, updatedAtUtc: new Date().toISOString(),
        });
        this.audit(id, 'Update', `Updated rule '${rule.code}'.`);
        return rule;
      }

      async setRuleActive(id: string, active: boolean): Promise<AllocationRule> {
        const rule = this.rules.find((r) => r.id === id);
        if (!rule) throw new Error(`Allocation rule '${id}' was not found.`);
        rule.isActive = active;
        this.audit(id, active ? 'Activate' : 'Deactivate', `${active ? 'Activated' : 'Deactivated'} rule '${rule.code}'.`);
        return rule;
      }

      async getRuleAudit(id: string): Promise<RuleAudit[]> {
        return this.audits.filter((a) => a.ruleId === id).reverse();
      }

      async startRun(req: StartRunRequest): Promise<RunResult> {
        const run: AssignmentRun = {
          id: crypto.randomUUID(), idempotencyKey: `manual:${crypto.randomUUID()}`, trigger: 'Manual',
          status: req.dryRun ? 'DryRun' : 'Completed', isDryRun: req.dryRun, lineOfBusinessId: req.lineOfBusinessId,
          branchId: req.branchId, periodYear: req.periodYear ?? 2026, periodMonth: req.periodMonth ?? 12, asOfDate: '2026-12-02',
          demandSourceKey: 'mock', bucketConfigVersion: 1, evaluated: 0, assigned: 0, reassigned: 0,
          unchanged: 0, released: 0, unassigned: 0, actorId: 'mock-user', correlationId: 'mock',
          startedAtUtc: new Date().toISOString(), completedAtUtc: new Date().toISOString(), failureReason: null,
        };
        if (!req.dryRun) this.runs.unshift(run);
        return { run, decisions: [] };
      }

      async getRuns(p: number, size: number): Promise<Paged<AssignmentRun>> {
        return page(this.runs, p, size);
      }

      async getRun(id: string): Promise<RunDetail> {
        const run = this.runs.find((r) => r.id === id);
        if (!run) throw new Error(`Assignment run '${id}' was not found.`);
        return { run, exceptions: [] };
      }

      async getAssignments(f: AssignmentFilter): Promise<Paged<Assignment>> {
        return page([], f.page, f.pageSize);
      }

      async getHistory(): Promise<AssignmentHistory[]> {
        return [];
      }

      private audit(ruleId: string, action: string, summary: string) {
        this.audits.push({
          id: crypto.randomUUID(), ruleId, action, oldValues: null, newValues: null, summary,
          changedBy: 'mock-user', changedAtUtc: new Date().toISOString(),
        });
      }
    }
    ```
  - [ ] 11.5 CREATE `src/services/debtCollection.service.ts` (toggle)
    ```ts
    import type { IDebtCollectionService } from './interfaces/debtCollection.service.interface';
    import { DebtCollectionService } from './real/debtCollection.service';
    import { MockDebtCollectionService } from './mock/debtCollection.service';

    const useMock = import.meta.env.VITE_USE_MOCK_API === 'true';

    export const debtCollectionService: IDebtCollectionService = useMock
      ? new MockDebtCollectionService()
      : new DebtCollectionService();
    ```
  - [ ] 11.6 MODIFY the services barrels (`src/services/index.ts`, `src/services/interfaces/index.ts`) only if they exist: add `export * from './debtCollection.service';` and `export * from './debtCollection.service.interface';`, matching how the lookup service is exported.

- [ ] 12. Frontend validation helper, pages, routes, nav
  - [ ] 12.1 CREATE `src/utils/allocationRuleValidation.ts`
    ```ts
    import type { CreateRuleRequest } from '../models/debtCollection';

    /** Mirrors the backend create-rule validator so the user sees the same messages before saving. */
    export function validateRule(r: Partial<CreateRuleRequest>, isNew: boolean): string[] {
      const errors: string[] = [];
      if (isNew) {
        const code = (r.code ?? '').trim();
        if (!code) errors.push('Rule code is required.');
        else if (code.length > 30) errors.push('Rule code must not exceed 30 characters.');
      }
      if (!r.debtCollectorId) errors.push('Debt Collector is required.');
      if (!r.daySlabCode) errors.push('Day slab is required.');
      if (r.priority != null && (!Number.isInteger(r.priority) || r.priority < 1 || r.priority > 9999))
        errors.push('Priority must be from 1 to 9999.');
      if (r.maxActiveAccounts != null && (!Number.isInteger(r.maxActiveAccounts) || r.maxActiveAccounts < 1))
        errors.push('Maximum active accounts must be 1 or more.');
      return errors;
    }
    ```
  - [ ] 12.2 CREATE `src/pages/AllocationRules.tsx`
    ```tsx
    import { useCallback, useEffect, useState } from 'react';
    import {
      Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Paper, Stack, Table,
      TableBody, TableCell, TableHead, TableRow, TextField, Typography,
    } from '@mui/material';
    import { debtCollectionService } from '../services/debtCollection.service';
    import type { AllocationRule, CreateRuleRequest, References, Severity } from '../models/debtCollection';
    import { validateRule } from '../utils/allocationRuleValidation';

    const EMPTY: CreateRuleRequest = {
      code: '', debtCollectorId: '', daySlabCode: '', severity: null, lineOfBusinessId: null,
      branchId: null, priority: 100, maxActiveAccounts: null, isActive: true,
    };
    const toNumber = (v: string) => (v === '' ? null : Number(v));

    export default function AllocationRules() {
      const [refs, setRefs] = useState<References | null>(null);
      const [rules, setRules] = useState<AllocationRule[]>([]);
      const [daySlabFilter, setDaySlabFilter] = useState('');
      const [collectorFilter, setCollectorFilter] = useState('');
      const [editing, setEditing] = useState<AllocationRule | null>(null);
      const [form, setForm] = useState<CreateRuleRequest | null>(null);
      const [errors, setErrors] = useState<string[]>([]);

      const load = useCallback(async () => {
        const result = await debtCollectionService.getRules({
          daySlabCode: daySlabFilter || undefined, debtCollectorId: collectorFilter || undefined, page: 1, pageSize: 100,
        });
        setRules(result.data);
      }, [daySlabFilter, collectorFilter]);

      useEffect(() => { void debtCollectionService.getReferences().then(setRefs); }, []);
      useEffect(() => { void load(); }, [load]);

      const openNew = () => { setEditing(null); setForm({ ...EMPTY }); setErrors([]); };
      const openEdit = (r: AllocationRule) => {
        setEditing(r);
        setForm({
          code: r.code, debtCollectorId: r.debtCollectorId, daySlabCode: r.daySlabCode, severity: r.severity,
          lineOfBusinessId: r.lineOfBusinessId, branchId: r.branchId, priority: r.priority,
          maxActiveAccounts: r.maxActiveAccounts, isActive: r.isActive,
        });
        setErrors([]);
      };

      const save = async () => {
        if (!form) return;
        const found = validateRule(form, !editing);
        setErrors(found);
        if (found.length > 0) return;
        try {
          if (editing) {
            await debtCollectionService.updateRule(editing.id, {
              debtCollectorId: form.debtCollectorId, daySlabCode: form.daySlabCode, severity: form.severity,
              lineOfBusinessId: form.lineOfBusinessId, branchId: form.branchId, priority: form.priority ?? 100,
              maxActiveAccounts: form.maxActiveAccounts, isActive: form.isActive ?? true,
            });
          } else {
            await debtCollectionService.createRule(form);
          }
          setForm(null);   // closed only on success, so a 409 keeps the user's input (R11.5)
          await load();
        } catch (e) {
          setErrors([e instanceof Error ? e.message : 'Save failed.']);
        }
      };

      const toggle = async (r: AllocationRule) => {
        await debtCollectionService.setRuleActive(r.id, !r.isActive);
        await load();
      };

      return (
        <Box p={3}>
          <Typography variant="h5" gutterBottom>Debt Collector Allocation Rules</Typography>
          <Stack direction="row" spacing={2} sx={{ mb: 2 }}>
            <TextField select size="small" label="Day slab" value={daySlabFilter} sx={{ minWidth: 140 }}
              onChange={(e) => setDaySlabFilter(e.target.value)}>
              <MenuItem value="">All</MenuItem>
              {refs?.daySlabCodes.map((c) => <MenuItem key={c} value={c}>{c}</MenuItem>)}
            </TextField>
            <TextField select size="small" label="Debt Collector" value={collectorFilter} sx={{ minWidth: 200 }}
              onChange={(e) => setCollectorFilter(e.target.value)}>
              <MenuItem value="">All</MenuItem>
              {refs?.collectors.map((c) => <MenuItem key={c.id} value={c.id}>{c.code} - {c.name}</MenuItem>)}
            </TextField>
            <Button variant="contained" onClick={openNew}>New rule</Button>
          </Stack>

          <Paper>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Code</TableCell><TableCell>Collector</TableCell><TableCell>Day slab</TableCell>
                  <TableCell>Severity</TableCell><TableCell>Priority</TableCell><TableCell>Max accounts</TableCell>
                  <TableCell>Active</TableCell><TableCell />
                </TableRow>
              </TableHead>
              <TableBody>
                {rules.map((r) => (
                  <TableRow key={r.id}>
                    <TableCell>{r.code}</TableCell>
                    <TableCell>{r.debtCollectorCode} - {r.debtCollectorName}</TableCell>
                    <TableCell>{r.daySlabCode}</TableCell>
                    <TableCell>{r.severity ?? 'Any'}</TableCell>
                    <TableCell>{r.priority}</TableCell>
                    <TableCell>{r.maxActiveAccounts ?? 'No limit'}</TableCell>
                    <TableCell>{r.isActive ? 'Yes' : 'No'}</TableCell>
                    <TableCell>
                      <Button size="small" onClick={() => openEdit(r)}>Edit</Button>
                      <Button size="small" onClick={() => void toggle(r)}>{r.isActive ? 'Deactivate' : 'Activate'}</Button>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Paper>

          <Dialog open={form !== null} onClose={() => setForm(null)} fullWidth maxWidth="sm">
            <DialogTitle>{editing ? `Edit rule ${editing.code}` : 'New rule'}</DialogTitle>
            <DialogContent>
              {errors.length > 0 && <Alert severity="error" sx={{ mb: 2 }}>{errors.map((e) => <div key={e}>{e}</div>)}</Alert>}
              {form && (
                <Stack spacing={2} sx={{ mt: 1 }}>
                  <TextField label="Code" value={form.code} disabled={!!editing}
                    onChange={(e) => setForm({ ...form, code: e.target.value })} />
                  <TextField select label="Debt Collector" value={form.debtCollectorId}
                    onChange={(e) => setForm({ ...form, debtCollectorId: e.target.value })}>
                    {refs?.collectors.map((c) => <MenuItem key={c.id} value={c.id}>{c.code} - {c.name}</MenuItem>)}
                  </TextField>
                  <TextField select label="Day slab" value={form.daySlabCode}
                    onChange={(e) => setForm({ ...form, daySlabCode: e.target.value })}>
                    {refs?.daySlabCodes.map((c) => <MenuItem key={c} value={c}>{c}</MenuItem>)}
                  </TextField>
                  <TextField select label="Severity (optional)" value={form.severity ?? ''}
                    onChange={(e) => setForm({ ...form, severity: (e.target.value || null) as Severity | null })}>
                    <MenuItem value="">Any</MenuItem>
                    {refs?.severities.map((s) => <MenuItem key={s} value={s}>{s === 'VeryHigh' ? 'Very High' : s}</MenuItem>)}
                  </TextField>
                  <TextField select label="Line of Business (optional)" value={form.lineOfBusinessId ?? ''}
                    onChange={(e) => setForm({ ...form, lineOfBusinessId: e.target.value || null })}>
                    <MenuItem value="">Any</MenuItem>
                    {refs?.linesOfBusiness.map((l) => <MenuItem key={l.id} value={l.id}>{l.label}</MenuItem>)}
                  </TextField>
                  <TextField select label="Branch (optional)" value={form.branchId ?? ''}
                    onChange={(e) => setForm({ ...form, branchId: e.target.value || null })}>
                    <MenuItem value="">Any</MenuItem>
                    {refs?.branches.map((b) => <MenuItem key={b.id} value={b.id}>{b.label}</MenuItem>)}
                  </TextField>
                  <TextField label="Priority" type="number" value={form.priority ?? ''}
                    onChange={(e) => setForm({ ...form, priority: toNumber(e.target.value) })} />
                  <TextField label="Max active accounts (optional)" type="number" value={form.maxActiveAccounts ?? ''}
                    onChange={(e) => setForm({ ...form, maxActiveAccounts: toNumber(e.target.value) })} />
                </Stack>
              )}
            </DialogContent>
            <DialogActions>
              <Button onClick={() => setForm(null)}>Cancel</Button>
              <Button variant="contained" onClick={() => void save()}>Save</Button>
            </DialogActions>
          </Dialog>
        </Box>
      );
    }
    ```
  - [ ] 12.3 CREATE `src/pages/AssignmentRuns.tsx`
    ```tsx
    import { useCallback, useEffect, useState } from 'react';
    import {
      Alert, Box, Button, FormControlLabel, MenuItem, Paper, Stack, Switch, Table, TableBody, TableCell,
      TableHead, TableRow, TextField, Typography,
    } from '@mui/material';
    import { debtCollectionService } from '../services/debtCollection.service';
    import { reasonText, type AssignmentRun, type References, type RunDetail, type RunResult } from '../models/debtCollection';

    export default function AssignmentRuns() {
      const [refs, setRefs] = useState<References | null>(null);
      const [lob, setLob] = useState('');
      const [branch, setBranch] = useState('');
      const [year, setYear] = useState('');
      const [month, setMonth] = useState('');
      const [dryRun, setDryRun] = useState(true);
      const [result, setResult] = useState<RunResult | null>(null);
      const [runs, setRuns] = useState<AssignmentRun[]>([]);
      const [detail, setDetail] = useState<RunDetail | null>(null);
      const [error, setError] = useState<string | null>(null);

      const loadRuns = useCallback(async () => setRuns((await debtCollectionService.getRuns(1, 20)).data), []);

      useEffect(() => { void debtCollectionService.getReferences().then(setRefs); void loadRuns(); }, [loadRuns]);

      const start = async () => {
        setError(null);
        if (!lob) { setError('Line of Business is required.'); return; }
        if (!!year !== !!month) { setError('Period year and month must be supplied together.'); return; }
        try {
          const res = await debtCollectionService.startRun({
            lineOfBusinessId: lob, branchId: branch || null,
            periodYear: year ? Number(year) : null, periodMonth: month ? Number(month) : null, dryRun,
          });
          setResult(res);
          await loadRuns();
        } catch (e) {
          setError(e instanceof Error ? e.message : 'The run failed.');   // inputs stay as they are (R11.5)
        }
      };

      const open = async (id: string) => setDetail(await debtCollectionService.getRun(id));

      return (
        <Box p={3}>
          <Typography variant="h5" gutterBottom>Assignment Runs</Typography>
          {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}

          <Paper sx={{ p: 2, mb: 3 }}>
            <Stack direction="row" spacing={2} alignItems="center" flexWrap="wrap">
              <TextField select size="small" label="Line of Business" value={lob} sx={{ minWidth: 200 }}
                onChange={(e) => setLob(e.target.value)}>
                {refs?.linesOfBusiness.map((l) => <MenuItem key={l.id} value={l.id}>{l.label}</MenuItem>)}
              </TextField>
              <TextField select size="small" label="Branch (optional)" value={branch} sx={{ minWidth: 180 }}
                onChange={(e) => setBranch(e.target.value)}>
                <MenuItem value="">All</MenuItem>
                {refs?.branches.map((b) => <MenuItem key={b.id} value={b.id}>{b.label}</MenuItem>)}
              </TextField>
              <TextField size="small" label="Year (optional)" type="number" value={year} onChange={(e) => setYear(e.target.value)} />
              <TextField size="small" label="Month (optional)" type="number" value={month} onChange={(e) => setMonth(e.target.value)} />
              <FormControlLabel label="Dry run" control={<Switch checked={dryRun} onChange={(e) => setDryRun(e.target.checked)} />} />
              <Button variant="contained" onClick={() => void start()}>{dryRun ? 'Preview' : 'Start run'}</Button>
            </Stack>
          </Paper>

          {result && (
            <Paper sx={{ p: 2, mb: 3 }}>
              <Typography variant="subtitle1">
                {result.run.isDryRun ? 'Dry run result (nothing saved)' : `Run ${result.run.status}`}
              </Typography>
              <Typography variant="body2">
                Checked {result.run.evaluated}, assigned {result.run.assigned}, moved {result.run.reassigned},
                unchanged {result.run.unchanged}, released {result.run.released}, not assigned {result.run.unassigned}.
              </Typography>
              {result.decisions.length > 0 && (
                <Table size="small" sx={{ mt: 1 }}>
                  <TableHead>
                    <TableRow><TableCell>Account</TableCell><TableCell>Result</TableCell><TableCell>Collector</TableCell>
                      <TableCell>Slab</TableCell><TableCell>Days</TableCell><TableCell>Why</TableCell></TableRow>
                  </TableHead>
                  <TableBody>
                    {result.decisions.map((d) => (
                      <TableRow key={d.accountId}>
                        <TableCell>{d.accountId}</TableCell><TableCell>{d.action}</TableCell>
                        <TableCell>{d.debtCollectorCode ?? '-'}</TableCell><TableCell>{d.daySlabCode ?? '-'}</TableCell>
                        <TableCell>{d.overdueDays}</TableCell><TableCell>{reasonText(d.reasonCode)}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              )}
            </Paper>
          )}

          <Paper sx={{ p: 2, mb: 3 }}>
            <Typography variant="subtitle1">Earlier runs</Typography>
            <Table size="small">
              <TableHead>
                <TableRow><TableCell>Started (UTC)</TableCell><TableCell>Period</TableCell><TableCell>Status</TableCell>
                  <TableCell>Assigned</TableCell><TableCell>Not assigned</TableCell><TableCell /></TableRow>
              </TableHead>
              <TableBody>
                {runs.map((r) => (
                  <TableRow key={r.id}>
                    <TableCell>{r.startedAtUtc}</TableCell><TableCell>{r.periodYear}-{String(r.periodMonth).padStart(2, '0')}</TableCell>
                    <TableCell>{r.status}</TableCell><TableCell>{r.assigned + r.reassigned}</TableCell><TableCell>{r.unassigned}</TableCell>
                    <TableCell><Button size="small" onClick={() => void open(r.id)}>Open</Button></TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Paper>

          {detail && (
            <Paper sx={{ p: 2 }}>
              <Typography variant="subtitle1">Accounts not assigned in this run ({detail.exceptions.length})</Typography>
              <Table size="small">
                <TableHead><TableRow><TableCell>Account</TableCell><TableCell>Slab</TableCell><TableCell>Days</TableCell><TableCell>Why</TableCell></TableRow></TableHead>
                <TableBody>
                  {detail.exceptions.map((x) => (
                    <TableRow key={x.id}>
                      <TableCell>{x.accountId}</TableCell><TableCell>{x.daySlabCode ?? '-'}</TableCell>
                      <TableCell>{x.overdueDays ?? '-'}</TableCell><TableCell>{reasonText(x.reasonCode)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </Paper>
          )}
        </Box>
      );
    }
    ```
  - [ ] 12.4 CREATE `src/pages/DebtCollectorAssignments.tsx`
    ```tsx
    import { useCallback, useEffect, useState } from 'react';
    import {
      Box, Button, Drawer, MenuItem, Paper, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography,
    } from '@mui/material';
    import { debtCollectionService } from '../services/debtCollection.service';
    import { reasonText, type Assignment, type AssignmentHistory, type References } from '../models/debtCollection';

    export default function DebtCollectorAssignments() {
      const [refs, setRefs] = useState<References | null>(null);
      const [collector, setCollector] = useState('');
      const [slab, setSlab] = useState('');
      const [status, setStatus] = useState<'Active' | 'Superseded' | 'Released'>('Active');
      const [items, setItems] = useState<Assignment[]>([]);
      const [history, setHistory] = useState<AssignmentHistory[] | null>(null);

      const load = useCallback(async () => {
        const res = await debtCollectionService.getAssignments({
          debtCollectorId: collector || undefined, daySlabCode: slab || undefined, status, page: 1, pageSize: 50,
        });
        setItems(res.data);
      }, [collector, slab, status]);

      useEffect(() => { void debtCollectionService.getReferences().then(setRefs); }, []);
      useEffect(() => { void load(); }, [load]);

      return (
        <Box p={3}>
          <Typography variant="h5" gutterBottom>Debt Collector Assignments</Typography>
          <Stack direction="row" spacing={2} sx={{ mb: 2 }}>
            <TextField select size="small" label="Debt Collector" value={collector} sx={{ minWidth: 200 }}
              onChange={(e) => setCollector(e.target.value)}>
              <MenuItem value="">All</MenuItem>
              {refs?.collectors.map((c) => <MenuItem key={c.id} value={c.id}>{c.code} - {c.name}</MenuItem>)}
            </TextField>
            <TextField select size="small" label="Day slab" value={slab} sx={{ minWidth: 140 }}
              onChange={(e) => setSlab(e.target.value)}>
              <MenuItem value="">All</MenuItem>
              {refs?.daySlabCodes.map((c) => <MenuItem key={c} value={c}>{c}</MenuItem>)}
            </TextField>
            <TextField select size="small" label="Status" value={status} sx={{ minWidth: 140 }}
              onChange={(e) => setStatus(e.target.value as typeof status)}>
              {['Active', 'Superseded', 'Released'].map((s) => <MenuItem key={s} value={s}>{s}</MenuItem>)}
            </TextField>
          </Stack>

          <Paper>
            <Table size="small">
              <TableHead>
                <TableRow><TableCell>Account</TableCell><TableCell>Collector</TableCell><TableCell>Slab</TableCell>
                  <TableCell>Severity</TableCell><TableCell>Days</TableCell><TableCell>Amount (INR)</TableCell>
                  <TableCell>Source</TableCell><TableCell /></TableRow>
              </TableHead>
              <TableBody>
                {items.map((a) => (
                  <TableRow key={a.id}>
                    <TableCell>{a.accountId}</TableCell><TableCell>{a.debtCollectorCode}</TableCell>
                    <TableCell>{a.daySlabCode}</TableCell><TableCell>{a.severity === 'VeryHigh' ? 'Very High' : a.severity}</TableCell>
                    <TableCell>{a.overdueDays}</TableCell><TableCell>{a.overdueAmount.toFixed(2)}</TableCell>
                    <TableCell>{a.source}</TableCell>
                    <TableCell><Button size="small" onClick={async () => setHistory(await debtCollectionService.getHistory(a.accountId))}>History</Button></TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Paper>

          <Drawer anchor="right" open={history !== null} onClose={() => setHistory(null)}>
            <Box p={2} sx={{ width: 460 }}>
              <Typography variant="h6" gutterBottom>Assignment history</Typography>
              {history?.map((h) => (
                <Paper key={h.id} sx={{ p: 1.5, mb: 1 }}>
                  <Typography variant="body2"><b>{h.action}</b> ({h.source}) at {h.occurredAtUtc}</Typography>
                  <Typography variant="body2">
                    {h.previousDebtCollectorCode ?? '-'} to {h.newDebtCollectorCode ?? '-'}
                  </Typography>
                  <Typography variant="caption">{reasonText(h.reasonCode)}{h.remarks ? ` ${h.remarks}` : ''}</Typography>
                </Paper>
              ))}
              {history?.length === 0 && <Typography variant="body2">No history.</Typography>}
            </Box>
          </Drawer>
        </Box>
      );
    }
    ```
  - [ ] 12.5 MODIFY `src/App.tsx`. Add the imports and three routes next to the other master routes, wrapped the same way (same guard component used for `LookupMaster`):
    ```tsx
    import AllocationRules from './pages/AllocationRules';
    import AssignmentRuns from './pages/AssignmentRuns';
    import DebtCollectorAssignments from './pages/DebtCollectorAssignments';
    // ...
    <Route path="/collections/allocation-rules" element={<AllocationRules />} />
    <Route path="/collections/assignment-runs" element={<AssignmentRuns />} />
    <Route path="/collections/assignments" element={<DebtCollectorAssignments />} />
    ```
  - [ ] 12.6 MODIFY `src/components/Layout.tsx`. Add three entries to the "Collections" group (next to the Aging Bucket entry), copying the shape of the neighbours:
    ```tsx
    { label: 'Allocation Rules', path: '/collections/allocation-rules', program: 'DebtCollectorAllocationRule' },
    { label: 'Assignment Runs', path: '/collections/assignment-runs', program: 'DebtCollectorAssignment' },
    { label: 'Assignments', path: '/collections/assignments', program: 'DebtCollectorAssignment' }
    ```

- [ ] 13. Frontend tests (Vitest + React Testing Library)
  - [ ] 13.1 CREATE `src/utils/allocationRuleValidation.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { validateRule } from './allocationRuleValidation';

    describe('validateRule', () => {
      it('accepts a valid new rule', () => {
        expect(validateRule({ code: 'R1', debtCollectorId: 'c1', daySlabCode: 'B1', priority: 100, maxActiveAccounts: null }, true)).toEqual([]);
      });

      it('reports every failed field', () => {
        const errors = validateRule({ code: '', debtCollectorId: '', daySlabCode: '', priority: 0, maxActiveAccounts: 0 }, true);
        expect(errors).toEqual([
          'Rule code is required.',
          'Debt Collector is required.',
          'Day slab is required.',
          'Priority must be from 1 to 9999.',
          'Maximum active accounts must be 1 or more.',
        ]);
      });

      it('does not check the code when editing', () => {
        expect(validateRule({ debtCollectorId: 'c1', daySlabCode: 'B1' }, false)).toEqual([]);
      });
    });
    ```
  - [ ] 13.2 CREATE `src/services/mock/debtCollection.service.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { MockDebtCollectionService } from './debtCollection.service';

    const request = (code: string) => ({
      code, debtCollectorId: 'c1', daySlabCode: 'B1', severity: null, lineOfBusinessId: null,
      branchId: null, priority: null, maxActiveAccounts: null, isActive: null,
    });

    describe('MockDebtCollectionService', () => {
      it('creates a rule with defaults and records an audit entry', async () => {
        const svc = new MockDebtCollectionService();
        const rule = await svc.createRule(request('R1'));
        expect(rule.priority).toBe(100);
        expect(rule.isActive).toBe(true);
        expect((await svc.getRuleAudit(rule.id)).map((a) => a.action)).toEqual(['Create']);
      });

      it('rejects a duplicate code ignoring case', async () => {
        const svc = new MockDebtCollectionService();
        await svc.createRule(request('R1'));
        await expect(svc.createRule(request('r1'))).rejects.toThrow('Rule code must be unique.');
      });

      it('does not store a dry run', async () => {
        const svc = new MockDebtCollectionService();
        const res = await svc.startRun({ lineOfBusinessId: 'lob1', periodYear: null, periodMonth: null, branchId: null, dryRun: true });
        expect(res.run.isDryRun).toBe(true);
        expect((await svc.getRuns(1, 20)).total).toBe(0);
      });
    });
    ```
  - [ ] 13.3 CREATE `src/pages/AssignmentRuns.test.tsx`
    ```tsx
    import { fireEvent, render, screen, waitFor } from '@testing-library/react';
    import { describe, expect, it, vi } from 'vitest';
    import AssignmentRuns from './AssignmentRuns';

    const startRun = vi.fn();
    vi.mock('../services/debtCollection.service', () => ({
      debtCollectionService: {
        getReferences: vi.fn().mockResolvedValue({
          collectors: [], daySlabCodes: [], branches: [], severities: [],
          linesOfBusiness: [{ id: 'lob1', code: 'Retail', label: 'Retail' }],
        }),
        getRuns: vi.fn().mockResolvedValue({ data: [], total: 0, page: 1, pageSize: 20, totalPages: 1 }),
        startRun: (...args: unknown[]) => startRun(...args),
      },
    }));

    describe('AssignmentRuns', () => {
      it('asks for a Line of Business before starting', async () => {
        render(<AssignmentRuns />);
        fireEvent.click(await screen.findByRole('button', { name: 'Preview' }));
        expect(await screen.findByText('Line of Business is required.')).toBeTruthy();
        expect(startRun).not.toHaveBeenCalled();
      });

      it('shows the dry run summary', async () => {
        startRun.mockResolvedValue({
          run: { isDryRun: true, status: 'DryRun', evaluated: 5, assigned: 3, reassigned: 0, unchanged: 1, released: 0, unassigned: 1 },
          decisions: [],
        });
        render(<AssignmentRuns />);
        fireEvent.mouseDown(await screen.findByLabelText('Line of Business'));
        fireEvent.click(await screen.findByRole('option', { name: 'Retail' }));
        fireEvent.click(screen.getByRole('button', { name: 'Preview' }));
        await waitFor(() => expect(screen.getByText(/Dry run result \(nothing saved\)/)).toBeTruthy());
        expect(screen.getByText(/Checked 5, assigned 3/)).toBeTruthy();
      });
    });
    ```
    If the MUI select does not open under jsdom in your setup, replace the two select lines in the second test with `await waitFor(() => expect(startRun).toHaveBeenCalled())` after setting the select through `screen.getByRole('combobox', { name: 'Line of Business' })`, or drop that test and keep the first.

## Completion Check (run by you, not by this spec)

- Apply `aging-bucket-parameter-master` first, then this spec.
- Publish an Aging Bucket configuration, create one rule, then `POST /api/ua/api/debt-collector-assignment/runs` with `dryRun: true`, then `dryRun: false`. A second call with the same `Idempotency-Key` must return the same run.
- `dotnet build`, `dotnet test`, `npm run build`, `npm test` are green.

- [ ] 14. Region criterion (from the FRS Rule Card; Region comes from the Location Master)

  Apply after tasks 1 to 13 and after task 13 of `debt-collector-master`. A rule may now name a **Region**. An account's Region is found by walking up the Location Master tree from its Branch (a Branch is a Location at level 5). The Region is the ancestor at `RegionLevel` (default 1, the top node of the tree that holds your Region, State, City order). All new parameters are optional and trailing, so earlier code and tests still compile.

  Specificity weights become: Branch 8, Region 4, LOB 2, Severity 1. A Branch rule beats a Region rule, and a Region rule beats an LOB-only rule.

  - [ ] 14.1 MODIFY `Finnova.Service/DebtCollection/DebtCollectionOptions.cs`. Add inside the class:
    ```csharp
        /// <summary>Location Master level that is the "Region" (1 = top node). Branches sit at level 5.</summary>
        public int RegionLevel { get; set; } = 1;
    ```
    And in `Finnova.SystemAdminService/appsettings.json`, inside `DebtCollection:AutoAssignment`, add `"RegionLevel": 1`. Confirm the level against your Location Master data before go-live.
  - [ ] 14.2 MODIFY `Finnova.Models/Domain/Entities/DebtCollectionEntities.cs`. In `DebtCollectorAllocationRule`, after `public Guid? BranchId { get; set; }` add:
    ```csharp
        public Guid? RegionId { get; set; }                           // Location Master node at RegionLevel
    ```
  - [ ] 14.3 MODIFY `Finnova.Models/Contracts/DebtCollection/DebtCollectionContracts.cs`
    - `OverdueAccount`: add a trailing parameter so it reads `int OverdueDays, decimal OverdueAmount, int PeriodYear, int PeriodMonth, Guid? RegionId = null);`
    - `CreateAllocationRuleRequest`: add trailing `, Guid? RegionId = null` after `bool? IsActive`.
    - `UpdateAllocationRuleRequest`: add trailing `, Guid? RegionId = null` after `bool IsActive`.
    - `AllocationRuleResponse`: add trailing `, Guid? RegionId` after `DateTime UpdatedAtUtc`.
    - `DebtCollectionReferencesResponse`: add trailing `, List<ReferenceOption> Regions` after `List<string> Severities`.
  - [ ] 14.4 MODIFY `Finnova.Repository/Configuration/DebtCollectionConfigurations.cs`. Replace the rule unique index line with:
    ```csharp
            b.HasIndex(x => new { x.DebtCollectorId, x.DaySlabCode, x.Severity, x.LineOfBusinessId, x.BranchId, x.RegionId }).IsUnique();
    ```
  - [ ] 14.5 CREATE `Finnova.Models/Domain/ValueObjects/LocationRegionMap.cs`
    ```csharp
    namespace Finnova.Models.Domain.ValueObjects;

    public sealed record LocationNode(Guid Id, Guid? ParentId, int Level, bool IsActive);

    /// <summary>Pure: maps each Branch (a Location at the branch level) to its Region (the ancestor at the region level).</summary>
    public static class LocationRegionMap
    {
        public const int BranchLevel = 5;

        public static IReadOnlyDictionary<Guid, Guid> BranchToRegion(
            IReadOnlyList<LocationNode> nodes, int regionLevel, int branchLevel = BranchLevel)
        {
            var byId = nodes.ToDictionary(n => n.Id);
            var map = new Dictionary<Guid, Guid>();
            foreach (var branch in nodes.Where(n => n.Level == branchLevel))
            {
                var current = branch;
                for (var guard = 0; guard < 10 && current is not null; guard++)
                {
                    if (current.Level == regionLevel) { map[branch.Id] = current.Id; break; }
                    current = current.ParentId is { } p && byId.TryGetValue(p, out var parent) ? parent : null!;
                }
            }
            return map;
        }
    }
    ```
  - [ ] 14.6 CREATE `Finnova.Repository/Interfaces/ILocationRegionPort.cs`
    ```csharp
    namespace Finnova.Repository.Interfaces;

    public sealed record RegionRef(Guid Id, string Code, string Name);

    /// <summary>Region lookups over the Location Master tree.</summary>
    public interface ILocationRegionPort
    {
        Task<List<RegionRef>> GetRegionsAsync(CancellationToken ct);
        Task<bool> RegionExistsAsync(Guid id, CancellationToken ct);
        /// <summary>Branch id to Region id, for every active Branch that has a Region ancestor.</summary>
        Task<IReadOnlyDictionary<Guid, Guid>> GetBranchRegionMapAsync(CancellationToken ct);
    }
    ```
  - [ ] 14.7 CREATE `Finnova.Repository/Repositories/LocationRegionPort.cs`
    ```csharp
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;

    namespace Finnova.Repository.Repositories;

    public sealed class LocationRegionPort(FinnovaDbContext db, int regionLevel) : ILocationRegionPort
    {
        public Task<List<RegionRef>> GetRegionsAsync(CancellationToken ct) =>
            db.Locations.AsNoTracking().Where(x => x.IsActive && x.Level == regionLevel)
                .OrderBy(x => x.Name).Select(x => new RegionRef(x.Id, x.Code, x.Name)).ToListAsync(ct);

        public Task<bool> RegionExistsAsync(Guid id, CancellationToken ct) =>
            db.Locations.AsNoTracking().AnyAsync(x => x.Id == id && x.IsActive && x.Level == regionLevel, ct);

        public async Task<IReadOnlyDictionary<Guid, Guid>> GetBranchRegionMapAsync(CancellationToken ct)
        {
            // The Location tree is small (thousands of rows at most): one read, then walk in memory.
            var nodes = await db.Locations.AsNoTracking()
                .Select(x => new LocationNode(x.Id, x.ParentId, x.Level, x.IsActive)).ToListAsync(ct);
            return LocationRegionMap.BranchToRegion(nodes.Where(n => n.IsActive).ToList(), regionLevel);
        }
    }
    ```
  - [ ] 14.8 MODIFY `Finnova.Service/DependencyInjection.cs`. Insert next to the `AllocationRuleGuard` registration:
    ```csharp
    services.AddScoped<Finnova.Repository.Interfaces.ILocationRegionPort>(sp =>
        new Finnova.Repository.Repositories.LocationRegionPort(
            sp.GetRequiredService<Finnova.Repository.Context.FinnovaDbContext>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Finnova.Service.DebtCollection.DebtCollectionOptions>>().Value.RegionLevel));
    ```
  - [ ] 14.9 MODIFY `Finnova.Repository/Interfaces/IDebtCollectionRepository.cs`
    - In `AllocationRuleFilter` add a trailing `, Guid? RegionId = null` after `bool? IsActive`.
    - Replace the `RuleCriteriaExistsAsync` declaration with:
    ```csharp
        Task<bool> RuleCriteriaExistsAsync(Guid collectorId, string daySlabCode, ValueSeverity? severity,
            Guid? lineOfBusinessId, Guid? branchId, Guid? regionId, Guid? excludeId, CancellationToken ct);
    ```
  - [ ] 14.10 MODIFY `Finnova.Repository/Repositories/DebtCollectionRepository.cs`
    - Replace `RuleCriteriaExistsAsync` with:
    ```csharp
        public Task<bool> RuleCriteriaExistsAsync(Guid collectorId, string daySlabCode, ValueSeverity? severity,
            Guid? lineOfBusinessId, Guid? branchId, Guid? regionId, Guid? excludeId, CancellationToken ct) =>
            db.DebtCollectorAllocationRules.AsNoTracking().AnyAsync(x =>
                x.DebtCollectorId == collectorId && x.DaySlabCode == daySlabCode && x.Severity == severity
                && x.LineOfBusinessId == lineOfBusinessId && x.BranchId == branchId && x.RegionId == regionId
                && (excludeId == null || x.Id != excludeId), ct);
    ```
    - In `SearchRulesAsync`, after the `f.LineOfBusinessId` filter line add:
    ```csharp
            if (f.RegionId is { } rg) q = q.Where(x => x.RegionId == rg);
    ```
  - [ ] 14.11 MODIFY `Finnova.Service/DebtCollection/Engine/DebtCollectorAllocationEngine.cs`
    - `AllocationRuleView`: add a trailing parameter so it ends `... Guid? BranchId, int Priority, int? MaxActiveAccounts, Guid? RegionId = null);`
    - Replace `Specificity`:
    ```csharp
        public static int Specificity(AllocationRuleView r) =>
            (r.BranchId is null ? 0 : 8) + (r.RegionId is null ? 0 : 4)
            + (r.LineOfBusinessId is null ? 0 : 2) + (r.Severity is null ? 0 : 1);
    ```
    - In `BuildPool`, after the `r.LineOfBusinessId` condition add:
    ```csharp
                    && (r.RegionId is null || r.RegionId == a.RegionId)
    ```
  - [ ] 14.12 REPLACE `Finnova.Service/DebtCollection/AllocationRuleGuard.cs` with this file (it extends the version from `debt-collector-master` task 13.4):
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;

    namespace Finnova.Service.DebtCollection;

    /// <summary>Reference checks shared by rule create and update (R1.2 to R1.4, Region).</summary>
    public sealed class AllocationRuleGuard(
        IDebtCollectionRepository repository,
        IAgingBucketRepository agingRepository,
        ILineOfBusinessReferencePort lobPort,
        IBranchReferencePort branchPort,
        ILocationRegionPort? regions = null)
    {
        public sealed record Checked(DebtCollectorMaster Collector, Guid? LineOfBusinessId, Guid? BranchId);

        /// <summary>Returns the collector and the rule's effective LOB and Branch (blank values come from the collector).</summary>
        public async Task<Checked> EnsureValidAsync(
            Guid collectorId, string daySlabCode, Guid? lineOfBusinessId, Guid? branchId, Guid? regionId, CancellationToken ct)
        {
            var collector = await repository.GetCollectorAsync(collectorId, ct);
            if (collector is null || !collector.IsActive)
                throw new DebtCollectionValidationException("Debt Collector was not found or is inactive.");

            if (lineOfBusinessId is { } l && collector.LineOfBusinessId is { } cl && l != cl)
                throw new DebtCollectionValidationException("The rule's Line of Business conflicts with the collector's Line of Business.");
            if (branchId is { } b && collector.BranchId is { } cb && b != cb)
                throw new DebtCollectionValidationException("The rule's Branch conflicts with the collector's Branch.");
            var lob = lineOfBusinessId ?? collector.LineOfBusinessId;
            var branch = branchId ?? collector.BranchId;

            var config = await agingRepository.GetCurrentAsync(ct)
                ?? throw new DebtCollectionConflictException("Aging buckets are not configured. Publish an Aging Bucket configuration first.");
            if (!config.DaySlabs.Any(d => d.Code == daySlabCode))
                throw new DebtCollectionValidationException($"Day slab '{daySlabCode}' does not exist in the current Aging Bucket configuration.");

            if (lob is { } lobId && !await lobPort.ExistsActiveAsync(lobId, ct))
                throw new DebtCollectionValidationException("Line of Business was not found or is inactive.");
            if (branch is { } branchGuid && !await branchPort.ExistsActiveAsync(branchGuid, ct))
                throw new DebtCollectionValidationException("Branch was not found or is inactive.");

            if (regionId is { } region)
            {
                if (regions is null || !await regions.RegionExistsAsync(region, ct))
                    throw new DebtCollectionValidationException("Region was not found or is inactive.");
                if (branch is { } br)
                {
                    var map = await regions.GetBranchRegionMapAsync(ct);
                    if (!map.TryGetValue(br, out var actual) || actual != region)
                        throw new DebtCollectionValidationException("The Branch is not in the selected Region.");
                }
            }

            return new Checked(collector, lob, branch);
        }
    }
    ```
  - [ ] 14.13 MODIFY `Finnova.Service/DebtCollection/Commands/AllocationRuleCommands.cs`
    - `CreateAllocationRuleCommand` and `UpdateAllocationRuleCommand`: add a trailing parameter `Guid? RegionId = null` after `string ActingUser`.
    - In both handlers change the `guard.EnsureValidAsync(...)` call to pass `request.RegionId` before `ct`: `EnsureValidAsync(request.DebtCollectorId, slab, request.LineOfBusinessId, request.BranchId, request.RegionId, ct)`.
    - In both handlers change the `RuleCriteriaExistsAsync(...)` call to pass the region before the exclude id: `..., checkedRule.LineOfBusinessId, checkedRule.BranchId, request.RegionId, <null or rule.Id>, ct)`.
    - In the create handler's `new DebtCollectorAllocationRule { ... }` add `RegionId = request.RegionId,`. In the update handler add `rule.RegionId = request.RegionId;` next to `rule.BranchId = ...`.
  - [ ] 14.14 MODIFY `Finnova.Service/Mappers/DebtCollectionMapper.cs`
    - In `ToResponse(this DebtCollectorAllocationRule ...)` add `, r.RegionId` as the last argument (after `r.UpdatedAtUtc`).
    - In `AuditSnapshot` add `r.RegionId,` after `r.BranchId,`.
  - [ ] 14.15 MODIFY `Finnova.Service/DebtCollection/Queries/DebtCollectionQueries.cs`
    - `GetRulesPagedQuery`: add a trailing parameter `Guid? RegionId = null` after `int PageSize`. In its handler pass `request.RegionId` as the last argument of `new AllocationRuleFilter(...)`.
    - `GetAllocationReferencesQueryHandler`: add a trailing constructor parameter `ILocationRegionPort? regions = null`. Before the `return`, add `var regionList = regions is null ? new List<RegionRef>() : await regions.GetRegionsAsync(ct);` and add the trailing argument `regionList.Select(x => new ReferenceOption(x.Id, x.Code, x.Name)).ToList()` to `new DebtCollectionReferencesResponse(...)`.
  - [ ] 14.16 MODIFY `Finnova.Service/DebtCollection/Commands/StartAssignmentRunCommand.cs`
    - Add a trailing constructor parameter to `StartAssignmentRunCommandHandler`: `ILocationRegionPort? regions = null` (after `ILogger<...> logger`).
    - Directly after `var accounts = await source.ReadAsync(...)` add:
    ```csharp
            IReadOnlyDictionary<Guid, Guid> regionOf = regions is null
                ? new Dictionary<Guid, Guid>()
                : await regions.GetBranchRegionMapAsync(ct);
            accounts = accounts
                .Select(a => a with { RegionId = regionOf.TryGetValue(a.BranchId, out var rg) ? rg : null })
                .ToList();
    ```
    - In the rule-view loop from `debt-collector-master` task 13.7, add after the Branch conflict line:
    ```csharp
                if (r.RegionId is { } rr && c.BranchId is { } cbr && (!regionOf.TryGetValue(cbr, out var cr) || cr != rr)) continue;
    ```
      and pass `r.RegionId` as the last argument of `new AllocationRuleView(...)`.
  - [ ] 14.17 MODIFY `Finnova.SystemAdminService/Controllers/DebtCollectorAssignmentController.cs`
    - `GetRules`: add the query parameter `[FromQuery] Guid? regionId` before `page` and pass `regionId` as the last argument of `GetRulesPagedQuery` (after `pageSize`).
    - `CreateRule`: pass `GetActor(), r.RegionId` as the last two arguments of `CreateAllocationRuleCommand`.
    - `UpdateRule`: pass `GetActor(), r.RegionId` as the last two arguments of `UpdateAllocationRuleCommand`.
  - [ ] 14.18 MODIFY the UI (`E:\Finnova\Finnova-UI\Finnova-UI\src`)
    - `models/debtCollection.ts`: add `regionId: string | null;` to `AllocationRule`, `CreateRuleRequest`, and `UpdateRuleRequest`; add `regions: ReferenceOption[];` to `References`.
    - `services/mock/debtCollection.service.ts`: in `getReferences` add `regions: [{ id: 'rg1', code: 'NORTH', label: 'North' }],`; in `createRule` add `regionId: req.regionId,` to the new rule object; in `updateRule` add `regionId: req.regionId,` to the `Object.assign` object.
    - `pages/AllocationRules.tsx`: add `regionId: null` to `EMPTY`; add `regionId: r.regionId` in `openEdit`; add `regionId: form.regionId` to the `updateRule` call; add a select after the Line of Business select:
    ```tsx
                  <TextField select label="Region (optional)" value={form.regionId ?? ''}
                    onChange={(e) => setForm({ ...form, regionId: e.target.value || null })}>
                    <MenuItem value="">Any</MenuItem>
                    {refs?.regions.map((r) => <MenuItem key={r.id} value={r.id}>{r.label}</MenuItem>)}
                  </TextField>
    ```
  - [ ] 14.19 CREATE `Finnova.Tests/Unit/LocationRegionMapTests.cs`
    ```csharp
    using Finnova.Models.Domain.ValueObjects;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class LocationRegionMapTests
    {
        private static readonly Guid North = Guid.NewGuid(), Delhi = Guid.NewGuid(), City = Guid.NewGuid(),
            Zone = Guid.NewGuid(), BranchA = Guid.NewGuid(), South = Guid.NewGuid(), BranchB = Guid.NewGuid();

        private static List<LocationNode> Tree() => new()
        {
            new(North, null, 1, true), new(Delhi, North, 2, true), new(City, Delhi, 3, true),
            new(Zone, City, 4, true), new(BranchA, Zone, 5, true),
            new(South, null, 1, true), new(BranchB, South, 5, true),      // a branch directly under a region is also found
        };

        [Fact]
        public void Branch_MapsToItsRegionAncestor()
        {
            var map = LocationRegionMap.BranchToRegion(Tree(), regionLevel: 1);
            Assert.Equal(North, map[BranchA]);
            Assert.Equal(South, map[BranchB]);
        }

        [Fact]
        public void OtherRegionLevel_IsHonoured()
        {
            var map = LocationRegionMap.BranchToRegion(Tree(), regionLevel: 2);
            Assert.Equal(Delhi, map[BranchA]);
            Assert.False(map.ContainsKey(BranchB));      // no level-2 ancestor
        }

        [Fact]
        public void BrokenParentLink_IsSkippedWithoutError()
        {
            var nodes = new List<LocationNode> { new(BranchA, Guid.NewGuid(), 5, true) };
            Assert.Empty(LocationRegionMap.BranchToRegion(nodes, 1));
        }
    }
    ```
  - [ ] 14.20 MODIFY `Finnova.Tests/Unit/DebtCollectorAllocationEngineTests.cs`. Add this test inside the class:
    ```csharp
        [Fact]
        public void Specificity_Order_IsBranchThenRegionThenLobThenSeverity()
        {
            var region = Guid.NewGuid();
            var acct = Account(1) with { RegionId = region };
            var rules = new[]
            {
                Rule("LOBONLY", C1, lob: Lob),
                new AllocationRuleView(Guid.NewGuid(), "REG", C2, "B1", null, null, null, 100, null, region),
            };
            Assert.Equal(C2, Run(new[] { acct }, rules)[0].DebtCollectorId);          // Region beats LOB-only

            var withBranch = rules.Append(Rule("BR", C3, branch: BranchA)).ToArray();
            Assert.Equal(C3, Run(new[] { acct }, withBranch)[0].DebtCollectorId);     // Branch beats Region

            var otherRegion = Account(1) with { RegionId = Guid.NewGuid() };
            Assert.Equal(C1, Run(new[] { otherRegion }, rules)[0].DebtCollectorId);    // Region rule does not match
        }
    ```
