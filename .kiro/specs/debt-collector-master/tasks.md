# Implementation Plan: Debt Collector Master

## Overview

Copy/paste plan. Backend root: `e:\Finnova\Finnova-API`. Frontend root: `E:\Finnova\Finnova-UI\Finnova-UI`. Apply tasks in order. `CREATE` blocks are full files. `MODIFY` blocks give an exact snippet and an anchor. Paths use `/`; keep your OS separators.

Apply this spec **before** `debt-collector-auto-assignment`, and then apply task 13 here to that spec's code. `aging-bucket-parameter-master` is independent of this one.

After backend task 8, run:

```
dotnet ef migrations add AddDebtCollectorMaster --project Finnova.Repository --startup-project Finnova.SystemAdminService
dotnet ef database update --project Finnova.Repository --startup-project Finnova.SystemAdminService
```

> **Implementation status (2026-12-06):** UI implemented in Finnova-UI on branch `feature/FINNOVA-29-debt-collection` (repo naming: `*.model.ts`, `interfaces/*.interface.ts`, `mock/*.mock.ts`, `real/*.real.ts`). API implemented on branch `feature/FINNOVA-29-debt-collection` together with `debt-collector-master`, `debt-collector-auto-assignment` and `debt-collector-dues-reassignment`, with one EF migration `AddDebtCollectionFeatures` (idempotent SQL in `docs/DebtCollection/AddDebtCollectionFeatures.sql`). Where the code in the repository differs from a block below, **the repository is authoritative**. Fixes made while implementing: service namespace renamed `Finnova.Service.DebtCollectorMaster` to `Finnova.Service.CollectorMaster` (it clashed with the entity name); `ReplaceTargetsAsync` adds new target rows through the DbSet (preset Guid keys were saved as UPDATE); target unique index without NULL filter; task 13 edits applied.

## Tasks

- [ ] 1. Backend domain: enums and entities
  - [ ] 1.1 CREATE `Finnova.Models/Domain/Enums/DebtCollectorMasterEnums.cs`
    ```csharp
    namespace Finnova.Models.Domain.Enums;

    public enum DebtCollectorType { Employee = 0, ThirdParty = 1 }

    /// <summary>How collectors are scoped. One mode applies to the whole company (FRS 7.4.3).</summary>
    public enum DebtCollectorScopeMode { Company = 0, Lob = 1, Branch = 2, LobBranch = 3 }

    public enum DebtCollectorAuditAction { Create = 0, Update = 1, Activate = 2, Deactivate = 3 }
    ```
  - [ ] 1.2 CREATE `Finnova.Models/Domain/Entities/DebtCollectorMasterEntities.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Domain.Entities;

    /// <summary>One collector (a person) tied to an Entity Master Debt Collector. Table "debt_collector_masters".</summary>
    public class DebtCollectorMaster
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Code { get; set; } = string.Empty;            // max 10, upper case, unique
        public Guid EntityId { get; set; }                          // EntityMaster.Id, type DebtCollector
        public DebtCollectorType CollectorType { get; set; }
        public Guid? UserAccountId { get; set; }                    // set for Employee; unique when set
        public string Name { get; set; } = string.Empty;            // max 100
        public string? Address { get; set; }                        // max 200 (required for ThirdParty)
        public Guid? LineOfBusinessId { get; set; }                 // null = all
        public Guid? BranchId { get; set; }                         // null = all
        public Guid? NextLevelUserId { get; set; }                  // UserAccount, escalation
        public Guid? SuperLevelUserId { get; set; }                 // UserAccount, escalation
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
        public string CreatedBy { get; set; } = string.Empty;
        public string UpdatedBy { get; set; } = string.Empty;
        public List<DebtCollectorTarget> Targets { get; set; } = new();
    }

    public class DebtCollectorTarget
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid CollectorId { get; set; }
        public int Period { get; set; }                             // YYYYMM
        public Guid? LineOfBusinessId { get; set; }
        public decimal TargetAmount { get; set; }                   // decimal(19,2)
        public decimal CommissionPercent { get; set; }              // decimal(5,2)
        public decimal? SpecialCommissionPercent { get; set; }      // decimal(5,2)
    }

    public class DebtCollectorAuditEntry
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid CollectorId { get; set; }
        public DebtCollectorAuditAction Action { get; set; }
        public string? OldValues { get; set; }                      // max 2000
        public string? NewValues { get; set; }                      // max 2000
        public string Summary { get; set; } = string.Empty;         // max 300
        public string ChangedBy { get; set; } = string.Empty;       // max 100
        public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
    }
    ```

- [ ] 2. Backend domain: exceptions
  - [ ] 2.1 CREATE `Finnova.Models/Domain/Exceptions/DebtCollectorMasterExceptions.cs`
    ```csharp
    namespace Finnova.Models.Domain.Exceptions;

    /// <summary>Maps to ERR-DCM-400.</summary>
    public class DebtCollectorMasterValidationException(string message) : Exception(message);

    /// <summary>Maps to ERR-DCM-404.</summary>
    public class DebtCollectorMasterNotFoundException(string message) : Exception(message);

    /// <summary>Maps to ERR-DCM-409.</summary>
    public class DebtCollectorMasterConflictException(string message) : Exception(message);
    ```

- [ ] 3. Backend contracts
  - [ ] 3.1 CREATE `Finnova.Models/Contracts/DebtCollectorMaster/DebtCollectorMasterContracts.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Contracts.DebtCollectorMaster;

    public sealed record DebtCollectorTargetDto(
        int Period, Guid? LineOfBusinessId, decimal TargetAmount, decimal CommissionPercent, decimal? SpecialCommissionPercent);

    public sealed record CreateDebtCollectorRequest(
        string Code, Guid EntityId, DebtCollectorType CollectorType, Guid? UserAccountId,
        string? Name, string? Address, Guid? LineOfBusinessId, Guid? BranchId,
        Guid? NextLevelUserId, Guid? SuperLevelUserId, List<DebtCollectorTargetDto>? Targets);

    public sealed record UpdateDebtCollectorRequest(
        Guid EntityId, Guid? UserAccountId, string? Name, string? Address, Guid? LineOfBusinessId, Guid? BranchId,
        Guid? NextLevelUserId, Guid? SuperLevelUserId, List<DebtCollectorTargetDto>? Targets);

    public sealed record DebtCollectorTargetResponse(
        Guid Id, int Period, Guid? LineOfBusinessId, decimal TargetAmount, decimal CommissionPercent, decimal? SpecialCommissionPercent);

    public sealed record DebtCollectorResponse(
        Guid Id, string Code, Guid EntityId, string EntityCode, string EntityName, DebtCollectorType CollectorType,
        Guid? UserAccountId, string Name, string? Address, Guid? LineOfBusinessId, Guid? BranchId,
        Guid? NextLevelUserId, Guid? SuperLevelUserId, bool IsActive, DateTime CreatedAtUtc, DateTime UpdatedAtUtc,
        List<DebtCollectorTargetResponse> Targets);

    public sealed record DebtCollectorAuditResponse(
        Guid Id, Guid CollectorId, string Action, string? OldValues, string? NewValues,
        string Summary, string ChangedBy, DateTime ChangedAtUtc);

    public sealed record MasterOption(Guid Id, string Code, string Label);

    public sealed record DebtCollectorMasterReferencesResponse(
        List<MasterOption> Entities, List<MasterOption> Users, List<MasterOption> LinesOfBusiness,
        List<MasterOption> Branches, string ScopeMode);
    ```

- [ ] 4. Backend EF configuration, DbContext, program seed
  - [ ] 4.1 CREATE `Finnova.Repository/Configuration/DebtCollectorMasterConfigurations.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    namespace Finnova.Repository.Configuration;

    public class DebtCollectorMasterConfiguration : IEntityTypeConfiguration<DebtCollectorMaster>
    {
        public void Configure(EntityTypeBuilder<DebtCollectorMaster> b)
        {
            b.ToTable("debt_collector_masters");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).IsRequired().HasMaxLength(10);
            b.Property(x => x.Name).IsRequired().HasMaxLength(100);
            b.Property(x => x.Address).HasMaxLength(200);
            b.Property(x => x.CreatedBy).IsRequired().HasMaxLength(100);
            b.Property(x => x.UpdatedBy).IsRequired().HasMaxLength(100);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasIndex(x => x.UserAccountId).IsUnique().HasFilter("[UserAccountId] IS NOT NULL");
            b.HasIndex(x => x.EntityId);
            b.HasIndex(x => new { x.LineOfBusinessId, x.BranchId, x.IsActive });
            b.HasMany(x => x.Targets).WithOne().HasForeignKey(t => t.CollectorId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class DebtCollectorTargetConfiguration : IEntityTypeConfiguration<DebtCollectorTarget>
    {
        public void Configure(EntityTypeBuilder<DebtCollectorTarget> b)
        {
            b.ToTable("debt_collector_targets");
            b.HasKey(x => x.Id);
            b.Property(x => x.TargetAmount).HasColumnType("decimal(19,2)");
            b.Property(x => x.CommissionPercent).HasColumnType("decimal(5,2)");
            b.Property(x => x.SpecialCommissionPercent).HasColumnType("decimal(5,2)");
            b.HasIndex(x => new { x.CollectorId, x.LineOfBusinessId, x.Period }).IsUnique();
        }
    }

    public class DebtCollectorAuditEntryConfiguration : IEntityTypeConfiguration<DebtCollectorAuditEntry>
    {
        public void Configure(EntityTypeBuilder<DebtCollectorAuditEntry> b)
        {
            b.ToTable("debt_collector_master_audit");
            b.HasKey(x => x.Id);
            b.Property(x => x.OldValues).HasMaxLength(2000);
            b.Property(x => x.NewValues).HasMaxLength(2000);
            b.Property(x => x.Summary).IsRequired().HasMaxLength(300);
            b.Property(x => x.ChangedBy).IsRequired().HasMaxLength(100);
            b.HasIndex(x => new { x.CollectorId, x.ChangedAtUtc });
        }
    }
    ```
  - [ ] 4.2 MODIFY `Finnova.Repository/Context/FinnovaDbContext.cs`. Insert after the last `DbSet` line you added for aging buckets (or after `CourtAuditEntries`):
    ```csharp
    public DbSet<DebtCollectorMaster> DebtCollectorMasters => Set<DebtCollectorMaster>();
    public DbSet<DebtCollectorTarget> DebtCollectorTargets => Set<DebtCollectorTarget>();
    public DbSet<DebtCollectorAuditEntry> DebtCollectorAuditEntries => Set<DebtCollectorAuditEntry>();
    ```
  - [ ] 4.3 MODIFY `Finnova.Repository/Configuration/ScreenProgramConfiguration.cs`. Add a seed line to the end of the `HasData(...)` list. Use the next free number (26 if the other two specs are not applied yet; 29 if they are, after 26 to 28):
    ```csharp
            Seed(29, "DebtCollectorMaster", "Debt Collector Master", seeded, "Collections"));
    ```
    Replace the previous last `Seed(...)` line's closing `);` with `,` when you add it.

