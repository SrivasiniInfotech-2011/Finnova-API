# Implementation Plan: Debt Collector Dues Reassignment (FINNOVA-69)

## Overview

Copy/paste plan. Backend root: `e:\Finnova\Finnova-API`. Frontend root: `E:\Finnova\Finnova-UI\Finnova-UI`. Apply tasks in order. `CREATE` blocks are full files. `MODIFY` blocks give an exact snippet and an anchor. Paths use `/`; keep your OS separators.

**Apply first, in this order:** `aging-bucket-parameter-master`, `debt-collector-master` (with its task 13), `debt-collector-auto-assignment` (with its task 14, the Region criterion). This plan uses their types: `DebtCollectorAssignment`, `DebtCollectorAssignmentHistory`, `IDebtCollectionRepository`, `IOverdueAccountSource`, `DebtCollectorScope`, `AgingBucketSnapshot`, `BucketCategory`, `ILocationRegionPort`.

After backend task 8, run:

```
dotnet ef migrations add AddDebtCollectorDueTransfers --project Finnova.Repository --startup-project Finnova.SystemAdminService
dotnet ef database update --project Finnova.Repository --startup-project Finnova.SystemAdminService
```

> **Implementation status (2026-12-06):** UI implemented in Finnova-UI on branch `feature/FINNOVA-29-debt-collection` (repo naming: `*.model.ts`, `interfaces/*.interface.ts`, `mock/*.mock.ts`, `real/*.real.ts`). API implemented on branch `feature/FINNOVA-29-debt-collection` together with `debt-collector-master`, `debt-collector-auto-assignment` and `debt-collector-dues-reassignment`, with one EF migration `AddDebtCollectionFeatures` (idempotent SQL in `docs/DebtCollection/AddDebtCollectionFeatures.sql`). Where the code in the repository differs from a block below, **the repository is authoritative**. Fixes made while implementing: Category moves read the slab-to-Category map from every Current aging scope.

## Tasks

- [ ] 1. Backend domain: reason codes, entity, column additions
  - [ ] 1.1 MODIFY `Finnova.Models/Domain/ValueObjects/AssignmentReasonCodes.cs`. Add inside the class:
    ```csharp
        public const string ManualTransfer = "MANUAL_TRANSFER";
        public const string ManualCategory = "MANUAL_CATEGORY";
    ```
  - [ ] 1.2 MODIFY `Finnova.Models/Domain/Entities/DebtCollectionEntities.cs`
    - In `DebtCollectorAssignment` add, after `AssignedBy`:
    ```csharp
        public BucketCategory? CategoryOverride { get; set; }         // set by a manual Category move (FINNOVA-69)
    ```
    - In `DebtCollectorAssignmentHistory` add, after `OverdueDays`:
    ```csharp
        public Guid? TransferId { get; set; }                         // manual transfer header (FINNOVA-69)
        public DateOnly? EffectiveDate { get; set; }
        public decimal? OverdueAmount { get; set; }
    ```
    - Add this class at the end of the file:
    ```csharp
    /// <summary>One saved manual dues move (append only). Table "debt_collector_due_transfers".</summary>
    public class DebtCollectorDueTransfer
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string IdempotencyKey { get; set; } = string.Empty;    // max 200, unique
        public Guid LineOfBusinessId { get; set; }
        public Guid? BranchId { get; set; }
        public Guid FromDebtCollectorId { get; set; }
        public Guid? ToDebtCollectorId { get; set; }                  // exactly one of ToDebtCollectorId / ToCategory
        public BucketCategory? ToCategory { get; set; }
        public int DemandPeriodYear { get; set; }
        public int DemandPeriodMonth { get; set; }
        public DateOnly EffectiveDate { get; set; }
        public string Remarks { get; set; } = string.Empty;           // max 500
        public int AccountCount { get; set; }
        public decimal TotalAmount { get; set; }
        public string ActorId { get; set; } = string.Empty;           // max 100
        public string CorrelationId { get; set; } = string.Empty;     // max 100
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
    ```
    Add `using Finnova.Models.Domain.Enums;` at the top if it is not already there.

- [ ] 2. Backend domain: exceptions
  - [ ] 2.1 CREATE `Finnova.Models/Domain/Exceptions/DueTransferExceptions.cs`
    ```csharp
    namespace Finnova.Models.Domain.Exceptions;

    /// <summary>Maps to ERR-DCT-400.</summary>
    public class DueTransferValidationException(string message) : Exception(message);

    /// <summary>Maps to ERR-DCT-404.</summary>
    public class DueTransferNotFoundException(string message) : Exception(message);

    /// <summary>Maps to ERR-DCT-409.</summary>
    public class DueTransferConflictException(string message) : Exception(message);
    ```

- [ ] 3. Backend contracts
  - [ ] 3.1 CREATE `Finnova.Models/Contracts/DueTransfer/DueTransferContracts.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Contracts.DueTransfer;

    public sealed record TransferCandidate(
        Guid AccountId, string? AccountDisplay, Guid BranchId, string DaySlabCode, ValueSeverity Severity,
        int OverdueDays, decimal OverdueAmount, string Source, BucketCategory? CategoryOverride);

    public sealed record TransferCandidatesResponse(
        Guid LineOfBusinessId, Guid? BranchId, Guid DebtCollectorId, string DebtCollectorCode, string DebtCollectorName,
        int PeriodYear, int PeriodMonth, int TotalCount, decimal TotalAmount,
        List<TransferCandidate> Items, int Page, int PageSize, int TotalPages);

    public sealed record TransferTargetOption(Guid Id, string Code, string Name);

    public sealed record MoveDuesRequest(
        Guid LineOfBusinessId, Guid? BranchId, Guid FromDebtCollectorId,
        Guid? ToDebtCollectorId, BucketCategory? ToCategory,
        bool SelectAll, List<Guid>? AccountIds, string? Remarks);

    public sealed record TransferResponse(
        Guid Id, string IdempotencyKey, Guid LineOfBusinessId, Guid? BranchId,
        Guid FromDebtCollectorId, string? FromDebtCollectorCode, Guid? ToDebtCollectorId, string? ToDebtCollectorCode,
        BucketCategory? ToCategory, int DemandPeriodYear, int DemandPeriodMonth, DateOnly EffectiveDate,
        string Remarks, int AccountCount, decimal TotalAmount, string ActorId, DateTime CreatedAtUtc);

    public sealed record TransferLineResponse(
        Guid AccountId, string? AccountDisplay, string? FromDebtCollectorCode, string? ToDebtCollectorCode,
        string? DaySlabCode, int? OverdueDays, decimal? OverdueAmount, string ReasonCode);

    public sealed record TransferDetailResponse(TransferResponse Transfer, List<TransferLineResponse> Lines);
    ```
  - [ ] 3.2 MODIFY `Finnova.Models/Contracts/DebtCollection/DebtCollectionContracts.cs`
    - `AssignmentResponse`: add a trailing parameter `, BucketCategory? CategoryOverride = null` after `DateTime? ReleasedAtUtc`.
    - `AssignmentHistoryResponse`: add trailing `, Guid? TransferId = null, decimal? OverdueAmount = null` after `int? OverdueDays`.
  - [ ] 3.3 MODIFY `Finnova.Service/Mappers/DebtCollectionMapper.cs`
    - In `ToResponse(this DebtCollectorAssignment ...)` add `, a.CategoryOverride` as the last argument.
    - In `ToResponse(this DebtCollectorAssignmentHistory ...)` add `, h.TransferId, h.OverdueAmount` as the last arguments.

- [ ] 4. Backend EF configuration, DbContext, program seed
  - [ ] 4.1 CREATE `Finnova.Repository/Configuration/DebtCollectorDueTransferConfiguration.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    namespace Finnova.Repository.Configuration;

    public class DebtCollectorDueTransferConfiguration : IEntityTypeConfiguration<DebtCollectorDueTransfer>
    {
        public void Configure(EntityTypeBuilder<DebtCollectorDueTransfer> b)
        {
            b.ToTable("debt_collector_due_transfers");
            b.HasKey(x => x.Id);
            b.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(200);
            b.Property(x => x.Remarks).IsRequired().HasMaxLength(500);
            b.Property(x => x.TotalAmount).HasColumnType("decimal(19,2)");
            b.Property(x => x.ActorId).IsRequired().HasMaxLength(100);
            b.Property(x => x.CorrelationId).IsRequired().HasMaxLength(100);
            b.HasIndex(x => x.IdempotencyKey).IsUnique();
            b.HasIndex(x => new { x.LineOfBusinessId, x.CreatedAtUtc });
            b.HasIndex(x => x.FromDebtCollectorId);
            b.HasIndex(x => x.ToDebtCollectorId);
        }
    }
    ```
  - [ ] 4.2 MODIFY `Finnova.Repository/Configuration/DebtCollectionConfigurations.cs`. In `DebtCollectorAssignmentHistoryConfiguration.Configure` add:
    ```csharp
            b.Property(x => x.OverdueAmount).HasColumnType("decimal(19,2)");
            b.HasIndex(x => x.TransferId);
    ```
  - [ ] 4.3 MODIFY `Finnova.Repository/Context/FinnovaDbContext.cs`. Insert after the other debt collection sets:
    ```csharp
    public DbSet<DebtCollectorDueTransfer> DebtCollectorDueTransfers => Set<DebtCollectorDueTransfer>();
    ```
  - [ ] 4.4 MODIFY `Finnova.Repository/Configuration/ScreenProgramConfiguration.cs`. Add a seed line at the end of the `HasData(...)` list with the next free number (30 if 26 to 29 are used by the other specs). Change the previous last line's closing `);` to `,`:
    ```csharp
            Seed(30, "DebtCollectorTransfer", "Debt Collector Dues Reassignment", seeded, "Collections"));
    ```

- [ ] 5. Backend repository and DI
  - [ ] 5.1 CREATE `Finnova.Repository/Interfaces/IDebtCollectorTransferRepository.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;

    namespace Finnova.Repository.Interfaces;

    public sealed record TransferFilter(
        Guid? LineOfBusinessId, Guid? BranchId, Guid? FromDebtCollectorId, Guid? ToDebtCollectorId,
        DateTime? FromUtc, DateTime? ToUtc);

    public interface IDebtCollectorTransferRepository
    {
        /// <summary>Active assignments of the source collector in the given demand period. Tracked.</summary>
        Task<List<DebtCollectorAssignment>> GetActiveForTransferAsync(
            Guid lineOfBusinessId, Guid? branchId, Guid fromCollectorId, int year, int month,
            IReadOnlyCollection<Guid>? accountIds, CancellationToken ct);

        Task<(List<DebtCollectorAssignment> Items, int Total, decimal TotalAmount)> SearchCandidatesAsync(
            Guid lineOfBusinessId, Guid? branchId, Guid collectorId, int year, int month,
            int page, int pageSize, CancellationToken ct);

        /// <summary>Account display text from the Demand rows of the given revisions.</summary>
        Task<Dictionary<Guid, string>> GetAccountDisplaysAsync(
            IReadOnlyCollection<Guid> revisionIds, IReadOnlyCollection<Guid> accountIds, CancellationToken ct);

        Task<DebtCollectorDueTransfer?> GetByKeyAsync(string idempotencyKey, CancellationToken ct);
        Task<DebtCollectorDueTransfer?> GetAsync(Guid id, CancellationToken ct);
        /// <summary>Inserts and saves. Returns false when the idempotency key already exists.</summary>
        Task<bool> TryAddAsync(DebtCollectorDueTransfer transfer, CancellationToken ct);
        Task<(List<DebtCollectorDueTransfer> Items, int Total)> SearchAsync(
            TransferFilter filter, int page, int pageSize, CancellationToken ct);
        Task<List<DebtCollectorAssignmentHistory>> GetHistoryAsync(Guid transferId, CancellationToken ct);
    }
    ```
  - [ ] 5.2 CREATE `Finnova.Repository/Repositories/DebtCollectorTransferRepository.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;

    namespace Finnova.Repository.Repositories;

    public class DebtCollectorTransferRepository(FinnovaDbContext db) : IDebtCollectorTransferRepository
    {
        private IQueryable<DebtCollectorAssignment> ActiveOf(
            Guid lob, Guid? branch, Guid collector, int year, int month, bool tracked)
        {
            var q = tracked ? db.DebtCollectorAssignments.AsQueryable() : db.DebtCollectorAssignments.AsNoTracking();
            q = q.Where(x => x.Status == AssignmentStatus.Active && x.LineOfBusinessId == lob
                             && x.DebtCollectorId == collector && x.DemandPeriodYear == year && x.DemandPeriodMonth == month);
            if (branch is { } b) q = q.Where(x => x.BranchId == b);
            return q;
        }

        public async Task<List<DebtCollectorAssignment>> GetActiveForTransferAsync(
            Guid lineOfBusinessId, Guid? branchId, Guid fromCollectorId, int year, int month,
            IReadOnlyCollection<Guid>? accountIds, CancellationToken ct)
        {
            var q = ActiveOf(lineOfBusinessId, branchId, fromCollectorId, year, month, tracked: true);
            if (accountIds is null) return await q.OrderBy(x => x.AccountId).ToListAsync(ct);

            var result = new List<DebtCollectorAssignment>();
            foreach (var chunk in accountIds.Chunk(2000))          // keep the IN list small
                result.AddRange(await q.Where(x => chunk.Contains(x.AccountId)).ToListAsync(ct));
            return result.OrderBy(x => x.AccountId).ToList();
        }

        public async Task<(List<DebtCollectorAssignment> Items, int Total, decimal TotalAmount)> SearchCandidatesAsync(
            Guid lineOfBusinessId, Guid? branchId, Guid collectorId, int year, int month,
            int page, int pageSize, CancellationToken ct)
        {
            var q = ActiveOf(lineOfBusinessId, branchId, collectorId, year, month, tracked: false);
            var total = await q.CountAsync(ct);
            var sum = total == 0 ? 0m : await q.SumAsync(x => x.OverdueAmount, ct);
            var items = await q.OrderByDescending(x => x.OverdueDays).ThenBy(x => x.AccountId)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return (items, total, sum);
        }

        public async Task<Dictionary<Guid, string>> GetAccountDisplaysAsync(
            IReadOnlyCollection<Guid> revisionIds, IReadOnlyCollection<Guid> accountIds, CancellationToken ct)
        {
            var result = new Dictionary<Guid, string>();
            if (revisionIds.Count == 0) return result;
            var revisions = revisionIds.ToList();
            foreach (var chunk in accountIds.Distinct().Chunk(2000))
            {
                var rows = await db.DemandRows.AsNoTracking()
                    .Where(x => revisions.Contains(x.DemandRunRevisionId) && chunk.Contains(x.AccountId))
                    .Select(x => new { x.AccountId, x.AccountDisplay }).Distinct().ToListAsync(ct);
                foreach (var r in rows) result.TryAdd(r.AccountId, r.AccountDisplay);
            }
            return result;
        }

        public Task<DebtCollectorDueTransfer?> GetByKeyAsync(string idempotencyKey, CancellationToken ct) =>
            db.DebtCollectorDueTransfers.AsNoTracking().FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);

        public Task<DebtCollectorDueTransfer?> GetAsync(Guid id, CancellationToken ct) =>
            db.DebtCollectorDueTransfers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

        public async Task<bool> TryAddAsync(DebtCollectorDueTransfer transfer, CancellationToken ct)
        {
            db.DebtCollectorDueTransfers.Add(transfer);
            try
            {
                await db.SaveChangesAsync(ct);
                return true;
            }
            catch (DbUpdateException)
            {
                db.Entry(transfer).State = EntityState.Detached;   // lost the race on the unique key
                return false;
            }
        }

        public async Task<(List<DebtCollectorDueTransfer> Items, int Total)> SearchAsync(
            TransferFilter f, int page, int pageSize, CancellationToken ct)
        {
            var q = db.DebtCollectorDueTransfers.AsNoTracking().AsQueryable();
            if (f.LineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
            if (f.BranchId is { } b) q = q.Where(x => x.BranchId == b);
            if (f.FromDebtCollectorId is { } from) q = q.Where(x => x.FromDebtCollectorId == from);
            if (f.ToDebtCollectorId is { } to) q = q.Where(x => x.ToDebtCollectorId == to);
            if (f.FromUtc is { } fu) q = q.Where(x => x.CreatedAtUtc >= fu);
            if (f.ToUtc is { } tu) q = q.Where(x => x.CreatedAtUtc < tu);
            var total = await q.CountAsync(ct);
            var items = await q.OrderByDescending(x => x.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return (items, total);
        }

        public Task<List<DebtCollectorAssignmentHistory>> GetHistoryAsync(Guid transferId, CancellationToken ct) =>
            db.DebtCollectorAssignmentHistory.AsNoTracking().Where(x => x.TransferId == transferId)
                .OrderBy(x => x.AccountId).ToListAsync(ct);
    }
    ```
  - [ ] 5.3 MODIFY `Finnova.Repository/DependencyInjection.cs`. Insert before `return services;`:
    ```csharp
    services.AddScoped<IDebtCollectorTransferRepository, DebtCollectorTransferRepository>();
    ```

- [ ] 6. Backend pure planner
  - [ ] 6.1 CREATE `Finnova.Service/DueTransfer/ManualTransferPlanner.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Service.DebtCollectorMaster.Rules;

    namespace Finnova.Service.DueTransfer;

    public sealed record TransferAccount(
        Guid AssignmentId, Guid AccountId, Guid LobId, Guid BranchId, Guid? RegionId, Guid FromCollectorId,
        string DaySlabCode, decimal Amount);

    public sealed record TransferCollector(Guid Id, Guid? LobId, Guid? BranchId);

    public sealed record TransferRule(
        Guid Id, string Code, Guid CollectorId, string DaySlabCode, Guid? LobId, Guid? BranchId, Guid? RegionId, int Priority);

    public sealed record TransferMove(TransferAccount Account, Guid ToCollectorId, Guid? RuleId, string ReasonCode);

    public sealed record TransferPlan(IReadOnlyList<TransferMove> Moves, IReadOnlyList<string> Errors, bool CategoryNotPossible)
    {
        public bool IsValid => Errors.Count == 0;
    }

    /// <summary>Pure planner for manual dues moves (requirements R2, R3). No I/O.</summary>
    public static class ManualTransferPlanner
    {
        public const string CategoryNotPossibleMessage =
            "Category-wise transfer is not possible for this Line of Business and Branch.";

        public static TransferPlan PlanToCollector(
            IReadOnlyList<TransferAccount> accounts, Guid targetId, IReadOnlyDictionary<Guid, TransferCollector> activeCollectors)
        {
            var errors = new List<string>();
            if (!activeCollectors.TryGetValue(targetId, out var target))
                return new TransferPlan(Array.Empty<TransferMove>(), new[] { "Target Debt Collector was not found or is inactive." }, false);

            if (accounts.Any(a => a.FromCollectorId == targetId))
                errors.Add("The target Debt Collector must differ from the source Debt Collector.");

            var uncovered = accounts
                .Where(a => !DebtCollectorScope.Covers(target.LobId, target.BranchId, a.LobId, a.BranchId))
                .OrderBy(a => a.AccountId).Take(10).ToList();
            if (uncovered.Count > 0)
                errors.Add("The target Debt Collector does not cover the Line of Business and Branch of these accounts: "
                           + string.Join(", ", uncovered.Select(a => a.AccountId)));

            if (errors.Count > 0) return new TransferPlan(Array.Empty<TransferMove>(), errors, false);

            var moves = accounts.OrderBy(a => a.AccountId)
                .Select(a => new TransferMove(a, targetId, null, AssignmentReasonCodes.ManualTransfer)).ToList();
            return new TransferPlan(moves, Array.Empty<string>(), false);
        }

        public static TransferPlan PlanToCategory(
            IReadOnlyList<TransferAccount> accounts, BucketCategory category,
            IReadOnlyList<TransferRule> rules, IReadOnlyDictionary<string, BucketCategory> slabCategory,
            IReadOnlyDictionary<Guid, TransferCollector> activeCollectors, IReadOnlyDictionary<Guid, int> startingLoad)
        {
            var load = new Dictionary<Guid, int>(startingLoad);
            var moves = new List<TransferMove>(accounts.Count);

            foreach (var a in accounts.OrderBy(x => x.AccountId))
            {
                var best = rules
                    .Where(r => slabCategory.TryGetValue(r.DaySlabCode, out var c) && c == category
                                && r.CollectorId != a.FromCollectorId
                                && activeCollectors.TryGetValue(r.CollectorId, out var col)
                                && DebtCollectorScope.Covers(col.LobId, col.BranchId, a.LobId, a.BranchId)
                                && (r.LobId is null || r.LobId == a.LobId)
                                && (r.BranchId is null || r.BranchId == a.BranchId)
                                && (r.RegionId is null || r.RegionId == a.RegionId))
                    .OrderBy(r => load.GetValueOrDefault(r.CollectorId))
                    .ThenBy(r => r.Priority)
                    .ThenBy(r => r.Code, StringComparer.Ordinal)
                    .FirstOrDefault();

                if (best is null)
                    return new TransferPlan(Array.Empty<TransferMove>(), new[] { CategoryNotPossibleMessage }, true);

                load[best.CollectorId] = load.GetValueOrDefault(best.CollectorId) + 1;
                load[a.FromCollectorId] = Math.Max(0, load.GetValueOrDefault(a.FromCollectorId) - 1);
                moves.Add(new TransferMove(a, best.CollectorId, best.Id, AssignmentReasonCodes.ManualCategory));
            }

            return new TransferPlan(moves, Array.Empty<string>(), false);
        }
    }
    ```