- [ ] 5. Backend repository and DI
  - [ ] 5.1 CREATE `Finnova.Repository/Interfaces/IDebtCollectorMasterRepository.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Repository.Interfaces;

    public sealed record DebtCollectorFilter(
        string? Search, DebtCollectorType? Type, Guid? EntityId, Guid? LineOfBusinessId, Guid? BranchId, bool? IsActive);

    public sealed record UserLookup(Guid Id, string UserCode, string Name, bool IsActive);

    public interface IDebtCollectorMasterRepository
    {
        Task<DebtCollectorMaster?> GetAsync(Guid id, CancellationToken ct);                  // tracked, with targets
        Task<DebtCollectorMaster?> GetReadOnlyAsync(Guid id, CancellationToken ct);          // with targets
        Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken ct);
        Task<bool> UserIsCollectorAsync(Guid userId, Guid? excludeId, CancellationToken ct);
        Task AddAsync(DebtCollectorMaster collector, CancellationToken ct);
        Task SaveAsync(CancellationToken ct);
        Task ReplaceTargetsAsync(DebtCollectorMaster collector, IEnumerable<DebtCollectorTarget> targets, CancellationToken ct);
        Task AddAuditAsync(DebtCollectorAuditEntry entry, CancellationToken ct);
        Task<List<DebtCollectorAuditEntry>> GetAuditAsync(Guid collectorId, CancellationToken ct);
        Task<(List<DebtCollectorMaster> Items, int Total)> SearchAsync(
            DebtCollectorFilter filter, int page, int pageSize, CancellationToken ct);

        // reference lookups (read only)
        Task<EntityMaster?> GetEntityAsync(Guid id, CancellationToken ct);
        Task<Dictionary<Guid, EntityMaster>> GetEntitiesByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct);
        Task<List<EntityMaster>> GetActiveEntitiesAsync(CancellationToken ct);
        Task<UserLookup?> GetUserAsync(Guid id, CancellationToken ct);
        Task<List<UserLookup>> GetActiveUsersAsync(CancellationToken ct);
    }
    ```
  - [ ] 5.2 CREATE `Finnova.Repository/Repositories/DebtCollectorMasterRepository.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;

    namespace Finnova.Repository.Repositories;

    public class DebtCollectorMasterRepository(FinnovaDbContext db) : IDebtCollectorMasterRepository
    {
        public Task<DebtCollectorMaster?> GetAsync(Guid id, CancellationToken ct) =>
            db.DebtCollectorMasters.Include(x => x.Targets).FirstOrDefaultAsync(x => x.Id == id, ct);

        public Task<DebtCollectorMaster?> GetReadOnlyAsync(Guid id, CancellationToken ct) =>
            db.DebtCollectorMasters.AsNoTracking().Include(x => x.Targets).FirstOrDefaultAsync(x => x.Id == id, ct);

        public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken ct)
        {
            var c = code.Trim();
            return db.DebtCollectorMasters.AsNoTracking().AnyAsync(x => x.Code == c && (excludeId == null || x.Id != excludeId), ct);
        }

        public Task<bool> UserIsCollectorAsync(Guid userId, Guid? excludeId, CancellationToken ct) =>
            db.DebtCollectorMasters.AsNoTracking().AnyAsync(x => x.UserAccountId == userId && (excludeId == null || x.Id != excludeId), ct);

        public async Task AddAsync(DebtCollectorMaster collector, CancellationToken ct)
        {
            db.DebtCollectorMasters.Add(collector);
            await db.SaveChangesAsync(ct);
        }

        public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

        public async Task ReplaceTargetsAsync(DebtCollectorMaster collector, IEnumerable<DebtCollectorTarget> targets, CancellationToken ct)
        {
            db.DebtCollectorTargets.RemoveRange(collector.Targets);
            collector.Targets.Clear();
            foreach (var t in targets)
            {
                t.CollectorId = collector.Id;
                collector.Targets.Add(t);
            }
            await db.SaveChangesAsync(ct);
        }

        public async Task AddAuditAsync(DebtCollectorAuditEntry entry, CancellationToken ct)
        {
            db.DebtCollectorAuditEntries.Add(entry);
            await db.SaveChangesAsync(ct);
        }

        public Task<List<DebtCollectorAuditEntry>> GetAuditAsync(Guid collectorId, CancellationToken ct) =>
            db.DebtCollectorAuditEntries.AsNoTracking().Where(x => x.CollectorId == collectorId)
                .OrderByDescending(x => x.ChangedAtUtc).ToListAsync(ct);

        public async Task<(List<DebtCollectorMaster> Items, int Total)> SearchAsync(
            DebtCollectorFilter f, int page, int pageSize, CancellationToken ct)
        {
            var q = db.DebtCollectorMasters.AsNoTracking().Include(x => x.Targets).AsQueryable();
            if (!string.IsNullOrWhiteSpace(f.Search))
            {
                var term = f.Search.Trim();
                q = q.Where(x => x.Code.Contains(term) || x.Name.Contains(term));
            }
            if (f.Type is { } t) q = q.Where(x => x.CollectorType == t);
            if (f.EntityId is { } e) q = q.Where(x => x.EntityId == e);
            if (f.LineOfBusinessId is { } l) q = q.Where(x => x.LineOfBusinessId == l);
            if (f.BranchId is { } b) q = q.Where(x => x.BranchId == b);
            if (f.IsActive is { } a) q = q.Where(x => x.IsActive == a);

            var total = await q.CountAsync(ct);
            var items = await q.OrderBy(x => x.Name).ThenBy(x => x.Code)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return (items, total);
        }

        public Task<EntityMaster?> GetEntityAsync(Guid id, CancellationToken ct) =>
            db.Entities.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.EntityType == EntityType.DebtCollector, ct);

        public async Task<Dictionary<Guid, EntityMaster>> GetEntitiesByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct)
        {
            var list = ids.Distinct().ToList();
            return list.Count == 0 ? new() : await db.Entities.AsNoTracking().Where(x => list.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        }

        public Task<List<EntityMaster>> GetActiveEntitiesAsync(CancellationToken ct) =>
            db.Entities.AsNoTracking().Where(x => x.EntityType == EntityType.DebtCollector && x.IsActive)
                .OrderBy(x => x.Name).ThenBy(x => x.Code).ToListAsync(ct);

        public Task<UserLookup?> GetUserAsync(Guid id, CancellationToken ct) =>
            db.Set<UserAccount>().AsNoTracking().Where(x => x.Id == id)
                .Select(x => new UserLookup(x.Id, x.UserCode, x.Name, x.IsActive)).FirstOrDefaultAsync(ct);

        public Task<List<UserLookup>> GetActiveUsersAsync(CancellationToken ct) =>
            db.Set<UserAccount>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
                .Select(x => new UserLookup(x.Id, x.UserCode, x.Name, x.IsActive)).ToListAsync(ct);
    }
    ```
  - [ ] 5.3 MODIFY `Finnova.Repository/DependencyInjection.cs`. Insert before `return services;`:
    ```csharp
    services.AddScoped<IDebtCollectorMasterRepository, DebtCollectorMasterRepository>();
    ```

- [ ] 6. Backend pure helpers
  - [ ] 6.1 CREATE `Finnova.Service/DebtCollectorMaster/Rules/DebtCollectorMasterRules.cs`
    ```csharp
    using System.Text.RegularExpressions;
    using Finnova.Models.Contracts.DebtCollectorMaster;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Service.DebtCollectorMaster.Rules;

    /// <summary>Pure validation for the Debt Collector Master (requirements R1 to R3).</summary>
    public static class DebtCollectorMasterRules
    {
        private static readonly Regex CodePattern = new("^[A-Z0-9_-]{1,10}$", RegexOptions.Compiled);

        public const string PeriodMessage =
            "Period must be in YYYYMM format (monthly). Yearly or quarterly entry is not allowed.";

        public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

        public static bool IsValidCode(string code) => CodePattern.IsMatch(NormalizeCode(code));

        /// <summary>Returns an error message, or null when the scope fits the mode (R2.1).</summary>
        public static string? ValidateScope(DebtCollectorScopeMode mode, Guid? lob, Guid? branch) => mode switch
        {
            DebtCollectorScopeMode.Company when lob is not null || branch is not null =>
                "Scope mode is Company: leave Line of Business and Branch blank.",
            DebtCollectorScopeMode.Lob when lob is null || branch is not null =>
                "Scope mode is Lob: select a Line of Business and leave Branch blank.",
            DebtCollectorScopeMode.Branch when branch is null || lob is not null =>
                "Scope mode is Branch: select a Branch and leave Line of Business blank.",
            DebtCollectorScopeMode.LobBranch when lob is null || branch is null =>
                "Scope mode is LobBranch: select both a Line of Business and a Branch.",
            _ => null,
        };

        public static bool IsValidPeriod(int period)
        {
            var year = period / 100;
            var month = period % 100;
            return period >= 200001 && period <= 210012 && year is >= 2000 and <= 2100 && month is >= 1 and <= 12;
        }

        public static List<string> ValidateTargets(IReadOnlyList<DebtCollectorTargetDto> rows, Guid? collectorLob)
        {
            var errors = new List<string>();
            foreach (var r in rows)
            {
                if (!IsValidPeriod(r.Period)) errors.Add(PeriodMessage);
                if (r.TargetAmount < 0) errors.Add($"Target amount for period {r.Period} must be 0 or more.");
                if (r.CommissionPercent is < 0 or > 100) errors.Add($"Commission % for period {r.Period} must be from 0 to 100.");
                if (r.SpecialCommissionPercent is < 0 or > 100) errors.Add($"Special commission % for period {r.Period} must be from 0 to 100.");
                if (collectorLob is { } lob && r.LineOfBusinessId is { } rowLob && rowLob != lob)
                    errors.Add($"Target row for period {r.Period} must use the collector's Line of Business or none.");
            }
            foreach (var dup in rows.GroupBy(r => (r.LineOfBusinessId, r.Period)).Where(g => g.Count() > 1))
                errors.Add($"Period {dup.Key.Period} is entered more than once for the same Line of Business.");
            return errors.Distinct().ToList();
        }
    }
    ```
  - [ ] 6.2 CREATE `Finnova.Service/DebtCollectorMaster/Rules/DebtCollectorScope.cs`
    ```csharp
    namespace Finnova.Service.DebtCollectorMaster.Rules;

    /// <summary>Pure coverage rule: a blank collector LOB or Branch covers every account value (R2.4).</summary>
    public static class DebtCollectorScope
    {
        public static bool Covers(Guid? collectorLob, Guid? collectorBranch, Guid accountLob, Guid accountBranch) =>
            (collectorLob is null || collectorLob == accountLob)
            && (collectorBranch is null || collectorBranch == accountBranch);
    }
    ```