- [ ] 7. Backend service slice
  - [ ] 7.1 CREATE `Finnova.Service/DueTransfer/Mappers/DueTransferMapper.cs`
    ```csharp
    using Finnova.Models.Contracts.DueTransfer;
    using Finnova.Models.Domain.Entities;

    namespace Finnova.Service.DueTransfer.Mappers;

    public static class DueTransferMapper
    {
        private static string? CodeOf(IReadOnlyDictionary<Guid, DebtCollectorMaster> map, Guid? id) =>
            id is { } g && map.TryGetValue(g, out var c) ? c.Code : null;

        public static TransferResponse ToResponse(
            this DebtCollectorDueTransfer t, IReadOnlyDictionary<Guid, DebtCollectorMaster> collectors) => new(
            t.Id, t.IdempotencyKey, t.LineOfBusinessId, t.BranchId, t.FromDebtCollectorId, CodeOf(collectors, t.FromDebtCollectorId),
            t.ToDebtCollectorId, CodeOf(collectors, t.ToDebtCollectorId), t.ToCategory, t.DemandPeriodYear, t.DemandPeriodMonth,
            t.EffectiveDate, t.Remarks, t.AccountCount, t.TotalAmount, t.ActorId, t.CreatedAtUtc);
    }
    ```
  - [ ] 7.2 CREATE `Finnova.Service/DueTransfer/Commands/MoveDuesCommand.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Models.Contracts.DueTransfer;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.DemandProcessing.Ports;
    using Finnova.Service.DueTransfer.Mappers;
    using MediatR;

    namespace Finnova.Service.DueTransfer.Commands;

    public sealed record MoveDuesCommand(
        Guid LineOfBusinessId, Guid? BranchId, Guid FromDebtCollectorId, Guid? ToDebtCollectorId, BucketCategory? ToCategory,
        bool SelectAll, IReadOnlyList<Guid>? AccountIds, string? Remarks, string? IdempotencyKey,
        string ActorId, string CorrelationId) : IRequest<TransferDetailResponse>;

    public class MoveDuesCommandValidator : AbstractValidator<MoveDuesCommand>
    {
        public const int MaxAccounts = 10_000;

        public MoveDuesCommandValidator()
        {
            RuleFor(x => x.LineOfBusinessId).NotEmpty().WithMessage("Line of Business is required.");
            RuleFor(x => x.FromDebtCollectorId).NotEmpty().WithMessage("Source Debt Collector is required.");
            RuleFor(x => x).Must(x => x.ToDebtCollectorId.HasValue != x.ToCategory.HasValue)
                .WithMessage("Choose either a new Debt Collector or a new Category, not both and not neither.");
            RuleFor(x => x.ToCategory).IsInEnum().When(x => x.ToCategory.HasValue).WithMessage("Category is invalid.");
            RuleFor(x => x.Remarks).NotEmpty().WithMessage("Remarks are required.")
                .MaximumLength(500).WithMessage("Remarks must not exceed 500 characters.");
            RuleFor(x => x).Must(x => x.SelectAll || (x.AccountIds is { Count: > 0 }))
                .WithMessage("Select at least one account, or select all.");
            RuleFor(x => x.AccountIds).Must(ids => ids is null || ids.Count <= MaxAccounts)
                .WithMessage($"At most {MaxAccounts} accounts can be moved at once.");
            RuleFor(x => x.IdempotencyKey).MaximumLength(200);
            RuleFor(x => x.ActorId).NotEmpty();
        }
    }

    public sealed class MoveDuesCommandHandler(
        IDebtCollectorTransferRepository transfers,
        IDebtCollectionRepository collectionRepository,
        IOverdueAccountSource source,
        IAgingBucketRepository agingRepository,
        ILineOfBusinessReferencePort lobPort,
        IBranchReferencePort branchPort,
        IClock clock,
        ILocationRegionPort? regions = null)
        : IRequestHandler<MoveDuesCommand, TransferDetailResponse>
    {
        private static readonly TimeZoneInfo BusinessZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        private const int BatchSize = 1000;

        public async Task<TransferDetailResponse> Handle(MoveDuesCommand request, CancellationToken ct)
        {
            if (!await lobPort.ExistsActiveAsync(request.LineOfBusinessId, ct))
                throw new DueTransferValidationException("Line of Business was not found or is inactive.");
            if (request.BranchId is { } br && !await branchPort.ExistsActiveAsync(br, ct))
                throw new DueTransferValidationException("Branch was not found or is inactive.");

            var key = request.IdempotencyKey ?? $"transfer:{Guid.NewGuid():N}";
            if (await transfers.GetByKeyAsync(key, ct) is { } stored)
                return await BuildDetailAsync(stored, ct);

            var from = await collectionRepository.GetCollectorAsync(request.FromDebtCollectorId, ct)
                ?? throw new DueTransferValidationException("Source Debt Collector was not found.");

            var period = await source.GetLatestCompletedAsync(request.LineOfBusinessId, ct)
                ?? throw new DueTransferNotFoundException("No completed Demand run was found for the Line of Business.");

            var now = clock.UtcNow;
            var effective = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, BusinessZone));

            IReadOnlyDictionary<string, BucketCategory> slabCategory = new Dictionary<string, BucketCategory>();
            if (request.ToCategory is not null)
            {
                var config = await agingRepository.GetCurrentAsync(ct)
                    ?? throw new DueTransferConflictException("Aging buckets are not configured. Publish an Aging Bucket configuration first.");
                slabCategory = config.DaySlabs.ToDictionary(d => d.Code, d => d.Category);
            }

            await using var tx = await collectionRepository.BeginTransactionAsync(ct);

            // Re-read inside the transaction so a concurrent assignment run cannot slip past the check (R4.2).
            var ids = request.SelectAll ? null : request.AccountIds!.Distinct().ToList();
            var assignments = await transfers.GetActiveForTransferAsync(
                request.LineOfBusinessId, request.BranchId, request.FromDebtCollectorId, period.Year, period.Month, ids, ct);
            if (assignments.Count == 0)
                throw new DueTransferConflictException("No dues of this Debt Collector were found in the latest Demand period.");
            if (ids is not null && assignments.Count != ids.Count)
                throw new DueTransferConflictException(
                    "Some selected accounts are no longer assigned to this Debt Collector. Reload the list and try again.");
            if (assignments.Count > MoveDuesCommandValidator.MaxAccounts)
                throw new DueTransferValidationException($"At most {MoveDuesCommandValidator.MaxAccounts} accounts can be moved at once.");

            var regionOf = regions is null ? new Dictionary<Guid, Guid>() : (IReadOnlyDictionary<Guid, Guid>)await regions.GetBranchRegionMapAsync(ct);
            var accounts = assignments.Select(a => new TransferAccount(
                a.Id, a.AccountId, a.LineOfBusinessId, a.BranchId,
                regionOf.TryGetValue(a.BranchId, out var rg) ? rg : null, a.DebtCollectorId, a.DaySlabCode, a.OverdueAmount)).ToList();

            var activeCollectors = (await collectionRepository.GetActiveCollectorsAsync(ct))
                .ToDictionary(c => c.Id, c => new TransferCollector(c.Id, c.LineOfBusinessId, c.BranchId));

            TransferPlan plan;
            if (request.ToDebtCollectorId is { } toId)
            {
                plan = ManualTransferPlanner.PlanToCollector(accounts, toId, activeCollectors);
            }
            else
            {
                var rules = (await collectionRepository.GetActiveRulesAsync(ct))
                    .Select(r => new TransferRule(r.Id, r.Code, r.DebtCollectorId, r.DaySlabCode,
                        r.LineOfBusinessId, r.BranchId, r.RegionId, r.Priority)).ToList();
                var load = await collectionRepository.GetActiveLoadByCollectorAsync(ct);
                plan = ManualTransferPlanner.PlanToCategory(accounts, request.ToCategory!.Value, rules, slabCategory, activeCollectors, load);
            }

            if (!plan.IsValid)
            {
                var message = string.Join(" ", plan.Errors);
                throw plan.CategoryNotPossible ? new DueTransferConflictException(message) : new DueTransferValidationException(message);
            }

            var header = new DebtCollectorDueTransfer
            {
                IdempotencyKey = key, LineOfBusinessId = request.LineOfBusinessId, BranchId = request.BranchId,
                FromDebtCollectorId = request.FromDebtCollectorId, ToDebtCollectorId = request.ToDebtCollectorId,
                ToCategory = request.ToCategory, DemandPeriodYear = period.Year, DemandPeriodMonth = period.Month,
                EffectiveDate = effective, Remarks = request.Remarks!.Trim(), AccountCount = plan.Moves.Count,
                TotalAmount = assignments.Sum(a => a.OverdueAmount), ActorId = request.ActorId,
                CorrelationId = request.CorrelationId, CreatedAtUtc = now,
            };
            if (!await transfers.TryAddAsync(header, ct))
            {
                // A concurrent request with the same key won. Roll back ours (no commit) and return the stored one.
                return await BuildDetailAsync((await transfers.GetByKeyAsync(key, ct))!, ct);
            }

            await ApplyAsync(header, plan, assignments, request, now, effective, ct);
            await tx.CommitAsync(ct);

            return await BuildDetailAsync(header, ct);
        }

        private async Task ApplyAsync(
            DebtCollectorDueTransfer header, TransferPlan plan, List<DebtCollectorAssignment> assignments,
            MoveDuesCommand request, DateTime now, DateOnly effective, CancellationToken ct)
        {
            var byId = assignments.ToDictionary(a => a.Id);
            var pending = 0;
            async Task FlushAsync(bool force = false)
            {
                if (pending >= BatchSize || (force && pending > 0))
                {
                    await collectionRepository.SaveChangesAsync(ct);
                    pending = 0;
                }
            }

            // Phase 1: close the old assignments first so the unique filtered index never sees two Active rows.
            foreach (var m in plan.Moves)
            {
                var old = byId[m.Account.AssignmentId];
                old.Status = AssignmentStatus.Superseded;
                old.ReleasedAtUtc = now;
                pending++;
                await FlushAsync();
            }
            await FlushAsync(force: true);

            // Phase 2: new Manual assignments and history rows.
            foreach (var m in plan.Moves)
            {
                var old = byId[m.Account.AssignmentId];
                var fresh = new DebtCollectorAssignment
                {
                    AccountId = old.AccountId, CustomerId = old.CustomerId, BranchId = old.BranchId,
                    LineOfBusinessId = old.LineOfBusinessId, DebtCollectorId = m.ToCollectorId,
                    DaySlabCode = old.DaySlabCode, Severity = old.Severity, OverdueDays = old.OverdueDays,
                    OverdueAmount = old.OverdueAmount, DemandPeriodYear = old.DemandPeriodYear,
                    DemandPeriodMonth = old.DemandPeriodMonth, Status = AssignmentStatus.Active,
                    Source = AssignmentSource.Manual, RuleId = m.RuleId, AssignmentRunId = null,
                    BucketConfigVersion = old.BucketConfigVersion, AssignedAtUtc = now, AssignedBy = request.ActorId,
                    CategoryOverride = request.ToCategory ?? old.CategoryOverride,
                };
                collectionRepository.AddAssignment(fresh);
                collectionRepository.AddHistory(new DebtCollectorAssignmentHistory
                {
                    AssignmentId = fresh.Id, AccountId = fresh.AccountId,
                    PreviousDebtCollectorId = old.DebtCollectorId, NewDebtCollectorId = m.ToCollectorId,
                    Action = AssignmentAction.ManualReassigned, Source = AssignmentSource.Manual,
                    ReasonCode = m.ReasonCode, Remarks = header.Remarks, RunId = null, ActorId = request.ActorId,
                    OccurredAtUtc = now, DaySlabCode = fresh.DaySlabCode, OverdueDays = fresh.OverdueDays,
                    TransferId = header.Id, EffectiveDate = effective, OverdueAmount = fresh.OverdueAmount,
                });
                pending += 2;
                await FlushAsync();
            }
            await FlushAsync(force: true);
        }

        private async Task<TransferDetailResponse> BuildDetailAsync(DebtCollectorDueTransfer t, CancellationToken ct)
        {
            var history = await transfers.GetHistoryAsync(t.Id, ct);
            var collectorIds = history.SelectMany(h => new[] { h.PreviousDebtCollectorId, h.NewDebtCollectorId })
                .Append(t.FromDebtCollectorId).Append(t.ToDebtCollectorId)
                .Where(x => x.HasValue).Select(x => x!.Value).ToList();
            var collectors = await collectionRepository.GetCollectorsByIdsAsync(collectorIds, ct);

            var period = await source.FindCompletedAsync(t.LineOfBusinessId, t.DemandPeriodYear, t.DemandPeriodMonth, ct);
            var displays = period is null
                ? new Dictionary<Guid, string>()
                : await transfers.GetAccountDisplaysAsync(period.RevisionIds, history.Select(h => h.AccountId).ToList(), ct);

            string? Code(Guid? id) => id is { } g && collectors.TryGetValue(g, out var c) ? c.Code : null;
            var lines = history.Select(h => new TransferLineResponse(
                h.AccountId, displays.GetValueOrDefault(h.AccountId), Code(h.PreviousDebtCollectorId), Code(h.NewDebtCollectorId),
                h.DaySlabCode, h.OverdueDays, h.OverdueAmount, h.ReasonCode)).ToList();
            return new TransferDetailResponse(t.ToResponse(collectors), lines);
        }
    }
    ```
  - [ ] 7.3 CREATE `Finnova.Service/DueTransfer/Queries/DueTransferQueries.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Models.Contracts.Common;
    using Finnova.Models.Contracts.DueTransfer;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.DebtCollectorMaster.Rules;
    using Finnova.Service.DueTransfer.Mappers;
    using MediatR;

    namespace Finnova.Service.DueTransfer.Queries;

    // ---------- Candidates ----------
    public sealed record GetTransferCandidatesQuery(
        Guid LineOfBusinessId, Guid? BranchId, Guid DebtCollectorId, int Page, int PageSize)
        : IRequest<TransferCandidatesResponse>;

    public class GetTransferCandidatesQueryValidator : AbstractValidator<GetTransferCandidatesQuery>
    {
        public GetTransferCandidatesQueryValidator()
        {
            RuleFor(x => x.LineOfBusinessId).NotEmpty().WithMessage("Line of Business is required.");
            RuleFor(x => x.DebtCollectorId).NotEmpty().WithMessage("Debt Collector is required.");
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        }
    }

    public class GetTransferCandidatesQueryHandler(
        IDebtCollectorTransferRepository transfers, IDebtCollectionRepository collections, IOverdueAccountSource source)
        : IRequestHandler<GetTransferCandidatesQuery, TransferCandidatesResponse>
    {
        public async Task<TransferCandidatesResponse> Handle(GetTransferCandidatesQuery q, CancellationToken ct)
        {
            var collector = await collections.GetCollectorAsync(q.DebtCollectorId, ct)
                ?? throw new DueTransferNotFoundException("Debt Collector was not found.");
            var period = await source.GetLatestCompletedAsync(q.LineOfBusinessId, ct)
                ?? throw new DueTransferNotFoundException("No completed Demand run was found for the Line of Business.");

            var (items, total, sum) = await transfers.SearchCandidatesAsync(
                q.LineOfBusinessId, q.BranchId, q.DebtCollectorId, period.Year, period.Month, q.Page, q.PageSize, ct);
            var displays = await transfers.GetAccountDisplaysAsync(period.RevisionIds, items.Select(i => i.AccountId).ToList(), ct);

            return new TransferCandidatesResponse(
                q.LineOfBusinessId, q.BranchId, collector.Id, collector.Code, collector.Name, period.Year, period.Month,
                total, sum,
                items.Select(i => new TransferCandidate(
                    i.AccountId, displays.GetValueOrDefault(i.AccountId), i.BranchId, i.DaySlabCode, i.Severity,
                    i.OverdueDays, i.OverdueAmount, i.Source.ToString(), i.CategoryOverride)).ToList(),
                q.Page, q.PageSize, (int)Math.Ceiling(total / (double)q.PageSize));
        }
    }

    // ---------- Eligible target collectors ----------
    public sealed record GetEligibleTargetsQuery(Guid LineOfBusinessId, Guid? BranchId, Guid? ExcludeDebtCollectorId)
        : IRequest<List<TransferTargetOption>>;

    public class GetEligibleTargetsQueryHandler(IDebtCollectionRepository collections)
        : IRequestHandler<GetEligibleTargetsQuery, List<TransferTargetOption>>
    {
        public async Task<List<TransferTargetOption>> Handle(GetEligibleTargetsQuery q, CancellationToken ct)
        {
            var active = await collections.GetActiveCollectorsAsync(ct);
            return active
                .Where(c => c.Id != q.ExcludeDebtCollectorId)
                // A collector is eligible when it covers the filter. A blank Branch filter checks the LOB only.
                .Where(c => (c.LineOfBusinessId is null || c.LineOfBusinessId == q.LineOfBusinessId)
                            && (q.BranchId is null ? true : DebtCollectorScope.Covers(c.LineOfBusinessId, c.BranchId, q.LineOfBusinessId, q.BranchId.Value)))
                .Select(c => new TransferTargetOption(c.Id, c.Code, c.Name)).ToList();
        }
    }

    // ---------- History ----------
    public sealed record GetTransfersPagedQuery(
        Guid? LineOfBusinessId, Guid? BranchId, Guid? FromDebtCollectorId, Guid? ToDebtCollectorId,
        DateOnly? FromDate, DateOnly? ToDate, int Page, int PageSize) : IRequest<PaginatedResponse<TransferResponse>>;

    public class GetTransfersPagedQueryValidator : AbstractValidator<GetTransfersPagedQuery>
    {
        public GetTransfersPagedQueryValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
            RuleFor(x => x).Must(x => x.FromDate is null || x.ToDate is null || x.FromDate <= x.ToDate)
                .WithMessage("From date must not be after To date.");
        }
    }

    public class GetTransfersPagedQueryHandler(IDebtCollectorTransferRepository transfers, IDebtCollectionRepository collections)
        : IRequestHandler<GetTransfersPagedQuery, PaginatedResponse<TransferResponse>>
    {
        public async Task<PaginatedResponse<TransferResponse>> Handle(GetTransfersPagedQuery q, CancellationToken ct)
        {
            // Dates are business dates (Asia/Kolkata, UTC+05:30, no daylight saving).
            DateTime? from = q.FromDate?.ToDateTime(TimeOnly.MinValue).AddHours(-5.5);
            DateTime? to = q.ToDate?.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-5.5);
            var (items, total) = await transfers.SearchAsync(
                new TransferFilter(q.LineOfBusinessId, q.BranchId, q.FromDebtCollectorId, q.ToDebtCollectorId, from, to),
                q.Page, q.PageSize, ct);
            var map = await collections.GetCollectorsByIdsAsync(
                items.SelectMany(i => new[] { i.FromDebtCollectorId, i.ToDebtCollectorId ?? Guid.Empty }).Where(x => x != Guid.Empty), ct);
            return new PaginatedResponse<TransferResponse>(
                items.Select(i => i.ToResponse(map)).ToList(), total, q.Page, q.PageSize,
                (int)Math.Ceiling(total / (double)q.PageSize));
        }
    }

    public sealed record GetTransferByIdQuery(Guid Id) : IRequest<TransferDetailResponse>;

    public class GetTransferByIdQueryHandler(
        IDebtCollectorTransferRepository transfers, IDebtCollectionRepository collections, IOverdueAccountSource source)
        : IRequestHandler<GetTransferByIdQuery, TransferDetailResponse>
    {
        public async Task<TransferDetailResponse> Handle(GetTransferByIdQuery q, CancellationToken ct)
        {
            var t = await transfers.GetAsync(q.Id, ct) ?? throw new DueTransferNotFoundException($"Transfer '{q.Id}' was not found.");
            var history = await transfers.GetHistoryAsync(t.Id, ct);
            var ids = history.SelectMany(h => new[] { h.PreviousDebtCollectorId, h.NewDebtCollectorId })
                .Append(t.FromDebtCollectorId).Append(t.ToDebtCollectorId)
                .Where(x => x.HasValue).Select(x => x!.Value).ToList();
            var map = await collections.GetCollectorsByIdsAsync(ids, ct);
            var period = await source.FindCompletedAsync(t.LineOfBusinessId, t.DemandPeriodYear, t.DemandPeriodMonth, ct);
            var displays = period is null
                ? new Dictionary<Guid, string>()
                : await transfers.GetAccountDisplaysAsync(period.RevisionIds, history.Select(h => h.AccountId).ToList(), ct);

            string? Code(Guid? id) => id is { } g && map.TryGetValue(g, out var c) ? c.Code : null;
            return new TransferDetailResponse(t.ToResponse(map), history.Select(h => new TransferLineResponse(
                h.AccountId, displays.GetValueOrDefault(h.AccountId), Code(h.PreviousDebtCollectorId), Code(h.NewDebtCollectorId),
                h.DaySlabCode, h.OverdueDays, h.OverdueAmount, h.ReasonCode)).ToList());
        }
    }
    ```
    The names `DueTransfer` (namespace) and `DebtCollectorDueTransfer` (entity) differ on purpose. If `Finnova.Service.DebtCollectorMaster.Rules` is not reachable, check that `debt-collector-master` task 6.2 was applied.

- [ ] 8. Backend authorization, controller, middleware, gateway
  - [ ] 8.1 MODIFY `Finnova.Service/Authorization/ProgramAccessPolicyNames.cs`. Insert:
    ```csharp
    public const string DebtCollectorTransferQuery = "ProgramAccess.DebtCollectorTransfer.Query";
    public const string DebtCollectorTransferAdd = "ProgramAccess.DebtCollectorTransfer.Add";
    ```
  - [ ] 8.2 MODIFY `Finnova.Service/Authorization/ProgramAccessCatalog.cs`
    - Add the fields:
    ```csharp
    public static readonly ProgramAccessRequirement DebtCollectorTransferQuery = Create("DebtCollectorTransfer", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement DebtCollectorTransferAdd = Create("DebtCollectorTransfer", ProgramAccessAction.Add);
    ```
    - In `Policies()` add:
    ```csharp
    yield return (ProgramAccessPolicyNames.DebtCollectorTransferQuery, DebtCollectorTransferQuery);
    yield return (ProgramAccessPolicyNames.DebtCollectorTransferAdd, DebtCollectorTransferAdd);
    ```
  - [ ] 8.3 CREATE `Finnova.SystemAdminService/Controllers/DebtCollectorTransferController.cs`
    ```csharp
    using System.Security.Claims;
    using Finnova.Models.Contracts.Common;
    using Finnova.Models.Contracts.DueTransfer;
    using Finnova.Service.Authorization;
    using Finnova.Service.DueTransfer.Commands;
    using Finnova.Service.DueTransfer.Queries;
    using MediatR;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    namespace Finnova.SystemAdminService.Controllers;

    /// <summary>Manual Bucket Classification and Dues Reassignment (FINNOVA-69).</summary>
    [ApiController]
    [Route("api/debt-collector-transfer")]
    public class DebtCollectorTransferController(IMediator mediator) : ControllerBase
    {
        [HttpGet("candidates")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferQuery)]
        public async Task<ActionResult<TransferCandidatesResponse>> GetCandidates(
            [FromQuery] Guid lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid debtCollectorId,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
            => Ok(await mediator.Send(new GetTransferCandidatesQuery(lineOfBusinessId, branchId, debtCollectorId, page, pageSize)));

        [HttpGet("targets")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferQuery)]
        public async Task<ActionResult<List<TransferTargetOption>>> GetTargets(
            [FromQuery] Guid lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid? excludeDebtCollectorId)
            => Ok(await mediator.Send(new GetEligibleTargetsQuery(lineOfBusinessId, branchId, excludeDebtCollectorId)));

        /// <summary>Move dues. Repeating the same Idempotency-Key returns the stored transfer.</summary>
        [HttpPost("transfers")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferAdd)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<TransferDetailResponse>> Move(
            [FromBody] MoveDuesRequest r, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
            => Ok(await mediator.Send(new MoveDuesCommand(
                r.LineOfBusinessId, r.BranchId, r.FromDebtCollectorId, r.ToDebtCollectorId, r.ToCategory,
                r.SelectAll, r.AccountIds, r.Remarks,
                string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
                GetActor(), HttpContext.TraceIdentifier)));

        [HttpGet("transfers")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferQuery)]
        public async Task<ActionResult<PaginatedResponse<TransferResponse>>> GetTransfers(
            [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] Guid? fromDebtCollectorId,
            [FromQuery] Guid? toDebtCollectorId, [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
            => Ok(await mediator.Send(new GetTransfersPagedQuery(
                lineOfBusinessId, branchId, fromDebtCollectorId, toDebtCollectorId, fromDate, toDate, page, pageSize)));

        [HttpGet("transfers/{id:guid}")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorTransferQuery)]
        public async Task<ActionResult<TransferDetailResponse>> GetTransfer(Guid id)
            => Ok(await mediator.Send(new GetTransferByIdQuery(id)));

        private string GetActor()
            => User.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? User.FindFirstValue("sub")
               ?? User.FindFirstValue(ClaimTypes.Name)
               ?? User.Identity?.Name
               ?? string.Empty;
    }
    ```
  - [ ] 8.4 MODIFY `Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs`
    - After the newest path-scoped variable lines (`fallbackDcmCode` if the master spec is applied, otherwise `fallbackDcaCode`; call it `<previous>`), insert:
    ```csharp
    var isDueTransfer = ctx.Request.Path.StartsWithSegments("/api/debt-collector-transfer", StringComparison.OrdinalIgnoreCase);
    var validationDctCode = isDueTransfer ? "ERR-DCT-400" : <previous validation variable>;
    var fallbackDctCode = isDueTransfer ? "ERR-DCT-500" : <previous fallback variable>;
    ```
    - Before the comment `// ---- shared: validation failures and unhandled fallback (path-scoped code) ----` add:
    ```csharp
                // ---- Debt Collector dues reassignment (typed, no message sniffing) ----
                DueTransferNotFoundException => (404, "ERR-DCT-404", ex.Message),
                DueTransferConflictException => (409, "ERR-DCT-409", ex.Message),
                DueTransferValidationException => (400, "ERR-DCT-400", ex.Message),
    ```
    - In the last two switch arms use `validationDctCode` and `fallbackDctCode`.
  - [ ] 8.5 MODIFY `Finnova.ApiGateway/appsettings.json`. Insert in `ReverseProxy:Routes`, before `"ua-route"`:
    ```json
          "ua-debt-collector-transfer-alias-route": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/debt-collector-transfer/{**catch-all}" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
          "ua-debt-collector-transfer-alias-root": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/debt-collector-transfer" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
    ```