- [ ] 7. Backend options and service slice
  - [ ] 7.1 CREATE `Finnova.Service/DebtCollectorMaster/DebtCollectorMasterOptions.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Service.DebtCollectorMaster;

    public sealed class DebtCollectorMasterOptions
    {
        public const string SectionName = "DebtCollection:Master";

        /// <summary>One scope style for all collectors (Assumption A2). Default: branch-wise.</summary>
        public DebtCollectorScopeMode ScopeMode { get; set; } = DebtCollectorScopeMode.LobBranch;
    }
    ```
  - [ ] 7.2 CREATE `Finnova.Service/Mappers/DebtCollectorMasterMapper.cs`
    ```csharp
    using System.Text.Json;
    using Finnova.Models.Contracts.DebtCollectorMaster;
    using Finnova.Models.Domain.Entities;

    namespace Finnova.Service.Mappers;

    public static class DebtCollectorMasterMapper
    {
        public static DebtCollectorResponse ToResponse(
            this DebtCollectorMaster x, IReadOnlyDictionary<Guid, EntityMaster> entities) => new(
            x.Id, x.Code, x.EntityId,
            entities.TryGetValue(x.EntityId, out var e) ? e.Code : string.Empty,
            e?.Name ?? string.Empty,
            x.CollectorType, x.UserAccountId, x.Name, x.Address, x.LineOfBusinessId, x.BranchId,
            x.NextLevelUserId, x.SuperLevelUserId, x.IsActive, x.CreatedAtUtc, x.UpdatedAtUtc,
            x.Targets.OrderBy(t => t.Period).ThenBy(t => t.LineOfBusinessId)
                .Select(t => new DebtCollectorTargetResponse(
                    t.Id, t.Period, t.LineOfBusinessId, t.TargetAmount, t.CommissionPercent, t.SpecialCommissionPercent))
                .ToList());

        public static DebtCollectorAuditResponse ToResponse(this DebtCollectorAuditEntry a) => new(
            a.Id, a.CollectorId, a.Action.ToString(), a.OldValues, a.NewValues, a.Summary, a.ChangedBy, a.ChangedAtUtc);

        /// <summary>Compact JSON of the editable fields for the audit trail.</summary>
        public static string AuditSnapshot(DebtCollectorMaster x) => JsonSerializer.Serialize(new
        {
            x.Code, x.EntityId, Type = x.CollectorType.ToString(), x.UserAccountId, x.Name, x.Address,
            x.LineOfBusinessId, x.BranchId, x.NextLevelUserId, x.SuperLevelUserId, x.IsActive,
            Targets = x.Targets.OrderBy(t => t.Period).Select(t => new
            { t.Period, t.LineOfBusinessId, t.TargetAmount, t.CommissionPercent, t.SpecialCommissionPercent }),
        });
    }
    ```
  - [ ] 7.3 CREATE `Finnova.Service/DebtCollectorMaster/CollectorChecks.cs`
    ```csharp
    using Finnova.Models.Contracts.DebtCollectorMaster;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.DebtCollectorMaster.Rules;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.DebtCollectorMaster;

    /// <summary>Reference and rule checks shared by create and update (R1, R2, R3).</summary>
    public sealed class CollectorChecks(
        IDebtCollectorMasterRepository repository,
        ILineOfBusinessReferencePort lobPort,
        IBranchReferencePort branchPort,
        IOptions<DebtCollectorMasterOptions> options)
    {
        public sealed record Resolved(EntityMaster Entity, string Name, Guid? UserId);

        public async Task<Resolved> EnsureAsync(
            DebtCollectorType type, Guid entityId, Guid? userId, string? name, string? address,
            Guid? lob, Guid? branch, Guid? nextLevel, Guid? superLevel,
            IReadOnlyList<DebtCollectorTargetDto> targets, Guid? excludeCollectorId, CancellationToken ct)
        {
            var errors = new List<string>();

            var entity = await repository.GetEntityAsync(entityId, ct);
            if (entity is null || !entity.IsActive)
                throw new DebtCollectorMasterValidationException("Debt Collector (Entity Master) was not found or is inactive.");

            string finalName;
            Guid? finalUser = null;
            if (type == DebtCollectorType.Employee)
            {
                if (userId is null) throw new DebtCollectorMasterValidationException("Employee is required for an Employee collector.");
                var user = await repository.GetUserAsync(userId.Value, ct);
                if (user is null || !user.IsActive)
                    throw new DebtCollectorMasterValidationException("Employee was not found or is inactive.");
                if (await repository.UserIsCollectorAsync(user.Id, excludeCollectorId, ct))
                    throw new DebtCollectorMasterConflictException("This employee is already a Debt Collector.");
                finalName = user.Name;
                finalUser = user.Id;
            }
            else
            {
                if (userId is not null) errors.Add("A third-party collector must not have an employee.");
                if (string.IsNullOrWhiteSpace(name)) errors.Add("Name is required for a third-party collector.");
                else if (name.Trim().Length > 100) errors.Add("Name must not exceed 100 characters.");
                if (string.IsNullOrWhiteSpace(address)) errors.Add("Address is required for a third-party collector.");
                else if (address.Trim().Length > 200) errors.Add("Address must not exceed 200 characters.");
                finalName = name?.Trim() ?? string.Empty;
            }

            var scopeError = DebtCollectorMasterRules.ValidateScope(options.Value.ScopeMode, lob, branch);
            if (scopeError is not null) errors.Add(scopeError);
            if (lob is { } l && !await lobPort.ExistsActiveAsync(l, ct)) errors.Add("Line of Business was not found or is inactive.");
            if (branch is { } b && !await branchPort.ExistsActiveAsync(b, ct)) errors.Add("Branch was not found or is inactive.");

            if (nextLevel is not null && nextLevel == superLevel) errors.Add("Next Level and Super Level must be different employees.");
            foreach (var (label, id) in new[] { ("Next Level", nextLevel), ("Super Level", superLevel) })
            {
                if (id is null) continue;
                if (id == finalUser) errors.Add($"{label} must not be the collector.");
                var u = await repository.GetUserAsync(id.Value, ct);
                if (u is null || !u.IsActive) errors.Add($"{label} employee was not found or is inactive.");
            }

            errors.AddRange(DebtCollectorMasterRules.ValidateTargets(targets, lob));
            if (errors.Count > 0) throw new DebtCollectorMasterValidationException(string.Join(" ", errors));

            return new Resolved(entity, finalName, finalUser);
        }

        public static List<DebtCollectorTarget> ToTargets(IEnumerable<DebtCollectorTargetDto> rows) =>
            rows.OrderBy(r => r.Period).ThenBy(r => r.LineOfBusinessId).Select(r => new DebtCollectorTarget
            {
                Period = r.Period, LineOfBusinessId = r.LineOfBusinessId, TargetAmount = r.TargetAmount,
                CommissionPercent = r.CommissionPercent, SpecialCommissionPercent = r.SpecialCommissionPercent,
            }).ToList();
    }
    ```
  - [ ] 7.4 CREATE `Finnova.Service/DebtCollectorMaster/Commands/DebtCollectorCommands.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Models.Contracts.DebtCollectorMaster;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.DebtCollectorMaster.Rules;
    using Finnova.Service.Mappers;
    using MediatR;

    namespace Finnova.Service.DebtCollectorMaster.Commands;

    // ---------- Create ----------
    public sealed record CreateDebtCollectorCommand(
        string Code, Guid EntityId, DebtCollectorType CollectorType, Guid? UserAccountId, string? Name, string? Address,
        Guid? LineOfBusinessId, Guid? BranchId, Guid? NextLevelUserId, Guid? SuperLevelUserId,
        IReadOnlyList<DebtCollectorTargetDto> Targets, string ActingUser) : IRequest<DebtCollectorResponse>;

    public class CreateDebtCollectorCommandValidator : AbstractValidator<CreateDebtCollectorCommand>
    {
        public CreateDebtCollectorCommandValidator()
        {
            RuleFor(x => x.Code).NotEmpty().WithMessage("DC code is required.")
                .Must(c => string.IsNullOrWhiteSpace(c) || DebtCollectorMasterRules.IsValidCode(c))
                .WithMessage("DC code must be 1 to 10 characters: letters, digits, hyphen or underscore.");
            RuleFor(x => x.EntityId).NotEmpty().WithMessage("Debt Collector (Entity Master) is required.");
            RuleFor(x => x.CollectorType).IsInEnum().WithMessage("Collector type is invalid.");
            RuleFor(x => x.ActingUser).NotEmpty();
        }
    }

    public class CreateDebtCollectorCommandHandler(
        IDebtCollectorMasterRepository repository, CollectorChecks checks)
        : IRequestHandler<CreateDebtCollectorCommand, DebtCollectorResponse>
    {
        public async Task<DebtCollectorResponse> Handle(CreateDebtCollectorCommand r, CancellationToken ct)
        {
            var code = DebtCollectorMasterRules.NormalizeCode(r.Code);
            if (await repository.CodeExistsAsync(code, null, ct))
                throw new DebtCollectorMasterConflictException("DC code must be unique.");

            var resolved = await checks.EnsureAsync(r.CollectorType, r.EntityId, r.UserAccountId, r.Name, r.Address,
                r.LineOfBusinessId, r.BranchId, r.NextLevelUserId, r.SuperLevelUserId, r.Targets, null, ct);

            var now = DateTime.UtcNow;
            var collector = new DebtCollectorMaster
            {
                Code = code, EntityId = r.EntityId, CollectorType = r.CollectorType, UserAccountId = resolved.UserId,
                Name = resolved.Name, Address = string.IsNullOrWhiteSpace(r.Address) ? null : r.Address.Trim(),
                LineOfBusinessId = r.LineOfBusinessId, BranchId = r.BranchId,
                NextLevelUserId = r.NextLevelUserId, SuperLevelUserId = r.SuperLevelUserId,
                IsActive = true, CreatedAtUtc = now, UpdatedAtUtc = now, CreatedBy = r.ActingUser, UpdatedBy = r.ActingUser,
                Targets = CollectorChecks.ToTargets(r.Targets),
            };
            await repository.AddAsync(collector, ct);
            await repository.AddAuditAsync(new DebtCollectorAuditEntry
            {
                CollectorId = collector.Id, Action = DebtCollectorAuditAction.Create, NewValues = DebtCollectorMasterMapper.AuditSnapshot(collector),
                Summary = $"Created collector '{collector.Code}'.", ChangedBy = r.ActingUser, ChangedAtUtc = now,
            }, ct);

            return collector.ToResponse(new Dictionary<Guid, EntityMaster> { [resolved.Entity.Id] = resolved.Entity });
        }
    }

    // ---------- Update ----------
    public sealed record UpdateDebtCollectorCommand(
        Guid Id, Guid EntityId, Guid? UserAccountId, string? Name, string? Address, Guid? LineOfBusinessId, Guid? BranchId,
        Guid? NextLevelUserId, Guid? SuperLevelUserId, IReadOnlyList<DebtCollectorTargetDto> Targets, string ActingUser)
        : IRequest<DebtCollectorResponse>;

    public class UpdateDebtCollectorCommandValidator : AbstractValidator<UpdateDebtCollectorCommand>
    {
        public UpdateDebtCollectorCommandValidator()
        {
            RuleFor(x => x.EntityId).NotEmpty().WithMessage("Debt Collector (Entity Master) is required.");
            RuleFor(x => x.ActingUser).NotEmpty();
        }
    }

    public class UpdateDebtCollectorCommandHandler(
        IDebtCollectorMasterRepository repository, CollectorChecks checks)
        : IRequestHandler<UpdateDebtCollectorCommand, DebtCollectorResponse>
    {
        public async Task<DebtCollectorResponse> Handle(UpdateDebtCollectorCommand r, CancellationToken ct)
        {
            var collector = await repository.GetAsync(r.Id, ct)
                ?? throw new DebtCollectorMasterNotFoundException($"Debt collector '{r.Id}' was not found.");

            var resolved = await checks.EnsureAsync(collector.CollectorType, r.EntityId, r.UserAccountId, r.Name, r.Address,
                r.LineOfBusinessId, r.BranchId, r.NextLevelUserId, r.SuperLevelUserId, r.Targets, collector.Id, ct);

            var before = DebtCollectorMasterMapper.AuditSnapshot(collector);
            collector.EntityId = r.EntityId;
            collector.UserAccountId = resolved.UserId;
            collector.Name = resolved.Name;
            collector.Address = string.IsNullOrWhiteSpace(r.Address) ? null : r.Address.Trim();
            collector.LineOfBusinessId = r.LineOfBusinessId;
            collector.BranchId = r.BranchId;
            collector.NextLevelUserId = r.NextLevelUserId;
            collector.SuperLevelUserId = r.SuperLevelUserId;
            collector.UpdatedAtUtc = DateTime.UtcNow;
            collector.UpdatedBy = r.ActingUser;
            await repository.ReplaceTargetsAsync(collector, CollectorChecks.ToTargets(r.Targets), ct);

            await repository.AddAuditAsync(new DebtCollectorAuditEntry
            {
                CollectorId = collector.Id, Action = DebtCollectorAuditAction.Update, OldValues = before,
                NewValues = DebtCollectorMasterMapper.AuditSnapshot(collector),
                Summary = $"Updated collector '{collector.Code}'.", ChangedBy = r.ActingUser, ChangedAtUtc = collector.UpdatedAtUtc,
            }, ct);

            return collector.ToResponse(new Dictionary<Guid, EntityMaster> { [resolved.Entity.Id] = resolved.Entity });
        }
    }

    // ---------- Activate / deactivate ----------
    public sealed record SetDebtCollectorActiveCommand(Guid Id, bool IsActive, string ActingUser) : IRequest<DebtCollectorResponse>;

    public class SetDebtCollectorActiveCommandHandler(IDebtCollectorMasterRepository repository)
        : IRequestHandler<SetDebtCollectorActiveCommand, DebtCollectorResponse>
    {
        public async Task<DebtCollectorResponse> Handle(SetDebtCollectorActiveCommand r, CancellationToken ct)
        {
            var collector = await repository.GetAsync(r.Id, ct)
                ?? throw new DebtCollectorMasterNotFoundException($"Debt collector '{r.Id}' was not found.");

            if (collector.IsActive != r.IsActive)
            {
                var before = DebtCollectorMasterMapper.AuditSnapshot(collector);
                collector.IsActive = r.IsActive;
                collector.UpdatedAtUtc = DateTime.UtcNow;
                collector.UpdatedBy = r.ActingUser;
                await repository.SaveAsync(ct);
                await repository.AddAuditAsync(new DebtCollectorAuditEntry
                {
                    CollectorId = collector.Id,
                    Action = r.IsActive ? DebtCollectorAuditAction.Activate : DebtCollectorAuditAction.Deactivate,
                    OldValues = before, NewValues = DebtCollectorMasterMapper.AuditSnapshot(collector),
                    Summary = $"{(r.IsActive ? "Activated" : "Deactivated")} collector '{collector.Code}'.",
                    ChangedBy = r.ActingUser, ChangedAtUtc = collector.UpdatedAtUtc,
                }, ct);
            }

            var entities = await repository.GetEntitiesByIdsAsync(new[] { collector.EntityId }, ct);
            return collector.ToResponse(entities);
        }
    }
    ```
  - [ ] 7.5 CREATE `Finnova.Service/DebtCollectorMaster/Queries/DebtCollectorQueries.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Models.Contracts.Common;
    using Finnova.Models.Contracts.DebtCollectorMaster;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.Mappers;
    using MediatR;
    using Microsoft.Extensions.Options;

    namespace Finnova.Service.DebtCollectorMaster.Queries;

    public sealed record GetDebtCollectorsPagedQuery(
        string? Search, DebtCollectorType? Type, Guid? EntityId, Guid? LineOfBusinessId, Guid? BranchId, bool? IsActive,
        int Page, int PageSize) : IRequest<PaginatedResponse<DebtCollectorResponse>>;

    public class GetDebtCollectorsPagedQueryValidator : AbstractValidator<GetDebtCollectorsPagedQuery>
    {
        public GetDebtCollectorsPagedQueryValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        }
    }

    public class GetDebtCollectorsPagedQueryHandler(IDebtCollectorMasterRepository repository)
        : IRequestHandler<GetDebtCollectorsPagedQuery, PaginatedResponse<DebtCollectorResponse>>
    {
        public async Task<PaginatedResponse<DebtCollectorResponse>> Handle(GetDebtCollectorsPagedQuery q, CancellationToken ct)
        {
            var (items, total) = await repository.SearchAsync(
                new DebtCollectorFilter(q.Search, q.Type, q.EntityId, q.LineOfBusinessId, q.BranchId, q.IsActive), q.Page, q.PageSize, ct);
            var entities = await repository.GetEntitiesByIdsAsync(items.Select(i => i.EntityId), ct);
            return new PaginatedResponse<DebtCollectorResponse>(
                items.Select(i => i.ToResponse(entities)).ToList(), total, q.Page, q.PageSize,
                (int)Math.Ceiling(total / (double)q.PageSize));
        }
    }

    public sealed record GetDebtCollectorByIdQuery(Guid Id) : IRequest<DebtCollectorResponse>;

    public class GetDebtCollectorByIdQueryHandler(IDebtCollectorMasterRepository repository)
        : IRequestHandler<GetDebtCollectorByIdQuery, DebtCollectorResponse>
    {
        public async Task<DebtCollectorResponse> Handle(GetDebtCollectorByIdQuery q, CancellationToken ct)
        {
            var c = await repository.GetReadOnlyAsync(q.Id, ct)
                ?? throw new DebtCollectorMasterNotFoundException($"Debt collector '{q.Id}' was not found.");
            return c.ToResponse(await repository.GetEntitiesByIdsAsync(new[] { c.EntityId }, ct));
        }
    }

    public sealed record GetDebtCollectorAuditQuery(Guid Id) : IRequest<List<DebtCollectorAuditResponse>>;

    public class GetDebtCollectorAuditQueryHandler(IDebtCollectorMasterRepository repository)
        : IRequestHandler<GetDebtCollectorAuditQuery, List<DebtCollectorAuditResponse>>
    {
        public async Task<List<DebtCollectorAuditResponse>> Handle(GetDebtCollectorAuditQuery q, CancellationToken ct)
            => (await repository.GetAuditAsync(q.Id, ct)).Select(a => a.ToResponse()).ToList();
    }

    public sealed record GetDebtCollectorMasterReferencesQuery(Guid? LineOfBusinessId) : IRequest<DebtCollectorMasterReferencesResponse>;

    public class GetDebtCollectorMasterReferencesQueryHandler(
        IDebtCollectorMasterRepository repository, ILineOfBusinessReferencePort lobPort, IBranchReferencePort branchPort,
        IOptions<DebtCollectorMasterOptions> options)
        : IRequestHandler<GetDebtCollectorMasterReferencesQuery, DebtCollectorMasterReferencesResponse>
    {
        public async Task<DebtCollectorMasterReferencesResponse> Handle(GetDebtCollectorMasterReferencesQuery q, CancellationToken ct)
        {
            var entities = await repository.GetActiveEntitiesAsync(ct);
            var users = await repository.GetActiveUsersAsync(ct);
            var lobs = await lobPort.GetActiveAsync(ct);
            var branches = await branchPort.GetActiveAsync(q.LineOfBusinessId, ct);
            return new DebtCollectorMasterReferencesResponse(
                entities.Select(e => new MasterOption(e.Id, e.Code, e.Name)).ToList(),
                users.Select(u => new MasterOption(u.Id, u.UserCode, u.Name)).ToList(),
                lobs.Select(l => new MasterOption(l.Id, l.LobName, l.LobName)).ToList(),
                branches.Select(b => new MasterOption(b.Id, b.Code, b.Label)).ToList(),
                options.Value.ScopeMode.ToString());
        }
    }
    ```
    The namespace `Finnova.Service.DebtCollectorMaster` also holds the folder name; there is no type with that exact name in `Finnova.Models.Domain.Entities` (the entity is `DebtCollectorMaster`). If the compiler reports an ambiguity between the namespace and the entity, write `Finnova.Models.Domain.Entities.DebtCollectorMaster` where it is used (handlers, mapper, checks).
  - [ ] 7.6 MODIFY `Finnova.Service/DependencyInjection.cs`. Insert in `AddFinnovaServices` next to other scoped registrations:
    ```csharp
    services.AddScoped<Finnova.Service.DebtCollectorMaster.CollectorChecks>();
    ```