- [ ] 9. Backend tests (`Finnova.Tests`)
  - [ ] 9.1 CREATE `Finnova.Tests/Unit/ManualTransferPlannerTests.cs`
    ```csharp
    using FsCheck;
    using FsCheck.Xunit;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.ValueObjects;
    using Finnova.Service.DebtCollectorMaster.Rules;
    using Finnova.Service.DueTransfer;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class ManualTransferPlannerTests
    {
        private static Guid G(int n) => new(n, 0, 0, new byte[8]);
        private static readonly Guid Lob = G(1), BranchA = G(2), BranchB = G(3), From = G(10), To = G(11), Other = G(12);

        private static TransferAccount Acct(int n, Guid? branch = null, string slab = "B1") =>
            new(G(100 + n), G(200 + n), Lob, branch ?? BranchA, null, From, slab, 1_000m);

        private static Dictionary<Guid, TransferCollector> Collectors(params TransferCollector[] c) => c.ToDictionary(x => x.Id);

        [Fact]
        public void ToCollector_CoveredAccounts_AreMoved()
        {
            var plan = ManualTransferPlanner.PlanToCollector(
                new[] { Acct(1), Acct(2) }, To, Collectors(new TransferCollector(To, Lob, BranchA)));
            Assert.True(plan.IsValid);
            Assert.Equal(2, plan.Moves.Count);
            Assert.All(plan.Moves, m => Assert.Equal(AssignmentReasonCodes.ManualTransfer, m.ReasonCode));
        }

        [Fact]
        public void ToCollector_OutsideScope_IsRejectedNamingAccounts()
        {
            var plan = ManualTransferPlanner.PlanToCollector(
                new[] { Acct(1, BranchB) }, To, Collectors(new TransferCollector(To, Lob, BranchA)));
            Assert.False(plan.IsValid);
            Assert.Contains("does not cover", plan.Errors[0]);
        }

        [Fact]
        public void ToCollector_SameAsSource_OrInactive_IsRejected()
        {
            Assert.False(ManualTransferPlanner.PlanToCollector(
                new[] { Acct(1) }, From, Collectors(new TransferCollector(From, null, null))).IsValid);
            Assert.False(ManualTransferPlanner.PlanToCollector(new[] { Acct(1) }, To, Collectors()).IsValid);
        }

        private static readonly Dictionary<string, BucketCategory> Slabs = new() { ["B1"] = BucketCategory.Legal, ["B2"] = BucketCategory.Dlinq };

        [Fact]
        public void ToCategory_PicksLowestLoadRuleOfThatCategory()
        {
            var rules = new[]
            {
                new TransferRule(G(1001), "R1", To, "B1", null, null, null, 100),
                new TransferRule(G(1002), "R2", Other, "B1", null, null, null, 100),
                new TransferRule(G(1003), "R3", Other, "B2", null, null, null, 1),   // wrong category, ignored
            };
            var collectors = Collectors(new TransferCollector(To, null, null), new TransferCollector(Other, null, null));
            var plan = ManualTransferPlanner.PlanToCategory(
                new[] { Acct(1), Acct(2) }, BucketCategory.Legal, rules, Slabs, collectors,
                new Dictionary<Guid, int> { [To] = 5 });

            Assert.True(plan.IsValid);
            Assert.All(plan.Moves, m => Assert.Equal(Other, m.ToCollectorId));   // To has the heavier load
            Assert.All(plan.Moves, m => Assert.Equal(AssignmentReasonCodes.ManualCategory, m.ReasonCode));
        }

        [Fact]
        public void ToCategory_WithoutAnyRule_IsNotPossible()
        {
            var plan = ManualTransferPlanner.PlanToCategory(
                new[] { Acct(1) }, BucketCategory.Repos, Array.Empty<TransferRule>(), Slabs,
                Collectors(new TransferCollector(To, null, null)), new Dictionary<Guid, int>());
            Assert.True(plan.CategoryNotPossible);
            Assert.Equal(ManualTransferPlanner.CategoryNotPossibleMessage, plan.Errors[0]);
        }

        [Fact]
        public void ToCategory_SkipsTheSourceCollector()
        {
            var rules = new[] { new TransferRule(G(1001), "R1", From, "B1", null, null, null, 1) };
            var plan = ManualTransferPlanner.PlanToCategory(
                new[] { Acct(1) }, BucketCategory.Legal, rules, Slabs,
                Collectors(new TransferCollector(From, null, null)), new Dictionary<Guid, int>());
            Assert.True(plan.CategoryNotPossible);
        }

        // Feature: debt-collector-dues-reassignment, Property 1: scope and completeness of category plans.
        [Property(MaxTest = 100)]
        public Property CategoryPlan_StaysInScope_AndMovesEveryAccount(int seed)
        {
            var rnd = new Random(seed);
            var branches = new[] { BranchA, BranchB };
            var collectors = Enumerable.Range(0, 4).Select(i => new TransferCollector(
                G(20 + i), rnd.Next(2) == 0 ? null : Lob, rnd.Next(3) == 0 ? null : branches[rnd.Next(2)])).ToList();
            var rules = collectors.Select((c, i) => new TransferRule(
                G(2000 + i), $"R{i}", c.Id, rnd.Next(2) == 0 ? "B1" : "B2", null, rnd.Next(3) == 0 ? null : branches[rnd.Next(2)],
                null, rnd.Next(1, 5))).ToList();
            var accounts = Enumerable.Range(1, 30).Select(i => Acct(i, branches[rnd.Next(2)])).ToList();

            var plan = ManualTransferPlanner.PlanToCategory(
                accounts, BucketCategory.Legal, rules, Slabs, collectors.ToDictionary(c => c.Id), new Dictionary<Guid, int>());

            if (!plan.IsValid) return true.ToProperty();                 // "not possible" is allowed; only valid plans are checked
            var byId = collectors.ToDictionary(c => c.Id);
            var inScope = plan.Moves.All(m =>
                DebtCollectorScope.Covers(byId[m.ToCollectorId].LobId, byId[m.ToCollectorId].BranchId, m.Account.LobId, m.Account.BranchId));
            return (inScope && plan.Moves.Count == accounts.Count).ToProperty();
        }
    }
    ```
  - [ ] 9.2 CREATE `Finnova.Tests/Unit/MoveDuesHandlerTests.cs`
    ```csharp
    using Finnova.Models.Contracts.DebtCollection;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Finnova.Repository.Repositories;
    using Finnova.Service.DemandProcessing.Ports;
    using Finnova.Service.DueTransfer.Commands;
    using Finnova.Tests.Infrastructure;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Diagnostics;
    using Moq;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class MoveDuesHandlerTests
    {
        private static readonly Guid Lob = Guid.NewGuid();
        private static readonly Guid Branch = Guid.NewGuid();

        private sealed class FixedClock : IClock
        {
            public DateTime UtcNow => new(2026, 12, 2, 6, 0, 0, DateTimeKind.Utc);   // 11:30 on 2 December, Asia/Kolkata
        }

        private sealed class Ctx
        {
            public required FinnovaDbContext Db { get; init; }
            public required MoveDuesCommandHandler Handler { get; init; }
            public required DebtCollectorMaster From { get; init; }
            public required DebtCollectorMaster To { get; init; }
            public required List<DebtCollectorAssignment> Assignments { get; init; }
        }

        private static async Task<Ctx> NewAsync(bool withLegalRule = true)
        {
            var db = new FinnovaDbContext(new DbContextOptionsBuilder<FinnovaDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);

            var entity = new EntityMaster { Code = "AGY01", Name = "Agency", EntityType = EntityType.DebtCollector };
            db.Entities.Add(entity);
            DebtCollectorMaster Collector(string code) => new()
            {
                Code = code, Name = code, EntityId = entity.Id, CollectorType = DebtCollectorType.ThirdParty,
                LineOfBusinessId = Lob, BranchId = Branch, CreatedBy = "t", UpdatedBy = "t",
            };
            var from = Collector("DC-01");
            var to = Collector("DC-02");
            db.DebtCollectorMasters.AddRange(from, to);

            var assignments = Enumerable.Range(1, 3).Select(i => new DebtCollectorAssignment
            {
                AccountId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), BranchId = Branch, LineOfBusinessId = Lob,
                DebtCollectorId = from.Id, DaySlabCode = "B1", Severity = ValueSeverity.Low, OverdueDays = 30 + i,
                OverdueAmount = 1_000m * i, DemandPeriodYear = 2026, DemandPeriodMonth = 11, Status = AssignmentStatus.Active,
                Source = AssignmentSource.Auto, AssignedBy = "system", BucketConfigVersion = 1,
            }).ToList();
            db.DebtCollectorAssignments.AddRange(assignments);

            if (withLegalRule)
                db.DebtCollectorAllocationRules.Add(new DebtCollectorAllocationRule
                {
                    Code = "R1", DebtCollectorId = to.Id, DaySlabCode = "B1", CreatedBy = "t", UpdatedBy = "t",
                });
            await db.SaveChangesAsync();

            var aging = new InMemoryAgingBucketRepository();
            await aging.PublishAsync(new AgingBucketConfig
            {
                DaySlabs = { new AgingDaySlab { Code = "B1", FromDay = 0, ToDay = 999, Category = BucketCategory.Legal } },
            }, null, CancellationToken.None);

            var period = new DemandPeriodRef(Lob, 2026, 11, true, new[] { Guid.NewGuid() }, new DateOnly(2026, 12, 1));
            var source = new Mock<IOverdueAccountSource>();
            source.Setup(s => s.GetLatestCompletedAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(period);
            source.Setup(s => s.FindCompletedAsync(Lob, 2026, 11, It.IsAny<CancellationToken>())).ReturnsAsync(period);
            var lob = new Mock<ILineOfBusinessReferencePort>();
            lob.Setup(p => p.ExistsActiveAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(true);
            var branch = new Mock<IBranchReferencePort>();
            branch.Setup(p => p.ExistsActiveAsync(Branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);

            var handler = new MoveDuesCommandHandler(new DebtCollectorTransferRepository(db), new DebtCollectionRepository(db),
                source.Object, aging, lob.Object, branch.Object, new FixedClock());
            return new Ctx { Db = db, Handler = handler, From = from, To = to, Assignments = assignments };
        }

        private static MoveDuesCommand ToCollector(Ctx c, bool all = true, IReadOnlyList<Guid>? ids = null, string? key = "k1") =>
            new(Lob, Branch, c.From.Id, c.To.Id, null, all, ids, "Resigned", key, "admin-1", "corr-1");

        [Fact]
        public async Task MoveToCollector_ReplacesAssignments_WritesHistoryAndHeader()
        {
            var c = await NewAsync();
            var result = await c.Handler.Handle(ToCollector(c), CancellationToken.None);

            Assert.Equal(3, result.Transfer.AccountCount);
            Assert.Equal(6_000m, result.Transfer.TotalAmount);
            Assert.Equal(new DateOnly(2026, 12, 2), result.Transfer.EffectiveDate);
            Assert.Equal(3, await c.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Superseded));
            Assert.Equal(3, await c.Db.DebtCollectorAssignments.CountAsync(x =>
                x.Status == AssignmentStatus.Active && x.DebtCollectorId == c.To.Id && x.Source == AssignmentSource.Manual));
            Assert.Equal(3, await c.Db.DebtCollectorAssignmentHistory.CountAsync(x =>
                x.Action == AssignmentAction.ManualReassigned && x.TransferId == result.Transfer.Id
                && x.PreviousDebtCollectorId == c.From.Id && x.NewDebtCollectorId == c.To.Id && x.Remarks == "Resigned"));
            Assert.Equal(3, result.Lines.Count);
        }

        [Fact]
        public async Task SameIdempotencyKey_ReturnsStoredTransfer_WithoutRepeating()
        {
            var c = await NewAsync();
            var first = await c.Handler.Handle(ToCollector(c, key: "same"), CancellationToken.None);
            var second = await c.Handler.Handle(ToCollector(c, key: "same"), CancellationToken.None);

            Assert.Equal(first.Transfer.Id, second.Transfer.Id);
            Assert.Equal(1, await c.Db.DebtCollectorDueTransfers.CountAsync());
            Assert.Equal(3, await c.Db.DebtCollectorAssignmentHistory.CountAsync());
        }

        [Fact]
        public async Task StaleSelection_IsConflict_AndChangesNothing()
        {
            var c = await NewAsync();
            var ids = new List<Guid> { c.Assignments[0].AccountId, Guid.NewGuid() };   // second account is not held by the source
            await Assert.ThrowsAsync<DueTransferConflictException>(() =>
                c.Handler.Handle(ToCollector(c, all: false, ids: ids), CancellationToken.None));
            Assert.Equal(3, await c.Db.DebtCollectorAssignments.CountAsync(x => x.Status == AssignmentStatus.Active));
            Assert.Equal(0, await c.Db.DebtCollectorDueTransfers.CountAsync());
        }

        [Fact]
        public async Task TargetThatDoesNotCoverBranch_IsRejected()
        {
            var c = await NewAsync();
            c.To.BranchId = Guid.NewGuid();
            c.Db.DebtCollectorMasters.Update(c.To);
            await c.Db.SaveChangesAsync();
            await Assert.ThrowsAsync<DueTransferValidationException>(() => c.Handler.Handle(ToCollector(c), CancellationToken.None));
        }

        [Fact]
        public async Task MoveToCategory_UsesRuleCollector_AndStoresOverride()
        {
            var c = await NewAsync();
            var cmd = new MoveDuesCommand(Lob, Branch, c.From.Id, null, BucketCategory.Legal, true, null, "Escalated", "k2", "admin-1", "corr");
            var result = await c.Handler.Handle(cmd, CancellationToken.None);

            Assert.Equal(BucketCategory.Legal, result.Transfer.ToCategory);
            Assert.All(c.Db.DebtCollectorAssignments.Where(x => x.Status == AssignmentStatus.Active),
                a => { Assert.Equal(c.To.Id, a.DebtCollectorId); Assert.Equal(BucketCategory.Legal, a.CategoryOverride); });
            Assert.All(c.Db.DebtCollectorAssignmentHistory, h => Assert.Equal("MANUAL_CATEGORY", h.ReasonCode));
        }

        [Fact]
        public async Task MoveToCategory_WithoutRule_IsConflict()
        {
            var c = await NewAsync(withLegalRule: false);
            var cmd = new MoveDuesCommand(Lob, Branch, c.From.Id, null, BucketCategory.Legal, true, null, "Escalated", "k3", "admin-1", "corr");
            var ex = await Assert.ThrowsAsync<DueTransferConflictException>(() => c.Handler.Handle(cmd, CancellationToken.None));
            Assert.Contains("not possible", ex.Message);
        }

        [Fact]
        public void Validator_RequiresExactlyOneTarget_Remarks_AndSelection()
        {
            var v = new MoveDuesCommandValidator();
            var both = new MoveDuesCommand(Lob, null, Guid.NewGuid(), Guid.NewGuid(), BucketCategory.Legal, true, null, "x", null, "a", "c");
            var none = both with { ToDebtCollectorId = null, ToCategory = null };
            var noRemarks = both with { ToCategory = null, Remarks = " " };
            var noSelection = both with { ToCategory = null, SelectAll = false, AccountIds = new List<Guid>() };
            Assert.False(v.Validate(both).IsValid);
            Assert.False(v.Validate(none).IsValid);
            Assert.False(v.Validate(noRemarks).IsValid);
            Assert.False(v.Validate(noSelection).IsValid);
            Assert.True(v.Validate(both with { ToCategory = null }).IsValid);
        }
    }
    ```
    `InMemoryAgingBucketRepository` comes from the aging bucket spec (its task 9.1).