- [ ] 8. Backend authorization, controller, middleware, gateway, host config
  - [ ] 8.1 MODIFY `Finnova.Service/Authorization/ProgramAccessPolicyNames.cs`. Insert after the last `CourtModify`-style block:
    ```csharp
    public const string DebtCollectorMasterQuery = "ProgramAccess.DebtCollectorMaster.Query";
    public const string DebtCollectorMasterAdd = "ProgramAccess.DebtCollectorMaster.Add";
    public const string DebtCollectorMasterModify = "ProgramAccess.DebtCollectorMaster.Modify";
    ```
  - [ ] 8.2 MODIFY `Finnova.Service/Authorization/ProgramAccessCatalog.cs`
    - Add after the other requirement fields:
    ```csharp
    public static readonly ProgramAccessRequirement DebtCollectorMasterQuery = Create("DebtCollectorMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement DebtCollectorMasterAdd = Create("DebtCollectorMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement DebtCollectorMasterModify = Create("DebtCollectorMaster", ProgramAccessAction.Modify);
    ```
    - In `Policies()` add:
    ```csharp
    yield return (ProgramAccessPolicyNames.DebtCollectorMasterQuery, DebtCollectorMasterQuery);
    yield return (ProgramAccessPolicyNames.DebtCollectorMasterAdd, DebtCollectorMasterAdd);
    yield return (ProgramAccessPolicyNames.DebtCollectorMasterModify, DebtCollectorMasterModify);
    ```
  - [ ] 8.3 CREATE `Finnova.SystemAdminService/Controllers/DebtCollectorMasterController.cs`
    ```csharp
    using System.Security.Claims;
    using Finnova.Models.Contracts.Common;
    using Finnova.Models.Contracts.DebtCollectorMaster;
    using Finnova.Models.Domain.Enums;
    using Finnova.Service.Authorization;
    using Finnova.Service.DebtCollectorMaster.Commands;
    using Finnova.Service.DebtCollectorMaster.Queries;
    using MediatR;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    namespace Finnova.SystemAdminService.Controllers;

    /// <summary>Debt Collector Master (FRS Collections section 7).</summary>
    [ApiController]
    [Route("api/debt-collector-master")]
    public class DebtCollectorMasterController(IMediator mediator) : ControllerBase
    {
        [HttpGet("references")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterQuery)]
        public async Task<ActionResult<DebtCollectorMasterReferencesResponse>> GetReferences([FromQuery] Guid? lineOfBusinessId)
            => Ok(await mediator.Send(new GetDebtCollectorMasterReferencesQuery(lineOfBusinessId)));

        [HttpGet]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterQuery)]
        public async Task<ActionResult<PaginatedResponse<DebtCollectorResponse>>> GetPaged(
            [FromQuery] string? search, [FromQuery] DebtCollectorType? type, [FromQuery] Guid? entityId,
            [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId, [FromQuery] bool? isActive,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
            => Ok(await mediator.Send(new GetDebtCollectorsPagedQuery(
                search, type, entityId, lineOfBusinessId, branchId, isActive, page, pageSize)));

        [HttpGet("{id:guid}")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterQuery)]
        public async Task<ActionResult<DebtCollectorResponse>> GetById(Guid id)
            => Ok(await mediator.Send(new GetDebtCollectorByIdQuery(id)));

        [HttpGet("{id:guid}/audit")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterQuery)]
        public async Task<ActionResult<List<DebtCollectorAuditResponse>>> GetAudit(Guid id)
            => Ok(await mediator.Send(new GetDebtCollectorAuditQuery(id)));

        [HttpPost]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterAdd)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<DebtCollectorResponse>> Create([FromBody] CreateDebtCollectorRequest r)
        {
            var result = await mediator.Send(new CreateDebtCollectorCommand(
                r.Code ?? string.Empty, r.EntityId, r.CollectorType, r.UserAccountId, r.Name, r.Address,
                r.LineOfBusinessId, r.BranchId, r.NextLevelUserId, r.SuperLevelUserId, r.Targets ?? new(), GetActor()));
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterModify)]
        public async Task<ActionResult<DebtCollectorResponse>> Update(Guid id, [FromBody] UpdateDebtCollectorRequest r)
            => Ok(await mediator.Send(new UpdateDebtCollectorCommand(
                id, r.EntityId, r.UserAccountId, r.Name, r.Address, r.LineOfBusinessId, r.BranchId,
                r.NextLevelUserId, r.SuperLevelUserId, r.Targets ?? new(), GetActor())));

        [HttpPost("{id:guid}/activate")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterModify)]
        public async Task<ActionResult<DebtCollectorResponse>> Activate(Guid id)
            => Ok(await mediator.Send(new SetDebtCollectorActiveCommand(id, true, GetActor())));

        [HttpPost("{id:guid}/deactivate")]
        [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorMasterModify)]
        public async Task<ActionResult<DebtCollectorResponse>> Deactivate(Guid id)
            => Ok(await mediator.Send(new SetDebtCollectorActiveCommand(id, false, GetActor())));

        private string GetActor()
            => User.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? User.FindFirstValue("sub")
               ?? User.FindFirstValue(ClaimTypes.Name)
               ?? User.Identity?.Name
               ?? string.Empty;
    }
    ```
  - [ ] 8.4 MODIFY `Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs`
    - Before `var (status, code, detail) = ex switch`, add after the last path-scoped variable lines (the newest is `fallbackDcaCode` if the auto-assignment spec is applied, `fallbackAgingCode` if only aging is, otherwise `fallbackIdentityCode`). Use that newest name where the text says `<previous>`:
    ```csharp
    var isDcMaster = ctx.Request.Path.StartsWithSegments("/api/debt-collector-master", StringComparison.OrdinalIgnoreCase);
    var validationDcmCode = isDcMaster ? "ERR-DCM-400" : <previous validation variable>;
    var fallbackDcmCode = isDcMaster ? "ERR-DCM-500" : <previous fallback variable>;
    ```
    - Before the comment `// ---- shared: validation failures and unhandled fallback (path-scoped code) ----` add:
    ```csharp
                // ---- Debt Collector Master (typed, no message sniffing) ----
                DebtCollectorMasterNotFoundException => (404, "ERR-DCM-404", ex.Message),
                DebtCollectorMasterConflictException => (409, "ERR-DCM-409", ex.Message),
                DebtCollectorMasterValidationException => (400, "ERR-DCM-400", ex.Message),
    ```
    - In the last two switch arms use `validationDcmCode` and `fallbackDcmCode`.
  - [ ] 8.5 MODIFY `Finnova.ApiGateway/appsettings.json`. Insert in `ReverseProxy:Routes`, before `"ua-route"`:
    ```json
          "ua-debt-collector-master-alias-route": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/debt-collector-master/{**catch-all}" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
          "ua-debt-collector-master-alias-root": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/debt-collector-master" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
    ```
  - [ ] 8.6 MODIFY `Finnova.SystemAdminService/Program.cs`. Insert before `// Health checks`:
    ```csharp
    builder.Services.Configure<Finnova.Service.DebtCollectorMaster.DebtCollectorMasterOptions>(
        builder.Configuration.GetSection(Finnova.Service.DebtCollectorMaster.DebtCollectorMasterOptions.SectionName));
    ```
    The enum binds from its name, so `"ScopeMode": "LobBranch"` works.
  - [ ] 8.7 MODIFY `Finnova.SystemAdminService/appsettings.json`. Add inside the `"DebtCollection"` section (create the section if the auto-assignment spec is not applied yet):
    ```json
        "Master": { "ScopeMode": "LobBranch" }
    ```

- [ ] 9. Backend tests (`Finnova.Tests`)
  - [ ] 9.1 CREATE `Finnova.Tests/Unit/DebtCollectorMasterRulesTests.cs`
    ```csharp
    using FsCheck;
    using FsCheck.Xunit;
    using Finnova.Models.Contracts.DebtCollectorMaster;
    using Finnova.Models.Domain.Enums;
    using Finnova.Service.DebtCollectorMaster.Rules;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class DebtCollectorMasterRulesTests
    {
        private static readonly Guid Lob = Guid.NewGuid();
        private static readonly Guid Branch = Guid.NewGuid();

        [Theory]
        [InlineData("DC01", true)]
        [InlineData("dc-01_a", true)]
        [InlineData("", false)]
        [InlineData("TOOLONG12345", false)]
        [InlineData("DC 01", false)]
        public void Code_Rules(string code, bool ok) => Assert.Equal(ok, DebtCollectorMasterRules.IsValidCode(code));

        [Fact]
        public void Code_IsStoredUpperCaseTrimmed() => Assert.Equal("DC01", DebtCollectorMasterRules.NormalizeCode("  dc01 "));

        [Theory]
        [InlineData(DebtCollectorScopeMode.Company, false, false, true)]
        [InlineData(DebtCollectorScopeMode.Company, true, false, false)]
        [InlineData(DebtCollectorScopeMode.Lob, true, false, true)]
        [InlineData(DebtCollectorScopeMode.Lob, true, true, false)]
        [InlineData(DebtCollectorScopeMode.Branch, false, true, true)]
        [InlineData(DebtCollectorScopeMode.Branch, true, true, false)]
        [InlineData(DebtCollectorScopeMode.LobBranch, true, true, true)]
        [InlineData(DebtCollectorScopeMode.LobBranch, true, false, false)]
        public void Scope_MustMatchMode(DebtCollectorScopeMode mode, bool hasLob, bool hasBranch, bool ok)
        {
            var error = DebtCollectorMasterRules.ValidateScope(mode, hasLob ? Lob : null, hasBranch ? Branch : null);
            Assert.Equal(ok, error is null);
        }

        [Theory]
        [InlineData(202612, true)]
        [InlineData(202613, false)]
        [InlineData(202600, false)]
        [InlineData(2026, false)]          // yearly entry
        [InlineData(20261, false)]
        [InlineData(199912, false)]
        public void Period_MustBeMonthly(int period, bool ok) => Assert.Equal(ok, DebtCollectorMasterRules.IsValidPeriod(period));

        [Fact]
        public void Targets_RejectBadPeriodDuplicatesAndRates()
        {
            var rows = new List<DebtCollectorTargetDto>
            {
                new(2026, null, 100, 2, null),                // yearly
                new(202612, null, 100, 2, null),
                new(202612, null, 200, 120, 5),               // duplicate, commission over 100
                new(202611, null, -1, 2, null),               // negative target
            };
            var errors = DebtCollectorMasterRules.ValidateTargets(rows, null);
            Assert.Contains(DebtCollectorMasterRules.PeriodMessage, errors);
            Assert.Contains(errors, e => e.Contains("more than once"));
            Assert.Contains(errors, e => e.Contains("Commission %"));
            Assert.Contains(errors, e => e.Contains("Target amount"));
        }

        [Fact]
        public void Targets_ValidSetHasNoErrors() =>
            Assert.Empty(DebtCollectorMasterRules.ValidateTargets(new List<DebtCollectorTargetDto>
            { new(202611, null, 1_000_000, 2.5m, null), new(202612, null, 1_200_000, 2.5m, 1) }, null));

        [Fact]
        public void Targets_RowLobMustMatchCollectorLob()
        {
            var errors = DebtCollectorMasterRules.ValidateTargets(
                new List<DebtCollectorTargetDto> { new(202612, Guid.NewGuid(), 1, 1, null) }, Lob);
            Assert.Single(errors);
        }

        // Feature: debt-collector-master, Property 1: Covers is true exactly when each non-blank field equals the account's.
        [Property(MaxTest = 100)]
        public Property Covers_MatchesDefinition(byte cLob, byte cBranch, byte aLob, byte aBranch)
        {
            Guid? G(byte b) => b % 4 == 0 ? null : new Guid(b, 0, 0, new byte[8]);   // 0 means blank
            var accountLob = new Guid(aLob % 3 + 1, 0, 0, new byte[8]);
            var accountBranch = new Guid(aBranch % 3 + 1, 0, 0, new byte[8]);
            var collectorLob = G((byte)(cLob % 4 == 0 ? 0 : cLob % 3 + 1));
            var collectorBranch = G((byte)(cBranch % 4 == 0 ? 0 : cBranch % 3 + 1));

            var expected = (collectorLob is null || collectorLob == accountLob)
                           && (collectorBranch is null || collectorBranch == accountBranch);
            return (DebtCollectorScope.Covers(collectorLob, collectorBranch, accountLob, accountBranch) == expected).ToProperty();
        }
    }
    ```
  - [ ] 9.2 CREATE `Finnova.Tests/Unit/DebtCollectorMasterHandlerTests.cs`
    ```csharp
    using Finnova.Models.Contracts.DebtCollectorMaster;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Finnova.Repository.Repositories;
    using Finnova.Service.DebtCollectorMaster;
    using Finnova.Service.DebtCollectorMaster.Commands;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.Options;
    using Moq;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class DebtCollectorMasterHandlerTests
    {
        private static readonly Guid Lob = Guid.NewGuid();
        private static readonly Guid Branch = Guid.NewGuid();

        private sealed class Ctx
        {
            public required FinnovaDbContext Db { get; init; }
            public required DebtCollectorMasterRepository Repo { get; init; }
            public required CreateDebtCollectorCommandHandler Create { get; init; }
            public required UpdateDebtCollectorCommandHandler Update { get; init; }
            public required EntityMaster Entity { get; init; }
            public required UserAccount User { get; init; }
        }

        private static async Task<Ctx> NewAsync(DebtCollectorScopeMode mode = DebtCollectorScopeMode.LobBranch)
        {
            var db = new FinnovaDbContext(new DbContextOptionsBuilder<FinnovaDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            var entity = new EntityMaster { Code = "AGY01", Name = "Agency One", EntityType = EntityType.DebtCollector };
            var user = new UserAccount { UserCode = "U001", UserName = "ahmed", Name = "Ahmed", IsActive = true };
            db.Entities.Add(entity);
            db.Set<UserAccount>().Add(user);
            await db.SaveChangesAsync();

            var repo = new DebtCollectorMasterRepository(db);
            var lob = new Mock<ILineOfBusinessReferencePort>();
            lob.Setup(p => p.ExistsActiveAsync(Lob, It.IsAny<CancellationToken>())).ReturnsAsync(true);
            var branch = new Mock<IBranchReferencePort>();
            branch.Setup(p => p.ExistsActiveAsync(Branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
            var checks = new CollectorChecks(repo, lob.Object, branch.Object,
                Options.Create(new DebtCollectorMasterOptions { ScopeMode = mode }));

            return new Ctx
            {
                Db = db, Repo = repo, Entity = entity, User = user,
                Create = new CreateDebtCollectorCommandHandler(repo, checks),
                Update = new UpdateDebtCollectorCommandHandler(repo, checks),
            };
        }

        private static CreateDebtCollectorCommand Employee(Ctx c, string code = "dc01") =>
            new(code, c.Entity.Id, DebtCollectorType.Employee, c.User.Id, null, null, Lob, Branch, null, null,
                new List<DebtCollectorTargetDto> { new(202612, null, 1_000_000, 2.5m, null) }, "admin-1");

        [Fact]
        public async Task Create_Employee_CopiesNameUppercasesCodeAndAudits()
        {
            var c = await NewAsync();
            var result = await c.Create.Handle(Employee(c), CancellationToken.None);

            Assert.Equal("DC01", result.Code);
            Assert.Equal("Ahmed", result.Name);
            Assert.Equal("AGY01", result.EntityCode);
            Assert.True(result.IsActive);
            Assert.Single(result.Targets);
            Assert.Equal(1, await c.Db.DebtCollectorAuditEntries.CountAsync(x => x.Action == DebtCollectorAuditAction.Create));
        }

        [Fact]
        public async Task DuplicateCode_And_SecondRowForSameEmployee_AreConflicts()
        {
            var c = await NewAsync();
            await c.Create.Handle(Employee(c), CancellationToken.None);
            await Assert.ThrowsAsync<DebtCollectorMasterConflictException>(() => c.Create.Handle(Employee(c, "DC01"), CancellationToken.None));
            await Assert.ThrowsAsync<DebtCollectorMasterConflictException>(() => c.Create.Handle(Employee(c, "DC02"), CancellationToken.None));
        }

        [Fact]
        public async Task ThirdParty_NeedsNameAndAddress()
        {
            var c = await NewAsync();
            var cmd = new CreateDebtCollectorCommand("TP01", c.Entity.Id, DebtCollectorType.ThirdParty, null, null, null,
                Lob, Branch, null, null, new List<DebtCollectorTargetDto>(), "admin-1");
            var ex = await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(cmd, CancellationToken.None));
            Assert.Contains("Name is required", ex.Message);
            Assert.Contains("Address is required", ex.Message);
        }

        [Fact]
        public async Task ScopeMustMatchMode()
        {
            var c = await NewAsync(DebtCollectorScopeMode.Company);
            await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(Employee(c), CancellationToken.None));
        }

        [Fact]
        public async Task InactiveEntity_IsRejected()
        {
            var c = await NewAsync();
            c.Entity.IsActive = false;
            c.Db.Entities.Update(c.Entity);
            await c.Db.SaveChangesAsync();
            await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(Employee(c), CancellationToken.None));
        }

        [Fact]
        public async Task Update_ReplacesTargets_AndKeepsCodeAndType()
        {
            var c = await NewAsync();
            var created = await c.Create.Handle(Employee(c), CancellationToken.None);

            var updated = await c.Update.Handle(new UpdateDebtCollectorCommand(
                created.Id, c.Entity.Id, c.User.Id, null, null, Lob, Branch, null, null,
                new List<DebtCollectorTargetDto> { new(202701, null, 5, 1, 0.5m), new(202702, null, 6, 1, null) }, "admin-2"), CancellationToken.None);

            Assert.Equal("DC01", updated.Code);
            Assert.Equal(DebtCollectorType.Employee, updated.CollectorType);
            Assert.Equal(new[] { 202701, 202702 }, updated.Targets.Select(t => t.Period));
            Assert.Equal(2, await c.Db.DebtCollectorTargets.CountAsync());
            Assert.Equal(1, await c.Db.DebtCollectorAuditEntries.CountAsync(x => x.Action == DebtCollectorAuditAction.Update));
        }

        [Fact]
        public async Task Escalation_CannotBeTheCollectorOrTheSamePerson()
        {
            var c = await NewAsync();
            var other = new UserAccount { UserCode = "U002", UserName = "khalid", Name = "Khalid", IsActive = true };
            c.Db.Set<UserAccount>().Add(other);
            await c.Db.SaveChangesAsync();

            var self = Employee(c) with { NextLevelUserId = c.User.Id };
            await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(self, CancellationToken.None));

            var same = Employee(c) with { NextLevelUserId = other.Id, SuperLevelUserId = other.Id };
            await Assert.ThrowsAsync<DebtCollectorMasterValidationException>(() => c.Create.Handle(same, CancellationToken.None));

            var fine = Employee(c) with { NextLevelUserId = other.Id };
            Assert.Equal(other.Id, (await c.Create.Handle(fine, CancellationToken.None)).NextLevelUserId);
        }
    }
    ```