- [ ] 10. Frontend model, service interface, real, mock, toggle (`E:\Finnova\Finnova-UI\Finnova-UI\src`)
  - Mirror `src/services/real/lookup.service.ts` if your import style differs. This plan assumes `import api from '../api'`.
  - [ ] 10.1 CREATE `src/models/dueTransfer.ts`
    ```ts
    import type { Severity } from './debtCollection';

    export type BucketCategory = 'Dlinq' | 'Legal' | 'Repos' | 'Wrtoff' | 'Oth';
    export const CATEGORY_OPTIONS: { value: BucketCategory; label: string }[] = [
      { value: 'Dlinq', label: 'Delinquent' },
      { value: 'Legal', label: 'Legal' },
      { value: 'Repos', label: 'Repossession' },
      { value: 'Wrtoff', label: 'Write Off' },
      { value: 'Oth', label: 'Others' },
    ];

    export interface TransferCandidate {
      accountId: string; accountDisplay: string | null; branchId: string; daySlabCode: string; severity: Severity;
      overdueDays: number; overdueAmount: number; source: string; categoryOverride: BucketCategory | null;
    }
    export interface TransferCandidates {
      lineOfBusinessId: string; branchId: string | null; debtCollectorId: string; debtCollectorCode: string;
      debtCollectorName: string; periodYear: number; periodMonth: number; totalCount: number; totalAmount: number;
      items: TransferCandidate[]; page: number; pageSize: number; totalPages: number;
    }
    export interface TransferTarget { id: string; code: string; name: string }

    export interface MoveDuesRequest {
      lineOfBusinessId: string; branchId: string | null; fromDebtCollectorId: string;
      toDebtCollectorId: string | null; toCategory: BucketCategory | null;
      selectAll: boolean; accountIds: string[] | null; remarks: string;
    }
    export interface Transfer {
      id: string; idempotencyKey: string; lineOfBusinessId: string; branchId: string | null;
      fromDebtCollectorId: string; fromDebtCollectorCode: string | null; toDebtCollectorId: string | null;
      toDebtCollectorCode: string | null; toCategory: BucketCategory | null; demandPeriodYear: number;
      demandPeriodMonth: number; effectiveDate: string; remarks: string; accountCount: number; totalAmount: number;
      actorId: string; createdAtUtc: string;
    }
    export interface TransferLine {
      accountId: string; accountDisplay: string | null; fromDebtCollectorCode: string | null;
      toDebtCollectorCode: string | null; daySlabCode: string | null; overdueDays: number | null;
      overdueAmount: number | null; reasonCode: string;
    }
    export interface TransferDetail { transfer: Transfer; lines: TransferLine[] }
    export interface Paged<T> { data: T[]; total: number; page: number; pageSize: number; totalPages: number }
    export interface TransferFilter {
      lineOfBusinessId?: string; branchId?: string; fromDebtCollectorId?: string; toDebtCollectorId?: string;
      fromDate?: string; toDate?: string; page: number; pageSize: number;
    }
    ```
    `Severity` comes from `models/debtCollection.ts` (auto-assignment spec, task 11.1).
  - [ ] 10.2 CREATE `src/services/interfaces/dueTransfer.service.interface.ts`
    ```ts
    import type {
      MoveDuesRequest, Paged, TransferCandidates, TransferDetail, TransferFilter, TransferTarget, Transfer,
    } from '../../models/dueTransfer';

    export interface IDueTransferService {
      getCandidates(lineOfBusinessId: string, branchId: string | null, debtCollectorId: string,
        page: number, pageSize: number): Promise<TransferCandidates>;
      getTargets(lineOfBusinessId: string, branchId: string | null, excludeDebtCollectorId?: string): Promise<TransferTarget[]>;
      move(request: MoveDuesRequest, idempotencyKey?: string): Promise<TransferDetail>;
      getTransfers(filter: TransferFilter): Promise<Paged<Transfer>>;
      getTransfer(id: string): Promise<TransferDetail>;
    }
    ```
  - [ ] 10.3 CREATE `src/services/real/dueTransfer.service.ts`
    ```ts
    import api from '../api';
    import type {
      MoveDuesRequest, Paged, Transfer, TransferCandidates, TransferDetail, TransferFilter, TransferTarget,
    } from '../../models/dueTransfer';
    import type { IDueTransferService } from '../interfaces/dueTransfer.service.interface';

    const BASE = '/debt-collector-transfer';
    const clean = (params: object) =>
      Object.fromEntries(Object.entries(params).filter(([, v]) => v !== undefined && v !== null && v !== ''));

    export class DueTransferService implements IDueTransferService {
      async getCandidates(lineOfBusinessId: string, branchId: string | null, debtCollectorId: string,
        page: number, pageSize: number): Promise<TransferCandidates> {
        return (await api.get<TransferCandidates>(`${BASE}/candidates`,
          { params: clean({ lineOfBusinessId, branchId, debtCollectorId, page, pageSize }) })).data;
      }
      async getTargets(lineOfBusinessId: string, branchId: string | null, excludeDebtCollectorId?: string): Promise<TransferTarget[]> {
        return (await api.get<TransferTarget[]>(`${BASE}/targets`,
          { params: clean({ lineOfBusinessId, branchId, excludeDebtCollectorId }) })).data;
      }
      async move(request: MoveDuesRequest, idempotencyKey?: string): Promise<TransferDetail> {
        const headers = idempotencyKey ? { 'Idempotency-Key': idempotencyKey } : undefined;
        return (await api.post<TransferDetail>(`${BASE}/transfers`, request, { headers })).data;
      }
      async getTransfers(filter: TransferFilter): Promise<Paged<Transfer>> {
        return (await api.get<Paged<Transfer>>(`${BASE}/transfers`, { params: clean(filter) })).data;
      }
      async getTransfer(id: string): Promise<TransferDetail> {
        return (await api.get<TransferDetail>(`${BASE}/transfers/${id}`)).data;
      }
    }
    ```
  - [ ] 10.4 CREATE `src/services/mock/dueTransfer.service.ts`
    ```ts
    import type {
      MoveDuesRequest, Paged, Transfer, TransferCandidate, TransferCandidates, TransferDetail, TransferFilter, TransferTarget,
    } from '../../models/dueTransfer';
    import type { IDueTransferService } from '../interfaces/dueTransfer.service.interface';
    import { validateMove } from '../../utils/dueTransferValidation';

    const COLLECTORS = [
      { id: 'c1', code: 'DC-01', name: 'Collector One' },
      { id: 'c2', code: 'DC-02', name: 'Collector Two' },
    ];

    export class MockDueTransferService implements IDueTransferService {
      private held = new Map<string, TransferCandidate[]>([
        ['c1', [1, 2, 3].map((i) => ({
          accountId: `a${i}`, accountDisplay: `ACC-00${i}`, branchId: 'br1', daySlabCode: 'B1', severity: 'Low' as const,
          overdueDays: 30 + i, overdueAmount: 1000 * i, source: 'Auto', categoryOverride: null,
        }))],
        ['c2', []],
      ]);
      private transfers: TransferDetail[] = [];

      async getCandidates(lob: string, branchId: string | null, collectorId: string, page: number, pageSize: number): Promise<TransferCandidates> {
        const c = COLLECTORS.find((x) => x.id === collectorId);
        if (!c) throw new Error('Debt Collector was not found.');
        const all = this.held.get(collectorId) ?? [];
        return {
          lineOfBusinessId: lob, branchId, debtCollectorId: c.id, debtCollectorCode: c.code, debtCollectorName: c.name,
          periodYear: 2026, periodMonth: 11, totalCount: all.length, totalAmount: all.reduce((s, x) => s + x.overdueAmount, 0),
          items: all.slice((page - 1) * pageSize, page * pageSize), page, pageSize,
          totalPages: Math.max(1, Math.ceil(all.length / pageSize)),
        };
      }

      async getTargets(_lob: string, _branch: string | null, exclude?: string): Promise<TransferTarget[]> {
        return COLLECTORS.filter((c) => c.id !== exclude);
      }

      async move(req: MoveDuesRequest): Promise<TransferDetail> {
        const errors = validateMove(req);
        if (errors.length > 0) throw new Error(errors.join(' '));
        const source = this.held.get(req.fromDebtCollectorId) ?? [];
        const chosen = req.selectAll ? source : source.filter((x) => req.accountIds?.includes(x.accountId));
        if (!req.selectAll && chosen.length !== req.accountIds?.length)
          throw new Error('Some selected accounts are no longer assigned to this Debt Collector. Reload the list and try again.');
        if (chosen.length === 0) throw new Error('No dues of this Debt Collector were found in the latest Demand period.');
        if (req.toCategory) throw new Error('Category-wise transfer is not possible for this Line of Business and Branch.');
        const to = COLLECTORS.find((c) => c.id === req.toDebtCollectorId);
        const from = COLLECTORS.find((c) => c.id === req.fromDebtCollectorId);
        if (!to || !from) throw new Error('Debt Collector was not found.');
        this.held.set(from.id, source.filter((x) => !chosen.includes(x)));
        this.held.set(to.id, [...(this.held.get(to.id) ?? []), ...chosen]);

        const transfer: Transfer = {
          id: crypto.randomUUID(), idempotencyKey: `mock:${crypto.randomUUID()}`, lineOfBusinessId: req.lineOfBusinessId,
          branchId: req.branchId, fromDebtCollectorId: from.id, fromDebtCollectorCode: from.code,
          toDebtCollectorId: to.id, toDebtCollectorCode: to.code, toCategory: null, demandPeriodYear: 2026,
          demandPeriodMonth: 11, effectiveDate: new Date().toISOString().slice(0, 10), remarks: req.remarks.trim(),
          accountCount: chosen.length, totalAmount: chosen.reduce((s, x) => s + x.overdueAmount, 0), actorId: 'mock-user',
          createdAtUtc: new Date().toISOString(),
        };
        const detail: TransferDetail = {
          transfer,
          lines: chosen.map((x) => ({
            accountId: x.accountId, accountDisplay: x.accountDisplay, fromDebtCollectorCode: from.code,
            toDebtCollectorCode: to.code, daySlabCode: x.daySlabCode, overdueDays: x.overdueDays,
            overdueAmount: x.overdueAmount, reasonCode: 'MANUAL_TRANSFER',
          })),
        };
        this.transfers.unshift(detail);
        return detail;
      }

      async getTransfers(f: TransferFilter): Promise<Paged<Transfer>> {
        const rows = this.transfers.map((t) => t.transfer);
        return { data: rows.slice((f.page - 1) * f.pageSize, f.page * f.pageSize), total: rows.length, page: f.page, pageSize: f.pageSize, totalPages: Math.max(1, Math.ceil(rows.length / f.pageSize)) };
      }

      async getTransfer(id: string): Promise<TransferDetail> {
        const t = this.transfers.find((x) => x.transfer.id === id);
        if (!t) throw new Error(`Transfer '${id}' was not found.`);
        return t;
      }
    }
    ```
  - [ ] 10.5 CREATE `src/services/dueTransfer.service.ts` (toggle)
    ```ts
    import type { IDueTransferService } from './interfaces/dueTransfer.service.interface';
    import { DueTransferService } from './real/dueTransfer.service';
    import { MockDueTransferService } from './mock/dueTransfer.service';

    const useMock = import.meta.env.VITE_USE_MOCK_API === 'true';

    export const dueTransferService: IDueTransferService = useMock ? new MockDueTransferService() : new DueTransferService();
    ```
  - [ ] 10.6 MODIFY the services barrels (`src/services/index.ts`, `src/services/interfaces/index.ts`) only if they exist: add `export * from './dueTransfer.service';` and `export * from './dueTransfer.service.interface';`.

- [ ] 11. Frontend validation helper, page, route, nav
  - [ ] 11.1 CREATE `src/utils/dueTransferValidation.ts`
    ```ts
    import type { MoveDuesRequest } from '../models/dueTransfer';

    export const MAX_ACCOUNTS = 10_000;

    /** Mirrors the backend validator so the user sees the same messages before sending. */
    export function validateMove(r: MoveDuesRequest): string[] {
      const errors: string[] = [];
      if (!r.lineOfBusinessId) errors.push('Line of Business is required.');
      if (!r.fromDebtCollectorId) errors.push('Source Debt Collector is required.');
      if (!!r.toDebtCollectorId === !!r.toCategory)
        errors.push('Choose either a new Debt Collector or a new Category, not both and not neither.');
      if (r.toDebtCollectorId && r.toDebtCollectorId === r.fromDebtCollectorId)
        errors.push('The target Debt Collector must differ from the source Debt Collector.');
      if (!r.remarks.trim()) errors.push('Remarks are required.');
      else if (r.remarks.trim().length > 500) errors.push('Remarks must not exceed 500 characters.');
      if (!r.selectAll && !(r.accountIds && r.accountIds.length > 0)) errors.push('Select at least one account, or select all.');
      if (r.accountIds && r.accountIds.length > MAX_ACCOUNTS) errors.push(`At most ${MAX_ACCOUNTS} accounts can be moved at once.`);
      return errors;
    }
    ```
  - [ ] 11.2 CREATE `src/pages/DebtCollectorTransfer.tsx`
    ```tsx
    import { useCallback, useEffect, useMemo, useState } from 'react';
    import {
      Alert, Box, Button, Checkbox, FormControlLabel, MenuItem, Paper, Radio, RadioGroup, Stack, Switch, Table,
      TableBody, TableCell, TableHead, TableRow, TextField, Typography,
    } from '@mui/material';
    import { debtCollectionService } from '../services/debtCollection.service';
    import { dueTransferService } from '../services/dueTransfer.service';
    import type { References } from '../models/debtCollection';
    import {
      CATEGORY_OPTIONS, type BucketCategory, type Transfer, type TransferCandidates, type TransferTarget,
    } from '../models/dueTransfer';
    import { validateMove } from '../utils/dueTransferValidation';

    export default function DebtCollectorTransfer() {
      const [refs, setRefs] = useState<References | null>(null);
      const [lob, setLob] = useState('');
      const [branch, setBranch] = useState('');
      const [collector, setCollector] = useState('');
      const [data, setData] = useState<TransferCandidates | null>(null);
      const [targets, setTargets] = useState<TransferTarget[]>([]);
      const [selected, setSelected] = useState<Set<string>>(new Set());
      const [selectAll, setSelectAll] = useState(false);
      const [mode, setMode] = useState<'collector' | 'category'>('collector');
      const [toCollector, setToCollector] = useState('');
      const [toCategory, setToCategory] = useState<BucketCategory | ''>('');
      const [remarks, setRemarks] = useState('');
      const [errors, setErrors] = useState<string[]>([]);
      const [info, setInfo] = useState<string | null>(null);
      const [history, setHistory] = useState<Transfer[]>([]);

      useEffect(() => { void debtCollectionService.getReferences().then(setRefs); }, []);

      const loadHistory = useCallback(async () => {
        setHistory((await dueTransferService.getTransfers({ page: 1, pageSize: 20 })).data);
      }, []);
      useEffect(() => { void loadHistory(); }, [loadHistory]);

      const load = useCallback(async () => {
        if (!lob || !collector) { setData(null); return; }
        try {
          setData(await dueTransferService.getCandidates(lob, branch || null, collector, 1, 200));
          setTargets(await dueTransferService.getTargets(lob, branch || null, collector));
        } catch (e) {
          setErrors([e instanceof Error ? e.message : 'Could not load the dues.']);
        }
      }, [lob, branch, collector]);
      useEffect(() => { setSelected(new Set()); setSelectAll(false); void load(); }, [load]);

      const selectedAmount = useMemo(() => {
        if (!data) return 0;
        return selectAll ? data.totalAmount : data.items.filter((i) => selected.has(i.accountId)).reduce((s, i) => s + i.overdueAmount, 0);
      }, [data, selected, selectAll]);

      const toggle = (id: string) => setSelected((s) => {
        const next = new Set(s);
        if (next.has(id)) next.delete(id); else next.add(id);
        return next;
      });

      const move = async () => {
        setInfo(null);
        const request = {
          lineOfBusinessId: lob, branchId: branch || null, fromDebtCollectorId: collector,
          toDebtCollectorId: mode === 'collector' ? toCollector || null : null,
          toCategory: mode === 'category' ? (toCategory || null) : null,
          selectAll, accountIds: selectAll ? null : [...selected], remarks,
        };
        const found = validateMove(request);
        setErrors(found);
        if (found.length > 0) return;
        try {
          const result = await dueTransferService.move(request, crypto.randomUUID());
          setInfo(`Moved ${result.transfer.accountCount} accounts, total INR ${result.transfer.totalAmount.toFixed(2)}.`);
          setRemarks('');
          await load();
          await loadHistory();
        } catch (e) {
          setErrors([e instanceof Error ? e.message : 'The move failed.']);   // selection stays; list reloads below
          await load();
        }
      };

      return (
        <Box p={3}>
          <Typography variant="h5" gutterBottom>Debt Collector Dues Reassignment</Typography>
          {errors.length > 0 && <Alert severity="error" sx={{ mb: 2 }}>{errors.map((e) => <div key={e}>{e}</div>)}</Alert>}
          {info && <Alert severity="success" sx={{ mb: 2 }}>{info}</Alert>}

          <Paper sx={{ p: 2, mb: 3 }}>
            <Stack direction="row" spacing={2} flexWrap="wrap">
              <TextField select size="small" label="Line of Business" value={lob} sx={{ minWidth: 200 }} onChange={(e) => setLob(e.target.value)}>
                {refs?.linesOfBusiness.map((l) => <MenuItem key={l.id} value={l.id}>{l.label}</MenuItem>)}
              </TextField>
              <TextField select size="small" label="Branch (optional)" value={branch} sx={{ minWidth: 180 }} onChange={(e) => setBranch(e.target.value)}>
                <MenuItem value="">All</MenuItem>
                {refs?.branches.map((b) => <MenuItem key={b.id} value={b.id}>{b.label}</MenuItem>)}
              </TextField>
              <TextField select size="small" label="Debt Collector" value={collector} sx={{ minWidth: 220 }} onChange={(e) => setCollector(e.target.value)}>
                {refs?.collectors.map((c) => <MenuItem key={c.id} value={c.id}>{c.code} - {c.name}</MenuItem>)}
              </TextField>
            </Stack>
          </Paper>

          {data && (
            <Paper sx={{ p: 2, mb: 3 }}>
              <Typography variant="subtitle1">
                {data.debtCollectorCode} - {data.debtCollectorName}, Demand period {data.periodYear}-{String(data.periodMonth).padStart(2, '0')}:
                {' '}{data.totalCount} accounts, INR {data.totalAmount.toFixed(2)}
              </Typography>
              <FormControlLabel label={`Select all ${data.totalCount} accounts`}
                control={<Switch checked={selectAll} onChange={(e) => setSelectAll(e.target.checked)} />} />
              <Table size="small">
                <TableHead>
                  <TableRow><TableCell /><TableCell>Account</TableCell><TableCell>Slab</TableCell><TableCell>Severity</TableCell>
                    <TableCell>Days</TableCell><TableCell>Amount (INR)</TableCell><TableCell>Source</TableCell></TableRow>
                </TableHead>
                <TableBody>
                  {data.items.map((i) => (
                    <TableRow key={i.accountId}>
                      <TableCell><Checkbox checked={selectAll || selected.has(i.accountId)} disabled={selectAll}
                        inputProps={{ 'aria-label': `Select ${i.accountDisplay ?? i.accountId}` }} onChange={() => toggle(i.accountId)} /></TableCell>
                      <TableCell>{i.accountDisplay ?? i.accountId}</TableCell><TableCell>{i.daySlabCode}</TableCell>
                      <TableCell>{i.severity === 'VeryHigh' ? 'Very High' : i.severity}</TableCell><TableCell>{i.overdueDays}</TableCell>
                      <TableCell>{i.overdueAmount.toFixed(2)}</TableCell><TableCell>{i.source}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
              <Typography variant="body2" sx={{ mt: 1 }}>Selected amount: INR {selectedAmount.toFixed(2)}</Typography>

              <Typography variant="subtitle1" sx={{ mt: 2 }}>Move to</Typography>
              <RadioGroup row value={mode} onChange={(e) => setMode(e.target.value as 'collector' | 'category')}>
                <FormControlLabel value="collector" control={<Radio />} label="Another Debt Collector" />
                <FormControlLabel value="category" control={<Radio />} label="Another Category" />
              </RadioGroup>
              {mode === 'collector' ? (
                <TextField select size="small" label="New Debt Collector" value={toCollector} sx={{ minWidth: 260 }} onChange={(e) => setToCollector(e.target.value)}>
                  {targets.map((t) => <MenuItem key={t.id} value={t.id}>{t.code} - {t.name}</MenuItem>)}
                </TextField>
              ) : (
                <TextField select size="small" label="New Category" value={toCategory} sx={{ minWidth: 260 }} onChange={(e) => setToCategory(e.target.value as BucketCategory)}>
                  {CATEGORY_OPTIONS.map((c) => <MenuItem key={c.value} value={c.value}>{c.label}</MenuItem>)}
                </TextField>
              )}
              <TextField fullWidth multiline minRows={2} label="Remarks" sx={{ mt: 2 }} value={remarks} onChange={(e) => setRemarks(e.target.value)} />
              <Button variant="contained" sx={{ mt: 2 }} onClick={() => void move()}>Move dues</Button>
            </Paper>
          )}

          <Paper sx={{ p: 2 }}>
            <Typography variant="subtitle1">Transfer history</Typography>
            <Table size="small">
              <TableHead>
                <TableRow><TableCell>Date</TableCell><TableCell>From</TableCell><TableCell>To</TableCell>
                  <TableCell>Accounts</TableCell><TableCell>Amount (INR)</TableCell><TableCell>Remarks</TableCell></TableRow>
              </TableHead>
              <TableBody>
                {history.map((t) => (
                  <TableRow key={t.id}>
                    <TableCell>{t.effectiveDate}</TableCell><TableCell>{t.fromDebtCollectorCode}</TableCell>
                    <TableCell>{t.toDebtCollectorCode ?? t.toCategory}</TableCell><TableCell>{t.accountCount}</TableCell>
                    <TableCell>{t.totalAmount.toFixed(2)}</TableCell><TableCell>{t.remarks}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Paper>
        </Box>
      );
    }
    ```
  - [ ] 11.3 MODIFY `src/App.tsx`. Add the import and the route next to the other Collections routes, wrapped the same way:
    ```tsx
    import DebtCollectorTransfer from './pages/DebtCollectorTransfer';
    // ...
    <Route path="/collections/dues-reassignment" element={<DebtCollectorTransfer />} />
    ```
  - [ ] 11.4 MODIFY `src/components/Layout.tsx`. Add one entry to the "Collections" group:
    ```tsx
    { label: 'Dues Reassignment', path: '/collections/dues-reassignment', program: 'DebtCollectorTransfer' }
    ```