- [ ] 10. Frontend model, service interface, real, mock, toggle (`src/`)
  - Mirror `src/services/real/lookup.service.ts` if your import style differs. This plan assumes `import api from '../api'`.
  - [ ] 10.1 CREATE `src/models/debtCollectorMaster.ts`
    ```ts
    export type CollectorType = 'Employee' | 'ThirdParty';
    export type ScopeMode = 'Company' | 'Lob' | 'Branch' | 'LobBranch';

    export interface CollectorTarget {
      id?: string;
      period: number;                       // YYYYMM
      lineOfBusinessId: string | null;
      targetAmount: number;
      commissionPercent: number;
      specialCommissionPercent: number | null;
    }

    export interface DebtCollector {
      id: string; code: string; entityId: string; entityCode: string; entityName: string;
      collectorType: CollectorType; userAccountId: string | null; name: string; address: string | null;
      lineOfBusinessId: string | null; branchId: string | null; nextLevelUserId: string | null;
      superLevelUserId: string | null; isActive: boolean; createdAtUtc: string; updatedAtUtc: string;
      targets: CollectorTarget[];
    }

    export interface CollectorForm {
      code: string; entityId: string; collectorType: CollectorType; userAccountId: string | null;
      name: string; address: string; lineOfBusinessId: string | null; branchId: string | null;
      nextLevelUserId: string | null; superLevelUserId: string | null; targets: CollectorTarget[];
    }

    export interface CollectorAudit {
      id: string; collectorId: string; action: string; oldValues: string | null; newValues: string | null;
      summary: string; changedBy: string; changedAtUtc: string;
    }

    export interface MasterOption { id: string; code: string; label: string }
    export interface MasterReferences {
      entities: MasterOption[]; users: MasterOption[]; linesOfBusiness: MasterOption[];
      branches: MasterOption[]; scopeMode: ScopeMode;
    }
    export interface Paged<T> { data: T[]; total: number; page: number; pageSize: number; totalPages: number }

    export interface CollectorFilter {
      search?: string; type?: CollectorType; entityId?: string; lineOfBusinessId?: string;
      branchId?: string; isActive?: boolean; page: number; pageSize: number;
    }
    ```
  - [ ] 10.2 CREATE `src/services/interfaces/debtCollectorMaster.service.interface.ts`
    ```ts
    import type {
      CollectorAudit, CollectorFilter, CollectorForm, DebtCollector, MasterReferences, Paged,
    } from '../../models/debtCollectorMaster';

    export interface IDebtCollectorMasterService {
      getReferences(lineOfBusinessId?: string): Promise<MasterReferences>;
      getCollectors(filter: CollectorFilter): Promise<Paged<DebtCollector>>;
      getCollector(id: string): Promise<DebtCollector>;
      create(form: CollectorForm): Promise<DebtCollector>;
      update(id: string, form: CollectorForm): Promise<DebtCollector>;
      setActive(id: string, active: boolean): Promise<DebtCollector>;
      getAudit(id: string): Promise<CollectorAudit[]>;
    }
    ```
  - [ ] 10.3 CREATE `src/services/real/debtCollectorMaster.service.ts`
    ```ts
    import api from '../api';
    import type {
      CollectorAudit, CollectorFilter, CollectorForm, DebtCollector, MasterReferences, Paged,
    } from '../../models/debtCollectorMaster';
    import type { IDebtCollectorMasterService } from '../interfaces/debtCollectorMaster.service.interface';

    const BASE = '/debt-collector-master';
    const clean = (params: object) =>
      Object.fromEntries(Object.entries(params).filter(([, v]) => v !== undefined && v !== ''));

    const body = (f: CollectorForm) => ({
      code: f.code, entityId: f.entityId, collectorType: f.collectorType, userAccountId: f.userAccountId,
      name: f.name || null, address: f.address || null, lineOfBusinessId: f.lineOfBusinessId, branchId: f.branchId,
      nextLevelUserId: f.nextLevelUserId, superLevelUserId: f.superLevelUserId,
      targets: f.targets.map(({ period, lineOfBusinessId, targetAmount, commissionPercent, specialCommissionPercent }) =>
        ({ period, lineOfBusinessId, targetAmount, commissionPercent, specialCommissionPercent })),
    });

    export class DebtCollectorMasterService implements IDebtCollectorMasterService {
      async getReferences(lineOfBusinessId?: string): Promise<MasterReferences> {
        return (await api.get<MasterReferences>(`${BASE}/references`, { params: clean({ lineOfBusinessId }) })).data;
      }
      async getCollectors(filter: CollectorFilter): Promise<Paged<DebtCollector>> {
        return (await api.get<Paged<DebtCollector>>(BASE, { params: clean(filter) })).data;
      }
      async getCollector(id: string): Promise<DebtCollector> {
        return (await api.get<DebtCollector>(`${BASE}/${id}`)).data;
      }
      async create(form: CollectorForm): Promise<DebtCollector> {
        return (await api.post<DebtCollector>(BASE, body(form))).data;
      }
      async update(id: string, form: CollectorForm): Promise<DebtCollector> {
        const { code: _code, collectorType: _type, ...rest } = body(form);   // code and type never change
        return (await api.put<DebtCollector>(`${BASE}/${id}`, rest)).data;
      }
      async setActive(id: string, active: boolean): Promise<DebtCollector> {
        return (await api.post<DebtCollector>(`${BASE}/${id}/${active ? 'activate' : 'deactivate'}`)).data;
      }
      async getAudit(id: string): Promise<CollectorAudit[]> {
        return (await api.get<CollectorAudit[]>(`${BASE}/${id}/audit`)).data;
      }
    }
    ```
  - [ ] 10.4 CREATE `src/services/mock/debtCollectorMaster.service.ts`
    ```ts
    import type {
      CollectorAudit, CollectorFilter, CollectorForm, DebtCollector, MasterReferences, Paged,
    } from '../../models/debtCollectorMaster';
    import type { IDebtCollectorMasterService } from '../interfaces/debtCollectorMaster.service.interface';
    import { validateCollector } from '../../utils/debtCollectorValidation';

    const REFS: MasterReferences = {
      entities: [{ id: 'e1', code: 'AGY01', label: 'Agency One' }],
      users: [{ id: 'u1', code: 'U001', label: 'Ahmed' }, { id: 'u2', code: 'U002', label: 'Khalid' }],
      linesOfBusiness: [{ id: 'lob1', code: 'Retail', label: 'Retail' }],
      branches: [{ id: 'br1', code: 'BR1', label: 'Branch 1' }],
      scopeMode: 'LobBranch',
    };

    export class MockDebtCollectorMasterService implements IDebtCollectorMasterService {
      private items: DebtCollector[] = [];
      private audits: CollectorAudit[] = [];

      async getReferences(): Promise<MasterReferences> { return REFS; }

      async getCollectors(f: CollectorFilter): Promise<Paged<DebtCollector>> {
        const rows = this.items
          .filter((c) => (!f.search || `${c.code} ${c.name}`.toLowerCase().includes(f.search.toLowerCase()))
            && (!f.type || c.collectorType === f.type)
            && (f.isActive === undefined || c.isActive === f.isActive))
          .sort((a, b) => a.name.localeCompare(b.name) || a.code.localeCompare(b.code));
        return {
          data: rows.slice((f.page - 1) * f.pageSize, f.page * f.pageSize), total: rows.length,
          page: f.page, pageSize: f.pageSize, totalPages: Math.max(1, Math.ceil(rows.length / f.pageSize)),
        };
      }

      async getCollector(id: string): Promise<DebtCollector> {
        const c = this.items.find((x) => x.id === id);
        if (!c) throw new Error(`Debt collector '${id}' was not found.`);
        return c;
      }

      async create(form: CollectorForm): Promise<DebtCollector> {
        const errors = validateCollector(form, REFS.scopeMode, true);
        if (errors.length > 0) throw new Error(errors.join(' '));
        const code = form.code.trim().toUpperCase();
        if (this.items.some((c) => c.code === code)) throw new Error('DC code must be unique.');
        if (form.userAccountId && this.items.some((c) => c.userAccountId === form.userAccountId))
          throw new Error('This employee is already a Debt Collector.');
        const entity = REFS.entities.find((e) => e.id === form.entityId);
        if (!entity) throw new Error('Debt Collector (Entity Master) was not found or is inactive.');
        const user = REFS.users.find((u) => u.id === form.userAccountId);
        const now = new Date().toISOString();
        const c: DebtCollector = {
          id: crypto.randomUUID(), code, entityId: entity.id, entityCode: entity.code, entityName: entity.label,
          collectorType: form.collectorType, userAccountId: form.userAccountId,
          name: form.collectorType === 'Employee' ? (user?.label ?? '') : form.name.trim(),
          address: form.address.trim() || null, lineOfBusinessId: form.lineOfBusinessId, branchId: form.branchId,
          nextLevelUserId: form.nextLevelUserId, superLevelUserId: form.superLevelUserId, isActive: true,
          createdAtUtc: now, updatedAtUtc: now,
          targets: [...form.targets].sort((a, b) => a.period - b.period),
        };
        this.items.push(c);
        this.audit(c.id, 'Create', `Created collector '${code}'.`);
        return c;
      }

      async update(id: string, form: CollectorForm): Promise<DebtCollector> {
        const c = await this.getCollector(id);
        const errors = validateCollector({ ...form, code: c.code, collectorType: c.collectorType }, REFS.scopeMode, false);
        if (errors.length > 0) throw new Error(errors.join(' '));
        Object.assign(c, {
          entityId: form.entityId, lineOfBusinessId: form.lineOfBusinessId, branchId: form.branchId,
          nextLevelUserId: form.nextLevelUserId, superLevelUserId: form.superLevelUserId,
          address: form.address.trim() || null, updatedAtUtc: new Date().toISOString(),
          targets: [...form.targets].sort((a, b) => a.period - b.period),
        });
        if (c.collectorType === 'ThirdParty') c.name = form.name.trim();
        this.audit(id, 'Update', `Updated collector '${c.code}'.`);
        return c;
      }

      async setActive(id: string, active: boolean): Promise<DebtCollector> {
        const c = await this.getCollector(id);
        c.isActive = active;
        this.audit(id, active ? 'Activate' : 'Deactivate', `${active ? 'Activated' : 'Deactivated'} collector '${c.code}'.`);
        return c;
      }

      async getAudit(id: string): Promise<CollectorAudit[]> {
        return this.audits.filter((a) => a.collectorId === id).reverse();
      }

      private audit(collectorId: string, action: string, summary: string) {
        this.audits.push({
          id: crypto.randomUUID(), collectorId, action, oldValues: null, newValues: null, summary,
          changedBy: 'mock-user', changedAtUtc: new Date().toISOString(),
        });
      }
    }
    ```
  - [ ] 10.5 CREATE `src/services/debtCollectorMaster.service.ts` (toggle)
    ```ts
    import type { IDebtCollectorMasterService } from './interfaces/debtCollectorMaster.service.interface';
    import { DebtCollectorMasterService } from './real/debtCollectorMaster.service';
    import { MockDebtCollectorMasterService } from './mock/debtCollectorMaster.service';

    const useMock = import.meta.env.VITE_USE_MOCK_API === 'true';

    export const debtCollectorMasterService: IDebtCollectorMasterService = useMock
      ? new MockDebtCollectorMasterService()
      : new DebtCollectorMasterService();
    ```
  - [ ] 10.6 MODIFY the services barrels (`src/services/index.ts`, `src/services/interfaces/index.ts`) only if they exist: add `export * from './debtCollectorMaster.service';` and `export * from './debtCollectorMaster.service.interface';`.