- [ ] 12. Frontend tests (Vitest + React Testing Library)
  - [ ] 12.1 CREATE `src/utils/dueTransferValidation.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { validateMove } from './dueTransferValidation';
    import type { MoveDuesRequest } from '../models/dueTransfer';

    const base: MoveDuesRequest = {
      lineOfBusinessId: 'lob1', branchId: null, fromDebtCollectorId: 'c1', toDebtCollectorId: 'c2', toCategory: null,
      selectAll: true, accountIds: null, remarks: 'Resigned',
    };

    describe('validateMove', () => {
      it('accepts a valid collector move', () => expect(validateMove(base)).toEqual([]));

      it('rejects both targets and no target', () => {
        const msg = 'Choose either a new Debt Collector or a new Category, not both and not neither.';
        expect(validateMove({ ...base, toCategory: 'Legal' })).toContain(msg);
        expect(validateMove({ ...base, toDebtCollectorId: null })).toContain(msg);
      });

      it('rejects the same collector, missing remarks and empty selection', () => {
        expect(validateMove({ ...base, toDebtCollectorId: 'c1' }))
          .toContain('The target Debt Collector must differ from the source Debt Collector.');
        expect(validateMove({ ...base, remarks: ' ' })).toContain('Remarks are required.');
        expect(validateMove({ ...base, selectAll: false, accountIds: [] }))
          .toContain('Select at least one account, or select all.');
      });
    });
    ```
  - [ ] 12.2 CREATE `src/services/mock/dueTransfer.service.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { MockDueTransferService } from './dueTransfer.service';

    const req = (over: Partial<Parameters<MockDueTransferService['move']>[0]> = {}) => ({
      lineOfBusinessId: 'lob1', branchId: null, fromDebtCollectorId: 'c1', toDebtCollectorId: 'c2', toCategory: null,
      selectAll: true, accountIds: null, remarks: 'Resigned', ...over,
    });

    describe('MockDueTransferService', () => {
      it('moves all dues and records a transfer', async () => {
        const svc = new MockDueTransferService();
        const result = await svc.move(req());
        expect(result.transfer.accountCount).toBe(3);
        expect((await svc.getCandidates('lob1', null, 'c1', 1, 50)).totalCount).toBe(0);
        expect((await svc.getCandidates('lob1', null, 'c2', 1, 50)).totalCount).toBe(3);
        expect((await svc.getTransfers({ page: 1, pageSize: 10 })).total).toBe(1);
      });

      it('rejects a stale selection and a category move without a rule', async () => {
        const svc = new MockDueTransferService();
        await expect(svc.move(req({ selectAll: false, accountIds: ['a1', 'zzz'] }))).rejects.toThrow('no longer assigned');
        await expect(svc.move(req({ toDebtCollectorId: null, toCategory: 'Legal' }))).rejects.toThrow('not possible');
      });
    });
    ```
  - [ ] 12.3 CREATE `src/pages/DebtCollectorTransfer.test.tsx`
    ```tsx
    import { render, screen, waitFor } from '@testing-library/react';
    import { describe, expect, it, vi } from 'vitest';
    import DebtCollectorTransfer from './DebtCollectorTransfer';

    const move = vi.fn();
    vi.mock('../services/debtCollection.service', () => ({
      debtCollectionService: {
        getReferences: vi.fn().mockResolvedValue({
          collectors: [{ id: 'c1', code: 'DC-01', name: 'One' }], daySlabCodes: [], branches: [], severities: [], regions: [],
          linesOfBusiness: [{ id: 'lob1', code: 'Retail', label: 'Retail' }],
        }),
      },
    }));
    vi.mock('../services/dueTransfer.service', () => ({
      dueTransferService: {
        getTransfers: vi.fn().mockResolvedValue({ data: [], total: 0, page: 1, pageSize: 20, totalPages: 1 }),
        getCandidates: vi.fn(), getTargets: vi.fn(),
        move: (...args: unknown[]) => move(...args),
      },
    }));

    describe('DebtCollectorTransfer', () => {
      it('shows the page title and history, and sends nothing before a collector is chosen', async () => {
        render(<DebtCollectorTransfer />);
        expect(await screen.findByText('Debt Collector Dues Reassignment')).toBeTruthy();
        expect(await screen.findByText('Transfer history')).toBeTruthy();
        await waitFor(() => expect(move).not.toHaveBeenCalled());
        expect(screen.queryByRole('button', { name: 'Move dues' })).toBeNull();
      });
    });
    ```

## Completion Check (run by you, not by this spec)

- `dotnet build`, `dotnet test`, `npm run build`, `npm test` are green.
- With one assignment run done: `GET /api/ua/api/debt-collector-transfer/candidates?lineOfBusinessId=...&debtCollectorId=...` lists the collector's accounts. `POST .../transfers` with `selectAll: true` and a target collector moves them. The same call with the same `Idempotency-Key` returns the same transfer. A run of the automatic assignment afterwards leaves the moved accounts alone.