- [ ] 11. Frontend validation helper, page, route, nav
  - [ ] 11.1 CREATE `src/utils/debtCollectorValidation.ts`
    ```ts
    import type { CollectorForm, ScopeMode } from '../models/debtCollectorMaster';

    export const PERIOD_MESSAGE = 'Period must be in YYYYMM format (monthly). Yearly or quarterly entry is not allowed.';
    const CODE = /^[A-Z0-9_-]{1,10}$/;

    export const isValidPeriod = (p: number) => {
      const year = Math.floor(p / 100);
      const month = p % 100;
      return Number.isInteger(p) && p >= 200001 && p <= 210012 && month >= 1 && month <= 12 && year >= 2000 && year <= 2100;
    };

    export function scopeError(mode: ScopeMode, lob: string | null, branch: string | null): string | null {
      switch (mode) {
        case 'Company': return lob || branch ? 'Scope mode is Company: leave Line of Business and Branch blank.' : null;
        case 'Lob': return !lob || branch ? 'Scope mode is Lob: select a Line of Business and leave Branch blank.' : null;
        case 'Branch': return !branch || lob ? 'Scope mode is Branch: select a Branch and leave Line of Business blank.' : null;
        default: return !lob || !branch ? 'Scope mode is LobBranch: select both a Line of Business and a Branch.' : null;
      }
    }

    /** Mirrors the backend rules so the user sees the same messages before saving. */
    export function validateCollector(f: CollectorForm, mode: ScopeMode, isNew: boolean): string[] {
      const errors: string[] = [];
      if (isNew && !CODE.test(f.code.trim().toUpperCase()))
        errors.push('DC code must be 1 to 10 characters: letters, digits, hyphen or underscore.');
      if (!f.entityId) errors.push('Debt Collector (Entity Master) is required.');
      if (f.collectorType === 'Employee') {
        if (!f.userAccountId) errors.push('Employee is required for an Employee collector.');
      } else {
        if (!f.name.trim()) errors.push('Name is required for a third-party collector.');
        if (!f.address.trim()) errors.push('Address is required for a third-party collector.');
      }
      const s = scopeError(mode, f.lineOfBusinessId, f.branchId);
      if (s) errors.push(s);
      if (f.nextLevelUserId && f.nextLevelUserId === f.superLevelUserId)
        errors.push('Next Level and Super Level must be different employees.');
      if (f.userAccountId && (f.nextLevelUserId === f.userAccountId || f.superLevelUserId === f.userAccountId))
        errors.push('Next Level and Super Level must not be the collector.');

      const seen = new Set<string>();
      for (const t of f.targets) {
        if (!isValidPeriod(t.period)) errors.push(PERIOD_MESSAGE);
        if (!(t.targetAmount >= 0)) errors.push(`Target amount for period ${t.period} must be 0 or more.`);
        if (!(t.commissionPercent >= 0 && t.commissionPercent <= 100))
          errors.push(`Commission % for period ${t.period} must be from 0 to 100.`);
        if (t.specialCommissionPercent != null && !(t.specialCommissionPercent >= 0 && t.specialCommissionPercent <= 100))
          errors.push(`Special commission % for period ${t.period} must be from 0 to 100.`);
        const key = `${t.lineOfBusinessId ?? ''}|${t.period}`;
        if (seen.has(key)) errors.push(`Period ${t.period} is entered more than once for the same Line of Business.`);
        seen.add(key);
      }
      return [...new Set(errors)];
    }
    ```
  - [ ] 11.2 CREATE `src/pages/DebtCollectorMaster.tsx`
    ```tsx
    import { useCallback, useEffect, useState } from 'react';
    import {
      Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Paper, Stack, Table,
      TableBody, TableCell, TableHead, TableRow, TextField, Typography,
    } from '@mui/material';
    import { debtCollectorMasterService } from '../services/debtCollectorMaster.service';
    import type {
      CollectorForm, CollectorTarget, CollectorType, DebtCollector, MasterReferences,
    } from '../models/debtCollectorMaster';
    import { validateCollector } from '../utils/debtCollectorValidation';

    const EMPTY: CollectorForm = {
      code: '', entityId: '', collectorType: 'Employee', userAccountId: null, name: '', address: '',
      lineOfBusinessId: null, branchId: null, nextLevelUserId: null, superLevelUserId: null, targets: [],
    };
    const num = (v: string) => (v === '' ? NaN : Number(v));

    export default function DebtCollectorMaster() {
      const [refs, setRefs] = useState<MasterReferences | null>(null);
      const [items, setItems] = useState<DebtCollector[]>([]);
      const [search, setSearch] = useState('');
      const [editing, setEditing] = useState<DebtCollector | null>(null);
      const [form, setForm] = useState<CollectorForm | null>(null);
      const [errors, setErrors] = useState<string[]>([]);

      const load = useCallback(async () => {
        setItems((await debtCollectorMasterService.getCollectors({ search: search || undefined, page: 1, pageSize: 100 })).data);
      }, [search]);

      useEffect(() => { void debtCollectorMasterService.getReferences().then(setRefs); }, []);
      useEffect(() => { void load(); }, [load]);

      const mode = refs?.scopeMode ?? 'LobBranch';
      const showLob = mode === 'Lob' || mode === 'LobBranch';
      const showBranch = mode === 'Branch' || mode === 'LobBranch';

      const openNew = () => { setEditing(null); setForm({ ...EMPTY, targets: [] }); setErrors([]); };
      const openEdit = (c: DebtCollector) => {
        setEditing(c);
        setForm({
          code: c.code, entityId: c.entityId, collectorType: c.collectorType, userAccountId: c.userAccountId,
          name: c.name, address: c.address ?? '', lineOfBusinessId: c.lineOfBusinessId, branchId: c.branchId,
          nextLevelUserId: c.nextLevelUserId, superLevelUserId: c.superLevelUserId, targets: c.targets.map((t) => ({ ...t })),
        });
        setErrors([]);
      };

      const setTarget = (i: number, patch: Partial<CollectorTarget>) =>
        setForm((f) => f && ({ ...f, targets: f.targets.map((t, idx) => (idx === i ? { ...t, ...patch } : t)) }));

      const save = async () => {
        if (!form) return;
        const found = validateCollector(form, mode, !editing);
        setErrors(found);
        if (found.length > 0) return;
        try {
          if (editing) await debtCollectorMasterService.update(editing.id, form);
          else await debtCollectorMasterService.create(form);
          setForm(null);   // closed only on success, so a 409 keeps the user's input
          await load();
        } catch (e) {
          setErrors([e instanceof Error ? e.message : 'Save failed.']);
        }
      };

      const toggle = async (c: DebtCollector) => {
        await debtCollectorMasterService.setActive(c.id, !c.isActive);
        await load();
      };

      return (
        <Box p={3}>
          <Typography variant="h5" gutterBottom>Debt Collector Master</Typography>
          <Stack direction="row" spacing={2} sx={{ mb: 2 }}>
            <TextField size="small" label="Search code or name" value={search} onChange={(e) => setSearch(e.target.value)} />
            <Button variant="contained" onClick={openNew}>New collector</Button>
          </Stack>

          <Paper>
            <Table size="small">
              <TableHead>
                <TableRow><TableCell>Code</TableCell><TableCell>Name</TableCell><TableCell>Type</TableCell>
                  <TableCell>Debt Collector (Entity)</TableCell><TableCell>Active</TableCell><TableCell /></TableRow>
              </TableHead>
              <TableBody>
                {items.map((c) => (
                  <TableRow key={c.id}>
                    <TableCell>{c.code}</TableCell><TableCell>{c.name}</TableCell>
                    <TableCell>{c.collectorType === 'ThirdParty' ? 'Third party' : 'Employee'}</TableCell>
                    <TableCell>{c.entityCode} - {c.entityName}</TableCell><TableCell>{c.isActive ? 'Yes' : 'No'}</TableCell>
                    <TableCell>
                      <Button size="small" onClick={() => openEdit(c)}>Edit</Button>
                      <Button size="small" onClick={() => void toggle(c)}>{c.isActive ? 'Deactivate' : 'Activate'}</Button>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Paper>

          <Dialog open={form !== null} onClose={() => setForm(null)} fullWidth maxWidth="md">
            <DialogTitle>{editing ? `Edit collector ${editing.code}` : 'New collector'}</DialogTitle>
            <DialogContent>
              {errors.length > 0 && <Alert severity="error" sx={{ mb: 2 }}>{errors.map((e) => <div key={e}>{e}</div>)}</Alert>}
              {form && (
                <Stack spacing={2} sx={{ mt: 1 }}>
                  <TextField select label="Type" value={form.collectorType} disabled={!!editing}
                    onChange={(e) => setForm({ ...form, collectorType: e.target.value as CollectorType, userAccountId: null })}>
                    <MenuItem value="Employee">Employee</MenuItem>
                    <MenuItem value="ThirdParty">Third party</MenuItem>
                  </TextField>
                  <TextField label="DC code" value={form.code} disabled={!!editing}
                    onChange={(e) => setForm({ ...form, code: e.target.value.toUpperCase() })} />
                  <TextField select label="Debt Collector (Entity Master)" value={form.entityId}
                    onChange={(e) => setForm({ ...form, entityId: e.target.value })}>
                    {refs?.entities.map((o) => <MenuItem key={o.id} value={o.id}>{o.code} - {o.label}</MenuItem>)}
                  </TextField>
                  {form.collectorType === 'Employee' ? (
                    <TextField select label="Employee" value={form.userAccountId ?? ''}
                      onChange={(e) => setForm({ ...form, userAccountId: e.target.value || null })}>
                      {refs?.users.map((o) => <MenuItem key={o.id} value={o.id}>{o.code} - {o.label}</MenuItem>)}
                    </TextField>
                  ) : (
                    <>
                      <TextField label="Name" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />
                      <TextField label="Address" value={form.address} onChange={(e) => setForm({ ...form, address: e.target.value })} />
                    </>
                  )}
                  {showLob && (
                    <TextField select label="Line of Business" value={form.lineOfBusinessId ?? ''}
                      onChange={(e) => setForm({ ...form, lineOfBusinessId: e.target.value || null })}>
                      {refs?.linesOfBusiness.map((o) => <MenuItem key={o.id} value={o.id}>{o.label}</MenuItem>)}
                    </TextField>
                  )}
                  {showBranch && (
                    <TextField select label="Branch" value={form.branchId ?? ''}
                      onChange={(e) => setForm({ ...form, branchId: e.target.value || null })}>
                      {refs?.branches.map((o) => <MenuItem key={o.id} value={o.id}>{o.label}</MenuItem>)}
                    </TextField>
                  )}
                  <TextField select label="Next level (optional)" value={form.nextLevelUserId ?? ''}
                    onChange={(e) => setForm({ ...form, nextLevelUserId: e.target.value || null })}>
                    <MenuItem value="">None</MenuItem>
                    {refs?.users.map((o) => <MenuItem key={o.id} value={o.id}>{o.code} - {o.label}</MenuItem>)}
                  </TextField>
                  <TextField select label="Super level (optional)" value={form.superLevelUserId ?? ''}
                    onChange={(e) => setForm({ ...form, superLevelUserId: e.target.value || null })}>
                    <MenuItem value="">None</MenuItem>
                    {refs?.users.map((o) => <MenuItem key={o.id} value={o.id}>{o.code} - {o.label}</MenuItem>)}
                  </TextField>

                  <Typography variant="subtitle1">Targets and commission (monthly)</Typography>
                  <Table size="small">
                    <TableHead>
                      <TableRow><TableCell>Period (YYYYMM)</TableCell><TableCell>Target (INR)</TableCell>
                        <TableCell>Commission %</TableCell><TableCell>Special %</TableCell><TableCell /></TableRow>
                    </TableHead>
                    <TableBody>
                      {form.targets.map((t, i) => (
                        <TableRow key={i}>
                          <TableCell><TextField size="small" type="number" value={Number.isNaN(t.period) ? '' : t.period} inputProps={{ 'aria-label': `Period ${i + 1}` }} onChange={(e) => setTarget(i, { period: num(e.target.value) })} /></TableCell>
                          <TableCell><TextField size="small" type="number" value={Number.isNaN(t.targetAmount) ? '' : t.targetAmount} onChange={(e) => setTarget(i, { targetAmount: num(e.target.value) })} /></TableCell>
                          <TableCell><TextField size="small" type="number" value={Number.isNaN(t.commissionPercent) ? '' : t.commissionPercent} onChange={(e) => setTarget(i, { commissionPercent: num(e.target.value) })} /></TableCell>
                          <TableCell><TextField size="small" type="number" value={t.specialCommissionPercent ?? ''} onChange={(e) => setTarget(i, { specialCommissionPercent: e.target.value === '' ? null : Number(e.target.value) })} /></TableCell>
                          <TableCell><Button size="small" onClick={() => setForm({ ...form, targets: form.targets.filter((_, idx) => idx !== i) })}>Remove</Button></TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                  <Button onClick={() => setForm({ ...form, targets: [...form.targets, { period: 0, lineOfBusinessId: form.lineOfBusinessId, targetAmount: 0, commissionPercent: 0, specialCommissionPercent: null }] })}>
                    Add target row
                  </Button>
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
  - [ ] 11.3 MODIFY `src/App.tsx`. Add the import and the route next to the other master routes, wrapped the same way:
    ```tsx
    import DebtCollectorMaster from './pages/DebtCollectorMaster';
    // ...
    <Route path="/collections/debt-collector-master" element={<DebtCollectorMaster />} />
    ```
  - [ ] 11.4 MODIFY `src/components/Layout.tsx`. Add one entry to the "Collections" group:
    ```tsx
    { label: 'Debt Collector Master', path: '/collections/debt-collector-master', program: 'DebtCollectorMaster' }
    ```

- [ ] 12. Frontend tests (Vitest + React Testing Library)
  - [ ] 12.1 CREATE `src/utils/debtCollectorValidation.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { PERIOD_MESSAGE, scopeError, validateCollector } from './debtCollectorValidation';
    import type { CollectorForm } from '../models/debtCollectorMaster';

    const base: CollectorForm = {
      code: 'DC01', entityId: 'e1', collectorType: 'Employee', userAccountId: 'u1', name: '', address: '',
      lineOfBusinessId: 'lob1', branchId: 'br1', nextLevelUserId: null, superLevelUserId: null, targets: [],
    };

    describe('validateCollector', () => {
      it('accepts a valid employee collector in LobBranch mode', () => {
        expect(validateCollector(base, 'LobBranch', true)).toEqual([]);
      });

      it('requires name and address for a third party', () => {
        const errors = validateCollector({ ...base, collectorType: 'ThirdParty', userAccountId: null }, 'LobBranch', true);
        expect(errors).toContain('Name is required for a third-party collector.');
        expect(errors).toContain('Address is required for a third-party collector.');
      });

      it('rejects a yearly period and duplicate rows', () => {
        const row = { period: 202612, lineOfBusinessId: null, targetAmount: 1, commissionPercent: 1, specialCommissionPercent: null };
        const errors = validateCollector({ ...base, targets: [{ ...row, period: 2026 }, row, row] }, 'LobBranch', true);
        expect(errors).toContain(PERIOD_MESSAGE);
        expect(errors.some((e) => e.includes('more than once'))).toBe(true);
      });

      it('rejects the same person as next and super level', () => {
        const errors = validateCollector({ ...base, nextLevelUserId: 'u2', superLevelUserId: 'u2' }, 'LobBranch', true);
        expect(errors).toContain('Next Level and Super Level must be different employees.');
      });
    });

    describe('scopeError', () => {
      it.each([
        ['Company', null, null, true], ['Company', 'l', null, false],
        ['Lob', 'l', null, true], ['Lob', 'l', 'b', false],
        ['Branch', null, 'b', true], ['Branch', 'l', 'b', false],
        ['LobBranch', 'l', 'b', true], ['LobBranch', 'l', null, false],
      ] as const)('mode %s lob %s branch %s ok=%s', (mode, lob, branch, ok) => {
        expect(scopeError(mode, lob, branch) === null).toBe(ok);
      });
    });
    ```
  - [ ] 12.2 CREATE `src/services/mock/debtCollectorMaster.service.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { MockDebtCollectorMasterService } from './debtCollectorMaster.service';
    import type { CollectorForm } from '../../models/debtCollectorMaster';

    const form = (code: string, user: string | null = 'u1'): CollectorForm => ({
      code, entityId: 'e1', collectorType: 'Employee', userAccountId: user, name: '', address: '',
      lineOfBusinessId: 'lob1', branchId: 'br1', nextLevelUserId: null, superLevelUserId: null, targets: [],
    });

    describe('MockDebtCollectorMasterService', () => {
      it('creates with upper-case code, copies the employee name, and audits', async () => {
        const svc = new MockDebtCollectorMasterService();
        const c = await svc.create(form('dc01'));
        expect(c.code).toBe('DC01');
        expect(c.name).toBe('Ahmed');
        expect((await svc.getAudit(c.id)).map((a) => a.action)).toEqual(['Create']);
      });

      it('rejects a duplicate code and a second row for the same employee', async () => {
        const svc = new MockDebtCollectorMasterService();
        await svc.create(form('DC01'));
        await expect(svc.create(form('DC01', 'u2'))).rejects.toThrow('DC code must be unique.');
        await expect(svc.create(form('DC02'))).rejects.toThrow('already a Debt Collector');
      });
    });
    ```
  - [ ] 12.3 CREATE `src/pages/DebtCollectorMaster.test.tsx`
    ```tsx
    import { fireEvent, render, screen } from '@testing-library/react';
    import { describe, expect, it, vi } from 'vitest';
    import DebtCollectorMaster from './DebtCollectorMaster';

    vi.mock('../services/debtCollectorMaster.service', () => ({
      debtCollectorMasterService: {
        getReferences: vi.fn().mockResolvedValue({
          entities: [], users: [], linesOfBusiness: [], branches: [], scopeMode: 'Branch',
        }),
        getCollectors: vi.fn().mockResolvedValue({ data: [], total: 0, page: 1, pageSize: 100, totalPages: 1 }),
        create: vi.fn(), update: vi.fn(), setActive: vi.fn(),
      },
    }));

    describe('DebtCollectorMaster', () => {
      it('shows only the fields the scope mode needs and switches on type', async () => {
        render(<DebtCollectorMaster />);
        fireEvent.click(await screen.findByRole('button', { name: 'New collector' }));
        expect(await screen.findByLabelText('Branch')).toBeTruthy();          // Branch mode shows Branch
        expect(screen.queryByLabelText('Line of Business')).toBeNull();       // and hides LOB
        expect(screen.getByLabelText('Employee')).toBeTruthy();               // default type is Employee
      });
    });
    ```

- [ ] 13. Edits to `debt-collector-auto-assignment` (apply after that spec's tasks, or while applying it)

  The allocation rule now points to a collector in this master. The collector's LOB and Branch fill blank rule scopes. Names stay the same on purpose: `DebtCollectorMaster` has `Id`, `Code`, `Name`, `IsActive`, like the Entity Master row it replaces, so most code only changes a type name.

  - [ ] 13.1 MODIFY `Finnova.Repository/Interfaces/IDebtCollectionRepository.cs`. Replace the three collector methods:
    ```csharp
        // collectors (Debt Collector Master; the collector's Entity Master party must also be active)
        Task<DebtCollectorMaster?> GetCollectorAsync(Guid id, CancellationToken ct);
        Task<List<DebtCollectorMaster>> GetActiveCollectorsAsync(CancellationToken ct);
        Task<Dictionary<Guid, DebtCollectorMaster>> GetCollectorsByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct);
    ```
  - [ ] 13.2 MODIFY `Finnova.Repository/Repositories/DebtCollectionRepository.cs`. Replace the `// ---- collectors ----` block:
    ```csharp
        // ---- collectors ----
        public Task<DebtCollectorMaster?> GetCollectorAsync(Guid id, CancellationToken ct) =>
            db.DebtCollectorMasters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

        /// <summary>Active collectors whose Entity Master Debt Collector is also active.</summary>
        public Task<List<DebtCollectorMaster>> GetActiveCollectorsAsync(CancellationToken ct) =>
            (from c in db.DebtCollectorMasters.AsNoTracking()
             join e in db.Entities.AsNoTracking() on c.EntityId equals e.Id
             where c.IsActive && e.IsActive && e.EntityType == EntityType.DebtCollector
             orderby c.Name, c.Code
             select c).ToListAsync(ct);

        public async Task<Dictionary<Guid, DebtCollectorMaster>> GetCollectorsByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct)
        {
            var list = ids.Distinct().ToList();
            if (list.Count == 0) return new();
            return await db.DebtCollectorMasters.AsNoTracking().Where(x => list.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        }
    ```
  - [ ] 13.3 MODIFY `Finnova.Service/Mappers/DebtCollectionMapper.cs`. Replace every `IReadOnlyDictionary<Guid, EntityMaster>` with `IReadOnlyDictionary<Guid, DebtCollectorMaster>`. The helper bodies stay as they are.
  - [ ] 13.4 MODIFY `Finnova.Service/DebtCollection/AllocationRuleGuard.cs`. Replace the file with:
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
        public sealed record Checked(DebtCollectorMaster Collector, Guid? LineOfBusinessId, Guid? BranchId);

        /// <summary>Returns the collector and the rule's effective LOB and Branch (blank values come from the collector).</summary>
        public async Task<Checked> EnsureValidAsync(
            Guid collectorId, string daySlabCode, Guid? lineOfBusinessId, Guid? branchId, CancellationToken ct)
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

            return new Checked(collector, lob, branch);
        }
    }
    ```
  - [ ] 13.5 MODIFY `Finnova.Service/DebtCollection/Commands/AllocationRuleCommands.cs`
    - In `CreateAllocationRuleCommandHandler.Handle` replace the first three statements (`var collector = await guard.EnsureValidAsync(...)`) and the later uses so the effective scope is saved:
    ```csharp
            var code = request.Code.Trim();
            var slab = request.DaySlabCode.Trim();
            var checkedRule = await guard.EnsureValidAsync(
                request.DebtCollectorId, slab, request.LineOfBusinessId, request.BranchId, ct);
            var collector = checkedRule.Collector;
    ```
      Then use `checkedRule.LineOfBusinessId` and `checkedRule.BranchId` in place of `request.LineOfBusinessId` and `request.BranchId` in `RuleCriteriaExistsAsync(...)` and in the `new DebtCollectorAllocationRule { ... }` initializer, and change the return line to `return rule.ToResponse(new Dictionary<Guid, DebtCollectorMaster> { [collector.Id] = collector });`.
    - In `UpdateAllocationRuleCommandHandler.Handle` make the same change (`checkedRule`, effective LOB and Branch in the criteria check and in the `rule.LineOfBusinessId = ...` and `rule.BranchId = ...` assignments) and the same return line.
    - In `SetAllocationRuleActiveCommandHandler.Handle` no change (it already uses `GetCollectorsByIdsAsync`).
  - [ ] 13.6 MODIFY `Finnova.Service/DebtCollection/Queries/DebtCollectionQueries.cs`. In `GetAllocationReferencesQueryHandler` the `collectors` list is now `DebtCollectorMaster` rows; the line `collectors.Select(c => new CollectorOption(c.Id, c.Code, c.Name))` stays valid.
  - [ ] 13.7 MODIFY `Finnova.Service/DebtCollection/Commands/StartAssignmentRunCommand.cs`. Replace the block that builds `rules` and the collector sets (from `var rules = ...` to `var activeIds = ...`) with:
    ```csharp
            var collectors = await repository.GetActiveCollectorsAsync(ct);
            var collectorMap = collectors.ToDictionary(c => c.Id);
            var activeIds = collectors.Select(c => c.Id).ToHashSet();

            // A rule's blank LOB or Branch comes from the collector (R7.2); a conflicting rule is skipped (R7.3).
            var rules = new List<AllocationRuleView>();
            foreach (var r in await repository.GetActiveRulesAsync(ct))
            {
                if (!collectorMap.TryGetValue(r.DebtCollectorId, out var c)) continue;
                if (r.LineOfBusinessId is { } rl && c.LineOfBusinessId is { } cl && rl != cl) continue;
                if (r.BranchId is { } rb && c.BranchId is { } cb && rb != cb) continue;
                rules.Add(new AllocationRuleView(r.Id, r.Code, r.DebtCollectorId, r.DaySlabCode, r.Severity,
                    r.LineOfBusinessId ?? c.LineOfBusinessId, r.BranchId ?? c.BranchId, r.Priority, r.MaxActiveAccounts));
            }
    ```
    Delete the old `var rules = ...`, `var collectors = ...`, `var collectorMap = ...`, `var activeIds = ...` statements that this block replaces.
  - [ ] 13.8 MODIFY the tests of the auto-assignment spec
    - `StartAssignmentRunHandlerTests` (`NewHostAsync`): replace the `EntityMaster` collector with an Entity plus a collector row, and change the `Host.Collector` type:
    ```csharp
            var entity = new EntityMaster { Code = "AGY01", Name = "Agency One", EntityType = EntityType.DebtCollector };
            db.Entities.Add(entity);
            var collector = new DebtCollectorMaster
            {
                Code = "DC-01", Name = "Collector One", EntityId = entity.Id, CollectorType = DebtCollectorType.ThirdParty,
                CreatedBy = "t", UpdatedBy = "t",
            };
            db.DebtCollectorMasters.Add(collector);
            await db.SaveChangesAsync();
    ```
      and `public required DebtCollectorMaster Collector { get; init; }`.
    - `AllocationRuleHandlerTests` (`NewAsync`): do the same and return `DebtCollectorMaster` instead of `EntityMaster`. In `InactiveCollector_IsValidationError` set `collector.IsActive = false` and use `db.DebtCollectorMasters.Update(collector)`.
  - [ ] 13.9 MODIFY the UI of the auto-assignment spec. No change: `References.collectors` still has `id`, `code`, `name`.

## Completion Check (run by you, not by this spec)

- `dotnet build`, `dotnet test`, `npm run build`, `npm test` are green.
- Create one Entity Master Debt Collector, then `POST /api/ua/api/debt-collector-master` for an employee with a LOB and Branch. A second call for the same employee returns 409 `ERR-DCM-409`.
- Create an allocation rule for that collector without LOB or Branch. The saved rule shows the collector's LOB and Branch.
