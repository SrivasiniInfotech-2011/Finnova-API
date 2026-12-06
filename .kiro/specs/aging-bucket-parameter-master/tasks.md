# Implementation Plan: Aging Bucket Parameter Master (FINNOVA-68)

## Overview

Copy/paste plan. Backend root: `e:\Finnova\Finnova-API`. Frontend root: `E:\Finnova\Finnova-UI\Finnova-UI`. Apply tasks in order. `CREATE` blocks are full files. `MODIFY` blocks give an exact snippet and an anchor. Paths below use `/`; keep your OS separators.

Run after backend tasks 1 to 8:

```
dotnet ef migrations add AddAgingBucketMaster --project Finnova.Repository --startup-project Finnova.SystemAdminService
dotnet ef database update --project Finnova.Repository --startup-project Finnova.SystemAdminService
```

> **Implementation status (2026-12-06):** UI implemented in Finnova-UI on branch `feature/FINNOVA-29-debt-collection` (repo naming: `*.model.ts`, `interfaces/*.interface.ts`, `mock/*.mock.ts`, `real/*.real.ts`). API implemented on branch `feature/FINNOVA-29-debt-collection` together with `debt-collector-master`, `debt-collector-auto-assignment` and `debt-collector-dues-reassignment`, with one EF migration `AddDebtCollectionFeatures` (idempotent SQL in `docs/DebtCollection/AddDebtCollectionFeatures.sql`). Where the code in the repository differs from a block below, **the repository is authoritative**. Fixes made while implementing: scope repair (LOB/Branch per configuration, `AgingBucketResolver`, `AgingBucketOptions`, `GET current` and `GET settings`), day slab `Description`, version unique index without NULL filter.

## Tasks

- [ ] 1. Backend domain: enums and entities
  - [ ] 1.1 CREATE `Finnova.Models/Domain/Enums/AgingBucketEnums.cs`
    ```csharp
    namespace Finnova.Models.Domain.Enums;

    /// <summary>Classification category of a day slab (FINNOVA-68).</summary>
    public enum BucketCategory
    {
        Dlinq = 0,   // Delinquent
        Legal = 1,   // Legal Action / Court Cases
        Repos = 2,   // Repossession
        Wrtoff = 3,  // Written Off
        Oth = 4      // Others
    }

    /// <summary>Severity of an overdue value slab. Exactly four rows exist per configuration.</summary>
    public enum ValueSeverity
    {
        Low = 0,
        Medium = 1,
        High = 2,
        VeryHigh = 3
    }
    ```
  - [ ] 1.2 CREATE `Finnova.Models/Domain/Entities/AgingBucketEntities.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Domain.Entities;

    /// <summary>One immutable, numbered version of the aging bucket parameters. Exactly one is Current.</summary>
    public class AgingBucketConfig
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public int VersionNumber { get; set; }
        public bool IsCurrent { get; set; }
        public string? Remarks { get; set; }                       // max 500
        public string CreatedBy { get; set; } = string.Empty;      // max 100
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public List<AgingDaySlab> DaySlabs { get; set; } = new();
        public List<AgingValueSlab> ValueSlabs { get; set; } = new();
    }

    public class AgingDaySlab
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid ConfigId { get; set; }
        public string Code { get; set; } = string.Empty;           // max 20, unique per config
        public int FromDay { get; set; }
        public int ToDay { get; set; }
        public BucketCategory Category { get; set; }
        public int SortOrder { get; set; }
    }

    public class AgingValueSlab
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid ConfigId { get; set; }
        public ValueSeverity Severity { get; set; }
        public long FromValue { get; set; }
        public long? ToValue { get; set; }                         // null only for VeryHigh
        public int SortOrder { get; set; }
    }
    ```

- [ ] 2. Backend domain: exceptions
  - [ ] 2.1 CREATE `Finnova.Models/Domain/Exceptions/AgingBucketExceptions.cs`
    ```csharp
    namespace Finnova.Models.Domain.Exceptions;

    /// <summary>No aging bucket configuration exists yet. Maps to ERR-AGB-404.</summary>
    public class AgingBucketNotConfiguredException : Exception
    {
        public AgingBucketNotConfiguredException()
            : base("Aging bucket parameters have not been configured.") { }
    }

    /// <summary>Requested version does not exist. Maps to ERR-AGB-404.</summary>
    public class AgingBucketVersionNotFoundException : Exception
    {
        public AgingBucketVersionNotFoundException(int version)
            : base($"Aging bucket version {version} was not found.") { }
    }

    /// <summary>The Current version changed since the caller loaded it. Maps to ERR-AGB-409.</summary>
    public class AgingBucketConcurrencyException : Exception
    {
        public AgingBucketConcurrencyException()
            : base("The aging bucket configuration was changed by another user. Reload and try again.") { }
    }
    ```

- [ ] 3. Backend contracts
  - [ ] 3.1 CREATE `Finnova.Models/Contracts/AgingBucket/AgingBucketContracts.cs`
    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Contracts.AgingBucket;

    public sealed record AgingDaySlabDto(string Code, int FromDay, int ToDay, BucketCategory Category);
    public sealed record AgingValueSlabDto(ValueSeverity Severity, long FromValue, long? ToValue);

    public sealed record PublishAgingBucketRequest(
        List<AgingDaySlabDto>? DaySlabs,
        List<AgingValueSlabDto>? ValueSlabs,
        int? ExpectedVersion,
        string? Remarks);

    public sealed record AgingDaySlabResponse(
        Guid Id, string Code, string Label, int FromDay, int ToDay,
        BucketCategory Category, string CategoryDescription);

    public sealed record AgingValueSlabResponse(Guid Id, ValueSeverity Severity, long FromValue, long? ToValue);

    public sealed record AgingBucketConfigResponse(
        Guid Id, int VersionNumber, bool IsCurrent, string? Remarks, string CreatedBy, DateTime CreatedAtUtc,
        List<AgingDaySlabResponse> DaySlabs, List<AgingValueSlabResponse> ValueSlabs);

    public sealed record AgingBucketVersionSummary(
        Guid Id, int VersionNumber, bool IsCurrent, string? Remarks, string CreatedBy,
        DateTime CreatedAtUtc, int DaySlabCount);
    ```

- [ ] 4. Backend EF configuration and DbContext
  - [ ] 4.1 CREATE `Finnova.Repository/Configuration/AgingBucketConfigurations.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    namespace Finnova.Repository.Configuration;

    public class AgingBucketConfigConfiguration : IEntityTypeConfiguration<AgingBucketConfig>
    {
        public void Configure(EntityTypeBuilder<AgingBucketConfig> builder)
        {
            builder.ToTable("aging_bucket_configs");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Remarks).HasMaxLength(500);
            builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(100);
            builder.HasIndex(x => x.VersionNumber).IsUnique();
            // At most one Current version (R5.2).
            builder.HasIndex(x => x.IsCurrent).IsUnique().HasFilter("[IsCurrent] = 1");
            builder.HasMany(x => x.DaySlabs).WithOne().HasForeignKey(x => x.ConfigId).OnDelete(DeleteBehavior.Cascade);
            builder.HasMany(x => x.ValueSlabs).WithOne().HasForeignKey(x => x.ConfigId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class AgingDaySlabConfiguration : IEntityTypeConfiguration<AgingDaySlab>
    {
        public void Configure(EntityTypeBuilder<AgingDaySlab> builder)
        {
            builder.ToTable("aging_day_slabs");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Code).IsRequired().HasMaxLength(20);
            builder.HasIndex(x => new { x.ConfigId, x.Code }).IsUnique();
        }
    }

    public class AgingValueSlabConfiguration : IEntityTypeConfiguration<AgingValueSlab>
    {
        public void Configure(EntityTypeBuilder<AgingValueSlab> builder)
        {
            builder.ToTable("aging_value_slabs");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => new { x.ConfigId, x.Severity }).IsUnique();
        }
    }
    ```
  - [ ] 4.2 MODIFY `Finnova.Repository/Context/FinnovaDbContext.cs`. Insert after `public DbSet<CourtAuditEntry> CourtAuditEntries => Set<CourtAuditEntry>();`:
    ```csharp
    public DbSet<AgingBucketConfig> AgingBucketConfigs => Set<AgingBucketConfig>();
    public DbSet<AgingDaySlab> AgingDaySlabs => Set<AgingDaySlab>();
    public DbSet<AgingValueSlab> AgingValueSlabs => Set<AgingValueSlab>();
    ```
  - [ ] 4.3 MODIFY `Finnova.Repository/Configuration/ScreenProgramConfiguration.cs`. Replace the last seed line `Seed(25, "Receipts", "Receipts", seeded, "Operations"));` with the two lines below. If number 26 is already used by another change, use the next free number.
    ```csharp
            Seed(25, "Receipts", "Receipts", seeded, "Operations"),
            Seed(26, "AgingBucketMaster", "Aging Bucket Master", seeded, "Collections"));
    ```

- [ ] 5. Backend repository, interface, DI
  - [ ] 5.1 CREATE `Finnova.Repository/Interfaces/IAgingBucketRepository.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;

    namespace Finnova.Repository.Interfaces;

    public interface IAgingBucketRepository
    {
        /// <summary>The Current version with slabs, or null when none exists.</summary>
        Task<AgingBucketConfig?> GetCurrentAsync(CancellationToken ct);
        Task<AgingBucketConfig?> GetByVersionAsync(int versionNumber, CancellationToken ct);
        /// <summary>All versions, newest first (day slabs included for counts).</summary>
        Task<List<AgingBucketConfig>> ListVersionsAsync(CancellationToken ct);
        /// <summary>
        /// Atomically demotes the Current version and inserts <paramref name="next"/> as Current.
        /// Throws AgingBucketConcurrencyException when the Current version number differs from
        /// <paramref name="expectedCurrentVersion"/>.
        /// </summary>
        Task PublishAsync(AgingBucketConfig next, int? expectedCurrentVersion, CancellationToken ct);
    }
    ```
  - [ ] 5.2 CREATE `Finnova.Repository/Repositories/AgingBucketRepository.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;

    namespace Finnova.Repository.Repositories;

    public class AgingBucketRepository(FinnovaDbContext db) : IAgingBucketRepository
    {
        public Task<AgingBucketConfig?> GetCurrentAsync(CancellationToken ct) =>
            db.AgingBucketConfigs.AsNoTracking()
                .Include(x => x.DaySlabs).Include(x => x.ValueSlabs).AsSplitQuery()
                .SingleOrDefaultAsync(x => x.IsCurrent, ct);

        public Task<AgingBucketConfig?> GetByVersionAsync(int versionNumber, CancellationToken ct) =>
            db.AgingBucketConfigs.AsNoTracking()
                .Include(x => x.DaySlabs).Include(x => x.ValueSlabs).AsSplitQuery()
                .SingleOrDefaultAsync(x => x.VersionNumber == versionNumber, ct);

        public Task<List<AgingBucketConfig>> ListVersionsAsync(CancellationToken ct) =>
            db.AgingBucketConfigs.AsNoTracking()
                .Include(x => x.DaySlabs)
                .OrderByDescending(x => x.VersionNumber)
                .ToListAsync(ct);

        public async Task PublishAsync(AgingBucketConfig next, int? expectedCurrentVersion, CancellationToken ct)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var current = await db.AgingBucketConfigs.SingleOrDefaultAsync(x => x.IsCurrent, ct);
            if (current?.VersionNumber != expectedCurrentVersion)
                throw new AgingBucketConcurrencyException();

            if (current is not null)
            {
                current.IsCurrent = false;
                await db.SaveChangesAsync(ct);   // demote first so the unique filtered index never sees two Current rows
            }

            next.VersionNumber = (current?.VersionNumber ?? 0) + 1;
            next.IsCurrent = true;
            db.AgingBucketConfigs.Add(next);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                throw new AgingBucketConcurrencyException();   // lost a race on VersionNumber / IsCurrent
            }

            await tx.CommitAsync(ct);
        }
    }
    ```
  - [ ] 5.3 MODIFY `Finnova.Repository/DependencyInjection.cs`. Insert before `return services;`:
    ```csharp
    services.AddScoped<IAgingBucketRepository, AgingBucketRepository>();
    ```

- [ ] 6. Backend pure helpers
  - [ ] 6.1 CREATE `Finnova.Service/AgingBucket/Rules/AgingBucketRules.cs`
    ```csharp
    using System.Text.RegularExpressions;
    using Finnova.Models.Contracts.AgingBucket;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Service.AgingBucket.Rules;

    /// <summary>Pure validation of a day-slab and value-slab set (FINNOVA-68 R2, R3).</summary>
    public static class AgingBucketRules
    {
        public const int MaxDay = 999;

        public static readonly ValueSeverity[] SeverityOrder =
            { ValueSeverity.Low, ValueSeverity.Medium, ValueSeverity.High, ValueSeverity.VeryHigh };

        private static readonly Regex CodePattern = new("^[A-Z0-9_]{1,20}$", RegexOptions.Compiled);

        public static List<string> Validate(
            IReadOnlyList<AgingDaySlabDto> days, IReadOnlyList<AgingValueSlabDto> values)
        {
            var errors = new List<string>();
            ValidateDays(days, errors);
            ValidateValues(values, errors);
            return errors;
        }

        public static string SeverityLabel(ValueSeverity s) => s == ValueSeverity.VeryHigh ? "Very High" : s.ToString();

        private static void ValidateDays(IReadOnlyList<AgingDaySlabDto> days, List<string> errors)
        {
            if (days.Count == 0)
            {
                errors.Add("At least one day slab is required.");
                return;
            }

            foreach (var d in days)
            {
                if (string.IsNullOrWhiteSpace(d.Code) || !CodePattern.IsMatch(d.Code.Trim()))
                    errors.Add($"Day slab code '{d.Code}' must be 1-20 characters of A-Z, 0-9 or underscore.");
                if (!Enum.IsDefined(d.Category))
                    errors.Add($"Day slab '{d.Code}' has an invalid category.");
                if (d.FromDay < 0 || d.FromDay > MaxDay || d.ToDay < 0 || d.ToDay > MaxDay)
                    errors.Add($"Day slab '{d.Code}' must be between 0 and {MaxDay} days.");
                else if (d.ToDay < d.FromDay)
                    errors.Add($"Day slab '{d.Code}': To Day must not be less than From Day.");
            }

            foreach (var dup in days.GroupBy(d => d.Code?.Trim(), StringComparer.Ordinal)
                         .Where(g => g.Count() > 1).Select(g => g.Key))
                errors.Add($"Day slab code '{dup}' is used more than once.");

            var ordered = days.OrderBy(d => d.FromDay).ThenBy(d => d.ToDay).ToList();
            if (ordered[0].FromDay != 0)
                errors.Add("The first day slab must start at day 0.");

            for (var i = 1; i < ordered.Count; i++)
            {
                var prev = ordered[i - 1];
                var cur = ordered[i];
                if (cur.FromDay <= prev.ToDay)
                    errors.Add($"Day range overlaps with existing slab ({prev.FromDay}-{prev.ToDay})");
                else if (cur.FromDay != prev.ToDay + 1)
                    errors.Add($"Day range leaves a gap after slab ({prev.FromDay}-{prev.ToDay}); the next slab must start at {prev.ToDay + 1}.");
            }
        }

        private static void ValidateValues(IReadOnlyList<AgingValueSlabDto> values, List<string> errors)
        {
            if (values.Count != 4 || !values.Select(v => v.Severity).SequenceEqual(SeverityOrder))
            {
                errors.Add("Value Slabs must contain exactly 4 rows: Low, Medium, High, Very High");
                return;
            }

            if (values[0].FromValue != 0)
                errors.Add("The Low value slab must start at 0.");

            for (var i = 0; i < 4; i++)
            {
                var v = values[i];
                var label = SeverityLabel(v.Severity);
                if (v.FromValue < 0)
                    errors.Add($"{label} value slab: From Value must not be negative.");

                if (i < 3)
                {
                    if (v.ToValue is null)
                        errors.Add($"{label} value slab requires a To Value.");
                    else if (v.ToValue < v.FromValue)
                        errors.Add($"{label} value slab: To Value must not be less than From Value.");
                    else if (values[i + 1].FromValue != v.ToValue + 1)
                        errors.Add($"{SeverityLabel(values[i + 1].Severity)} value slab must start at {v.ToValue + 1}.");
                }
                else if (v.ToValue is not null)
                {
                    errors.Add("The Very High value slab must not have a To Value.");
                }
            }
        }
    }
    ```
  - [ ] 6.2 CREATE `Finnova.Service/AgingBucket/Resolution/AgingBucketSnapshot.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Service.AgingBucket.Resolution;

    public sealed record AgingClassification(
        string DaySlabCode, int FromDay, int ToDay, BucketCategory Category,
        ValueSeverity Severity, int ConfigVersion);

    /// <summary>
    /// Read-only, in-memory view of one aging bucket version. Pure: no I/O. Consumed by the Debt
    /// Collector auto-assignment engine and (later) reporting and provisioning.
    /// </summary>
    public sealed class AgingBucketSnapshot
    {
        private readonly IReadOnlyList<AgingDaySlab> _days;
        private readonly IReadOnlyList<AgingValueSlab> _values;

        private AgingBucketSnapshot(int version, IReadOnlyList<AgingDaySlab> days, IReadOnlyList<AgingValueSlab> values)
        {
            Version = version;
            _days = days;
            _values = values;
        }

        public int Version { get; }

        public IReadOnlyCollection<string> DaySlabCodes => _days.Select(d => d.Code).ToList();

        public static AgingBucketSnapshot From(AgingBucketConfig config) => new(
            config.VersionNumber,
            config.DaySlabs.OrderBy(d => d.FromDay).ToList(),
            config.ValueSlabs.OrderBy(v => v.Severity).ToList());

        /// <summary>Returns null when days are negative or no day slab exists.</summary>
        public AgingClassification? Classify(int overdueDays, decimal overdueAmount)
        {
            if (overdueDays < 0 || _days.Count == 0) return null;

            var slab = _days.FirstOrDefault(s => overdueDays >= s.FromDay && overdueDays <= s.ToDay)
                       ?? (overdueDays > _days[^1].ToDay ? _days[^1] : null);   // Assumption A4
            if (slab is null) return null;

            var whole = (long)Math.Floor(overdueAmount < 0 ? 0m : overdueAmount);
            var severity = _values.Count == 0
                ? ValueSeverity.Low
                : (_values.FirstOrDefault(v => whole >= v.FromValue && (v.ToValue is null || whole <= v.ToValue)) ?? _values[^1]).Severity;

            return new AgingClassification(slab.Code, slab.FromDay, slab.ToDay, slab.Category, severity, Version);
        }
    }
    ```

- [ ] 7. Backend service slice
  - [ ] 7.1 CREATE `Finnova.Service/Mappers/AgingBucketMapper.cs`
    ```csharp
    using Finnova.Models.Contracts.AgingBucket;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Service.Mappers;

    public static class AgingBucketMapper
    {
        public static string Describe(BucketCategory c) => c switch
        {
            BucketCategory.Dlinq => "Delinquent",
            BucketCategory.Legal => "Legal Action / Court Cases",
            BucketCategory.Repos => "Repossession",
            BucketCategory.Wrtoff => "Written Off",
            _ => "Others"
        };

        public static AgingBucketConfigResponse ToResponse(this AgingBucketConfig x) => new(
            x.Id, x.VersionNumber, x.IsCurrent, x.Remarks, x.CreatedBy, x.CreatedAtUtc,
            x.DaySlabs.OrderBy(d => d.FromDay)
                .Select(d => new AgingDaySlabResponse(d.Id, d.Code, $"{d.FromDay}-{d.ToDay}", d.FromDay, d.ToDay, d.Category, Describe(d.Category)))
                .ToList(),
            x.ValueSlabs.OrderBy(v => v.Severity)
                .Select(v => new AgingValueSlabResponse(v.Id, v.Severity, v.FromValue, v.ToValue))
                .ToList());

        public static AgingBucketVersionSummary ToSummary(this AgingBucketConfig x) => new(
            x.Id, x.VersionNumber, x.IsCurrent, x.Remarks, x.CreatedBy, x.CreatedAtUtc, x.DaySlabs.Count);
    }
    ```
  - [ ] 7.2 CREATE `Finnova.Service/AgingBucket/Commands/PublishAgingBucket/PublishAgingBucketCommand.cs`
    ```csharp
    using Finnova.Models.Contracts.AgingBucket;
    using MediatR;

    namespace Finnova.Service.AgingBucket.Commands.PublishAgingBucket;

    public sealed record PublishAgingBucketCommand(
        IReadOnlyList<AgingDaySlabDto> DaySlabs,
        IReadOnlyList<AgingValueSlabDto> ValueSlabs,
        int? ExpectedVersion,
        string? Remarks,
        string ActingAdmin) : IRequest<AgingBucketConfigResponse>;
    ```
  - [ ] 7.3 CREATE `Finnova.Service/AgingBucket/Commands/PublishAgingBucket/PublishAgingBucketCommandValidator.cs`
    ```csharp
    using FluentValidation;
    using Finnova.Service.AgingBucket.Rules;

    namespace Finnova.Service.AgingBucket.Commands.PublishAgingBucket;

    public class PublishAgingBucketCommandValidator : AbstractValidator<PublishAgingBucketCommand>
    {
        public PublishAgingBucketCommandValidator()
        {
            RuleFor(x => x.ExpectedVersion).GreaterThanOrEqualTo(1).When(x => x.ExpectedVersion.HasValue)
                .WithMessage("Expected version must be 1 or greater.");
            RuleFor(x => x.Remarks).MaximumLength(500).WithMessage("Remarks must not exceed 500 characters.");
            RuleFor(x => x.ActingAdmin).NotEmpty();

            RuleFor(x => x).Custom((cmd, ctx) =>
            {
                foreach (var message in AgingBucketRules.Validate(cmd.DaySlabs, cmd.ValueSlabs))
                    ctx.AddFailure("Slabs", message);
            });
        }
    }
    ```
  - [ ] 7.4 CREATE `Finnova.Service/AgingBucket/Commands/PublishAgingBucket/PublishAgingBucketCommandHandler.cs`
    ```csharp
    using Finnova.Models.Contracts.AgingBucket;
    using Finnova.Models.Domain.Entities;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.Mappers;
    using MediatR;

    namespace Finnova.Service.AgingBucket.Commands.PublishAgingBucket;

    public class PublishAgingBucketCommandHandler(IAgingBucketRepository repository)
        : IRequestHandler<PublishAgingBucketCommand, AgingBucketConfigResponse>
    {
        public async Task<AgingBucketConfigResponse> Handle(PublishAgingBucketCommand request, CancellationToken ct)
        {
            var next = new AgingBucketConfig
            {
                Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
                CreatedBy = request.ActingAdmin,
                CreatedAtUtc = DateTime.UtcNow,
            };

            var order = 0;
            foreach (var d in request.DaySlabs.OrderBy(d => d.FromDay))
                next.DaySlabs.Add(new AgingDaySlab
                {
                    Code = d.Code.Trim(), FromDay = d.FromDay, ToDay = d.ToDay,
                    Category = d.Category, SortOrder = order++,
                });

            order = 0;
            foreach (var v in request.ValueSlabs)
                next.ValueSlabs.Add(new AgingValueSlab
                {
                    Severity = v.Severity, FromValue = v.FromValue, ToValue = v.ToValue, SortOrder = order++,
                });

            await repository.PublishAsync(next, request.ExpectedVersion, ct);
            return next.ToResponse();
        }
    }
    ```
  - [ ] 7.5 CREATE `Finnova.Service/AgingBucket/Queries/AgingBucketQueries.cs`
    ```csharp
    using Finnova.Models.Contracts.AgingBucket;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.Mappers;
    using MediatR;

    namespace Finnova.Service.AgingBucket.Queries;

    public sealed record GetCurrentAgingBucketQuery() : IRequest<AgingBucketConfigResponse>;
    public sealed record GetAgingBucketVersionQuery(int VersionNumber) : IRequest<AgingBucketConfigResponse>;
    public sealed record ListAgingBucketVersionsQuery() : IRequest<List<AgingBucketVersionSummary>>;

    public class GetCurrentAgingBucketQueryHandler(IAgingBucketRepository repository)
        : IRequestHandler<GetCurrentAgingBucketQuery, AgingBucketConfigResponse>
    {
        public async Task<AgingBucketConfigResponse> Handle(GetCurrentAgingBucketQuery request, CancellationToken ct)
            => (await repository.GetCurrentAsync(ct) ?? throw new AgingBucketNotConfiguredException()).ToResponse();
    }

    public class GetAgingBucketVersionQueryHandler(IAgingBucketRepository repository)
        : IRequestHandler<GetAgingBucketVersionQuery, AgingBucketConfigResponse>
    {
        public async Task<AgingBucketConfigResponse> Handle(GetAgingBucketVersionQuery request, CancellationToken ct)
            => (await repository.GetByVersionAsync(request.VersionNumber, ct)
                ?? throw new AgingBucketVersionNotFoundException(request.VersionNumber)).ToResponse();
    }

    public class ListAgingBucketVersionsQueryHandler(IAgingBucketRepository repository)
        : IRequestHandler<ListAgingBucketVersionsQuery, List<AgingBucketVersionSummary>>
    {
        public async Task<List<AgingBucketVersionSummary>> Handle(ListAgingBucketVersionsQuery request, CancellationToken ct)
            => (await repository.ListVersionsAsync(ct)).Select(x => x.ToSummary()).ToList();
    }
    ```

- [ ] 8. Backend authorization, controller, middleware, gateway
  - [ ] 8.1 MODIFY `Finnova.Service/Authorization/ProgramAccessPolicyNames.cs`. Insert after the `CourtModify` constant:
    ```csharp
    public const string AgingBucketQuery = "ProgramAccess.AgingBucketMaster.Query";
    public const string AgingBucketModify = "ProgramAccess.AgingBucketMaster.Modify";
    ```
  - [ ] 8.2 MODIFY `Finnova.Service/Authorization/ProgramAccessCatalog.cs`
    - After the `CourtModify` requirement field add:
    ```csharp
    public static readonly ProgramAccessRequirement AgingBucketQuery = Create("AgingBucketMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement AgingBucketModify = Create("AgingBucketMaster", ProgramAccessAction.Modify);
    ```
    - In `Policies()`, after the `CourtModify` yield add:
    ```csharp
    yield return (ProgramAccessPolicyNames.AgingBucketQuery, AgingBucketQuery);
    yield return (ProgramAccessPolicyNames.AgingBucketModify, AgingBucketModify);
    ```
  - [ ] 8.3 CREATE `Finnova.SystemAdminService/Controllers/AgingBucketController.cs`
    ```csharp
    using System.Security.Claims;
    using Finnova.Models.Contracts.AgingBucket;
    using Finnova.Service.AgingBucket.Commands.PublishAgingBucket;
    using Finnova.Service.AgingBucket.Queries;
    using Finnova.Service.Authorization;
    using MediatR;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    namespace Finnova.SystemAdminService.Controllers;

    /// <summary>Aging Bucket Parameter Master (FINNOVA-68).</summary>
    [ApiController]
    [Route("api/aging-bucket")]
    public class AgingBucketController(IMediator mediator) : ControllerBase
    {
        /// <summary>Current configuration. 404 when none exists.</summary>
        [HttpGet]
        [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketQuery)]
        public async Task<ActionResult<AgingBucketConfigResponse>> GetCurrent()
            => Ok(await mediator.Send(new GetCurrentAgingBucketQuery()));

        /// <summary>Version list, newest first.</summary>
        [HttpGet("versions")]
        [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketQuery)]
        public async Task<ActionResult<List<AgingBucketVersionSummary>>> ListVersions()
            => Ok(await mediator.Send(new ListAgingBucketVersionsQuery()));

        [HttpGet("versions/{versionNumber:int}")]
        [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketQuery)]
        public async Task<ActionResult<AgingBucketConfigResponse>> GetVersion(int versionNumber)
            => Ok(await mediator.Send(new GetAgingBucketVersionQuery(versionNumber)));

        /// <summary>Publish a new version (create and modify). 409 when ExpectedVersion is stale.</summary>
        [HttpPut]
        [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketModify)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<AgingBucketConfigResponse>> Publish([FromBody] PublishAgingBucketRequest r)
            => Ok(await mediator.Send(new PublishAgingBucketCommand(
                r.DaySlabs ?? new(), r.ValueSlabs ?? new(), r.ExpectedVersion, r.Remarks, GetActor())));

        private string GetActor()
            => User.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? User.FindFirstValue("sub")
               ?? User.FindFirstValue(ClaimTypes.Name)
               ?? User.Identity?.Name
               ?? string.Empty;
    }
    ```
  - [ ] 8.4 MODIFY `Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs`
    - After the line that declares `fallbackIdentityCode` (and before `var (status, code, detail) = ex switch`), insert:
    ```csharp
    var isAgingBucket = ctx.Request.Path.StartsWithSegments("/api/aging-bucket", StringComparison.OrdinalIgnoreCase);
    var validationAgingCode = isAgingBucket ? "ERR-AGB-400" : validationIdentityCode;
    var fallbackAgingCode = isAgingBucket ? "ERR-AGB-500" : fallbackIdentityCode;
    ```
    - Before the comment `// ---- shared: validation failures and unhandled fallback (path-scoped code) ----` insert:
    ```csharp
                // ---- Aging Bucket Master (typed, no message sniffing) ----
                AgingBucketNotConfiguredException => (404, "ERR-AGB-404", ex.Message),
                AgingBucketVersionNotFoundException => (404, "ERR-AGB-404", ex.Message),
                AgingBucketConcurrencyException => (409, "ERR-AGB-409", ex.Message),
    ```
    - In the last two switch arms replace `validationIdentityCode` with `validationAgingCode` and `fallbackIdentityCode` with `fallbackAgingCode`.
    - Note: later specs add more path-scoped codes. If another spec has already changed these two arms, chain the new variable onto the existing last one instead of replacing it.
  - [ ] 8.5 MODIFY `Finnova.ApiGateway/appsettings.json`. Insert in `ReverseProxy:Routes`, before `"ua-route"`:
    ```json
          "ua-aging-bucket-alias-route": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/aging-bucket/{**catch-all}" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
          "ua-aging-bucket-alias-root": {
            "ClusterId": "systemadmin-cluster",
            "Match": { "Path": "/api/ua/api/aging-bucket" },
            "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
          },
    ```

- [ ] 9. Backend tests (`Finnova.Tests`)
  - [ ] 9.1 CREATE `Finnova.Tests/Infrastructure/InMemoryAgingBucketRepository.cs`
    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;

    namespace Finnova.Tests.Infrastructure;

    public sealed class InMemoryAgingBucketRepository : IAgingBucketRepository
    {
        private readonly List<AgingBucketConfig> _store = new();

        public Task<AgingBucketConfig?> GetCurrentAsync(CancellationToken ct)
            => Task.FromResult(_store.SingleOrDefault(x => x.IsCurrent));

        public Task<AgingBucketConfig?> GetByVersionAsync(int versionNumber, CancellationToken ct)
            => Task.FromResult(_store.SingleOrDefault(x => x.VersionNumber == versionNumber));

        public Task<List<AgingBucketConfig>> ListVersionsAsync(CancellationToken ct)
            => Task.FromResult(_store.OrderByDescending(x => x.VersionNumber).ToList());

        public Task PublishAsync(AgingBucketConfig next, int? expectedCurrentVersion, CancellationToken ct)
        {
            var current = _store.SingleOrDefault(x => x.IsCurrent);
            if (current?.VersionNumber != expectedCurrentVersion) throw new AgingBucketConcurrencyException();
            if (current is not null) current.IsCurrent = false;
            next.VersionNumber = (current?.VersionNumber ?? 0) + 1;
            next.IsCurrent = true;
            _store.Add(next);
            return Task.CompletedTask;
        }
    }
    ```
  - [ ] 9.2 CREATE `Finnova.Tests/Unit/AgingBucketTests.cs`
    ```csharp
    using FsCheck;
    using FsCheck.Xunit;
    using Finnova.Models.Contracts.AgingBucket;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Service.AgingBucket.Commands.PublishAgingBucket;
    using Finnova.Service.AgingBucket.Resolution;
    using Finnova.Service.AgingBucket.Rules;
    using Finnova.Tests.Infrastructure;
    using Xunit;

    namespace Finnova.Tests.Unit;

    public class AgingBucketTests
    {
        private static List<AgingValueSlabDto> ValidValues() => new()
        {
            new(ValueSeverity.Low, 0, 10_000),
            new(ValueSeverity.Medium, 10_001, 50_000),
            new(ValueSeverity.High, 50_001, 200_000),
            new(ValueSeverity.VeryHigh, 200_001, null),
        };

        private static List<AgingDaySlabDto> ValidDays() => new()
        {
            new("B1", 0, 30, BucketCategory.Dlinq),
            new("B2", 31, 60, BucketCategory.Dlinq),
            new("B3", 61, 999, BucketCategory.Legal),
        };

        private static AgingBucketConfig ToConfig(List<AgingDaySlabDto> days, List<AgingValueSlabDto> values) => new()
        {
            VersionNumber = 1, IsCurrent = true,
            DaySlabs = days.Select(d => new AgingDaySlab { Code = d.Code, FromDay = d.FromDay, ToDay = d.ToDay, Category = d.Category }).ToList(),
            ValueSlabs = values.Select(v => new AgingValueSlab { Severity = v.Severity, FromValue = v.FromValue, ToValue = v.ToValue }).ToList(),
        };

        [Fact]
        public void ValidSet_HasNoErrors() => Assert.Empty(AgingBucketRules.Validate(ValidDays(), ValidValues()));

        [Fact]
        public void OverlappingDaySlab_IsRejectedWithNamedMessage()
        {
            var days = new List<AgingDaySlabDto> { new("B1", 0, 30, BucketCategory.Dlinq), new("B2", 25, 60, BucketCategory.Dlinq) };
            var errors = AgingBucketRules.Validate(days, ValidValues());
            Assert.Contains("Day range overlaps with existing slab (0-30)", errors);
        }

        [Fact]
        public void GapBetweenDaySlabs_IsRejected()
        {
            var days = new List<AgingDaySlabDto> { new("B1", 0, 30, BucketCategory.Dlinq), new("B2", 40, 60, BucketCategory.Dlinq) };
            Assert.Contains(AgingBucketRules.Validate(days, ValidValues()), e => e.Contains("gap") && e.Contains("31"));
        }

        [Fact]
        public void FirstSlabMustStartAtZero_AndMaxIs999()
        {
            var days = new List<AgingDaySlabDto> { new("B1", 1, 1000, BucketCategory.Dlinq) };
            var errors = AgingBucketRules.Validate(days, ValidValues());
            Assert.Contains("The first day slab must start at day 0.", errors);
            Assert.Contains(errors, e => e.Contains("between 0 and 999"));
        }

        [Fact]
        public void FifthValueSlab_IsRejected()
        {
            var values = ValidValues();
            values.Add(new(ValueSeverity.VeryHigh, 300_000, null));
            Assert.Contains("Value Slabs must contain exactly 4 rows: Low, Medium, High, Very High",
                AgingBucketRules.Validate(ValidDays(), values));
        }

        [Fact]
        public void ValueSlabGapAndOpenEnd_AreChecked()
        {
            var values = ValidValues();
            values[1] = new(ValueSeverity.Medium, 10_005, 50_000);
            values[3] = new(ValueSeverity.VeryHigh, 200_001, 999_999);
            var errors = AgingBucketRules.Validate(ValidDays(), values);
            Assert.Contains(errors, e => e.Contains("Medium value slab must start at 10001"));
            Assert.Contains("The Very High value slab must not have a To Value.", errors);
        }

        [Fact]
        public void Snapshot_ClassifiesAndClampsPastLastSlab()
        {
            var snap = AgingBucketSnapshot.From(ToConfig(
                new() { new("B1", 0, 30, BucketCategory.Dlinq), new("B2", 31, 90, BucketCategory.Legal) }, ValidValues()));

            var a = snap.Classify(15, 5_000m)!;
            Assert.Equal("B1", a.DaySlabCode);
            Assert.Equal(ValueSeverity.Low, a.Severity);

            var b = snap.Classify(500, 250_000.75m)!;
            Assert.Equal("B2", b.DaySlabCode);          // clamped into the last slab
            Assert.Equal(ValueSeverity.VeryHigh, b.Severity);

            Assert.Null(snap.Classify(-1, 10m));
        }

        [Fact]
        public async Task Publish_SwitchesCurrent_AndRejectsStaleExpectedVersion()
        {
            var repo = new InMemoryAgingBucketRepository();
            var handler = new PublishAgingBucketCommandHandler(repo);

            var v1 = await handler.Handle(new(ValidDays(), ValidValues(), null, "first", "admin-1"), CancellationToken.None);
            Assert.Equal(1, v1.VersionNumber);

            var v2 = await handler.Handle(new(ValidDays(), ValidValues(), 1, null, "admin-1"), CancellationToken.None);
            Assert.Equal(2, v2.VersionNumber);
            Assert.False((await repo.GetByVersionAsync(1, CancellationToken.None))!.IsCurrent);

            await Assert.ThrowsAsync<AgingBucketConcurrencyException>(() =>
                handler.Handle(new(ValidDays(), ValidValues(), 1, null, "admin-1"), CancellationToken.None));
        }

        [Fact]
        public void Validator_ReportsEveryFailedRule()
        {
            var cmd = new PublishAgingBucketCommand(
                new List<AgingDaySlabDto> { new("b1", 5, 3, BucketCategory.Dlinq) }, new List<AgingValueSlabDto>(), null, null, "admin-1");
            var result = new PublishAgingBucketCommandValidator().Validate(cmd);
            Assert.False(result.IsValid);
            Assert.True(result.Errors.Count >= 3);
        }

        // Feature: aging-bucket-parameter-master, Property 1: contiguous slabs validate and classify every day.
        [Property(MaxTest = 100)]
        public Property ContiguousSlabs_ValidateAndClassifyEveryDay(NonEmptyArray<byte> widths)
        {
            var days = new List<AgingDaySlabDto>();
            var from = 0;
            var i = 0;
            foreach (var w in widths.Get.Take(20))
            {
                var to = Math.Min(from + (w % 50), 999);
                days.Add(new($"B{i++}", from, to, BucketCategory.Dlinq));
                if (to >= 999) break;
                from = to + 1;
            }

            if (AgingBucketRules.Validate(days, ValidValues()).Count != 0) return false.ToProperty();

            var snap = AgingBucketSnapshot.From(ToConfig(days, ValidValues()));
            var ok = Enumerable.Range(0, 1000).All(d =>
            {
                var c = snap.Classify(d, 0m);
                var expected = days.FirstOrDefault(s => d >= s.FromDay && d <= s.ToDay) ?? days[^1];
                return c is not null && c.DaySlabCode == expected.Code;
            });
            return ok.ToProperty();
        }
    }
    ```

- [ ] 10. Frontend model, service interface, real, mock, toggle (`src/`)
  - Verify the `api` import path and the toggle style against `src/services/real/lookup.service.ts` and `src/services/lookup.service.ts`, and mirror them if they differ. This plan assumes `import api from '../api'` (the shared axios instance whose base URL already carries `/api/ua/api`).
  - [ ] 10.1 CREATE `src/models/agingBucket.ts`
    ```ts
    export type BucketCategory = 'Dlinq' | 'Legal' | 'Repos' | 'Wrtoff' | 'Oth';
    export type ValueSeverity = 'Low' | 'Medium' | 'High' | 'VeryHigh';

    export const CATEGORY_LABELS: Record<BucketCategory, string> = {
      Dlinq: 'Dlinq - Delinquent',
      Legal: 'Legal - Legal Action / Court Cases',
      Repos: 'Repos - Repossession',
      Wrtoff: 'Wrtoff - Written Off',
      Oth: 'Oth - Others',
    };

    export const SEVERITY_LABELS: Record<ValueSeverity, string> = {
      Low: 'Low',
      Medium: 'Medium',
      High: 'High',
      VeryHigh: 'Very High',
    };

    export interface AgingDaySlab {
      code: string;
      fromDay: number;
      toDay: number;
      category: BucketCategory;
    }

    export interface AgingValueSlab {
      severity: ValueSeverity;
      fromValue: number;
      toValue: number | null;
    }

    export interface AgingBucketConfig {
      id: string;
      versionNumber: number;
      isCurrent: boolean;
      remarks?: string | null;
      createdBy: string;
      createdAtUtc: string;
      daySlabs: (AgingDaySlab & { id: string; label: string; categoryDescription: string })[];
      valueSlabs: (AgingValueSlab & { id: string })[];
    }

    export interface AgingBucketVersionSummary {
      id: string;
      versionNumber: number;
      isCurrent: boolean;
      remarks?: string | null;
      createdBy: string;
      createdAtUtc: string;
      daySlabCount: number;
    }

    export interface PublishAgingBucketRequest {
      daySlabs: AgingDaySlab[];
      valueSlabs: AgingValueSlab[];
      expectedVersion: number | null;
      remarks?: string;
    }
    ```
  - [ ] 10.2 CREATE `src/services/interfaces/agingBucket.service.interface.ts`
    ```ts
    import type {
      AgingBucketConfig,
      AgingBucketVersionSummary,
      PublishAgingBucketRequest,
    } from '../../models/agingBucket';

    export interface IAgingBucketService {
      /** Current configuration, or null when none has been saved yet (HTTP 404). */
      getCurrent(): Promise<AgingBucketConfig | null>;
      listVersions(): Promise<AgingBucketVersionSummary[]>;
      publish(request: PublishAgingBucketRequest): Promise<AgingBucketConfig>;
    }
    ```
  - [ ] 10.3 CREATE `src/services/real/agingBucket.service.ts`
    ```ts
    import axios from 'axios';
    import api from '../api';
    import type {
      AgingBucketConfig,
      AgingBucketVersionSummary,
      PublishAgingBucketRequest,
    } from '../../models/agingBucket';
    import type { IAgingBucketService } from '../interfaces/agingBucket.service.interface';

    export class AgingBucketService implements IAgingBucketService {
      async getCurrent(): Promise<AgingBucketConfig | null> {
        try {
          const { data } = await api.get<AgingBucketConfig>('/aging-bucket');
          return data;
        } catch (e) {
          if (axios.isAxiosError(e) && e.response?.status === 404) return null;
          throw e;
        }
      }

      async listVersions(): Promise<AgingBucketVersionSummary[]> {
        const { data } = await api.get<AgingBucketVersionSummary[]>('/aging-bucket/versions');
        return data;
      }

      async publish(request: PublishAgingBucketRequest): Promise<AgingBucketConfig> {
        const { data } = await api.put<AgingBucketConfig>('/aging-bucket', request);
        return data;
      }
    }
    ```
  - [ ] 10.4 CREATE `src/services/mock/agingBucket.service.ts`
    ```ts
    import type {
      AgingBucketConfig,
      AgingBucketVersionSummary,
      PublishAgingBucketRequest,
    } from '../../models/agingBucket';
    import type { IAgingBucketService } from '../interfaces/agingBucket.service.interface';
    import { validateAgingBucket } from '../../utils/agingBucketValidation';

    export class MockAgingBucketService implements IAgingBucketService {
      private versions: AgingBucketConfig[] = [];

      async getCurrent(): Promise<AgingBucketConfig | null> {
        return this.versions.find((v) => v.isCurrent) ?? null;
      }

      async listVersions(): Promise<AgingBucketVersionSummary[]> {
        return [...this.versions]
          .sort((a, b) => b.versionNumber - a.versionNumber)
          .map((v) => ({
            id: v.id,
            versionNumber: v.versionNumber,
            isCurrent: v.isCurrent,
            remarks: v.remarks,
            createdBy: v.createdBy,
            createdAtUtc: v.createdAtUtc,
            daySlabCount: v.daySlabs.length,
          }));
      }

      async publish(request: PublishAgingBucketRequest): Promise<AgingBucketConfig> {
        const errors = validateAgingBucket(request.daySlabs, request.valueSlabs);
        if (errors.length > 0) throw new Error(errors.join('; '));

        const current = this.versions.find((v) => v.isCurrent);
        if ((current?.versionNumber ?? null) !== request.expectedVersion) {
          throw new Error('The aging bucket configuration was changed by another user. Reload and try again.');
        }
        if (current) current.isCurrent = false;

        const next: AgingBucketConfig = {
          id: crypto.randomUUID(),
          versionNumber: (current?.versionNumber ?? 0) + 1,
          isCurrent: true,
          remarks: request.remarks ?? null,
          createdBy: 'mock-user',
          createdAtUtc: new Date().toISOString(),
          daySlabs: [...request.daySlabs]
            .sort((a, b) => a.fromDay - b.fromDay)
            .map((d) => ({ ...d, id: crypto.randomUUID(), label: `${d.fromDay}-${d.toDay}`, categoryDescription: d.category })),
          valueSlabs: request.valueSlabs.map((v) => ({ ...v, id: crypto.randomUUID() })),
        };
        this.versions.push(next);
        return next;
      }
    }
    ```
  - [ ] 10.5 CREATE `src/services/agingBucket.service.ts` (toggle)
    ```ts
    import type { IAgingBucketService } from './interfaces/agingBucket.service.interface';
    import { AgingBucketService } from './real/agingBucket.service';
    import { MockAgingBucketService } from './mock/agingBucket.service';

    const useMock = import.meta.env.VITE_USE_MOCK_API === 'true';

    export const agingBucketService: IAgingBucketService = useMock
      ? new MockAgingBucketService()
      : new AgingBucketService();
    ```
  - [ ] 10.6 MODIFY the services barrels (`src/services/index.ts`, `src/services/interfaces/index.ts`) only if they exist: add `export * from './agingBucket.service';` and `export * from './agingBucket.service.interface';` mirroring how the lookup service is exported.

- [ ] 11. Frontend validation helper, page, route, nav
  - [ ] 11.1 CREATE `src/utils/agingBucketValidation.ts`
    ```ts
    import type { AgingDaySlab, AgingValueSlab, ValueSeverity } from '../models/agingBucket';

    export const MAX_DAY = 999;
    export const SEVERITY_ORDER: ValueSeverity[] = ['Low', 'Medium', 'High', 'VeryHigh'];
    const CODE_PATTERN = /^[A-Z0-9_]{1,20}$/;
    const label = (s: ValueSeverity) => (s === 'VeryHigh' ? 'Very High' : s);

    /** Mirrors the backend AgingBucketRules so the user sees the same messages before saving. */
    export function validateAgingBucket(days: AgingDaySlab[], values: AgingValueSlab[]): string[] {
      const errors: string[] = [];

      if (days.length === 0) {
        errors.push('At least one day slab is required.');
      } else {
        days.forEach((d) => {
          if (!CODE_PATTERN.test((d.code ?? '').trim()))
            errors.push(`Day slab code '${d.code}' must be 1-20 characters of A-Z, 0-9 or underscore.`);
          const ints = Number.isInteger(d.fromDay) && Number.isInteger(d.toDay);
          if (!ints || d.fromDay < 0 || d.fromDay > MAX_DAY || d.toDay < 0 || d.toDay > MAX_DAY)
            errors.push(`Day slab '${d.code}' must be between 0 and ${MAX_DAY} days.`);
          else if (d.toDay < d.fromDay)
            errors.push(`Day slab '${d.code}': To Day must not be less than From Day.`);
        });

        const seen = new Set<string>();
        const dup = new Set<string>();
        days.forEach((d) => {
          const c = d.code.trim();
          if (seen.has(c)) dup.add(c);
          seen.add(c);
        });
        dup.forEach((c) => errors.push(`Day slab code '${c}' is used more than once.`));

        const ordered = [...days].sort((a, b) => a.fromDay - b.fromDay || a.toDay - b.toDay);
        if (ordered[0].fromDay !== 0) errors.push('The first day slab must start at day 0.');
        for (let i = 1; i < ordered.length; i++) {
          const prev = ordered[i - 1];
          const cur = ordered[i];
          if (cur.fromDay <= prev.toDay)
            errors.push(`Day range overlaps with existing slab (${prev.fromDay}-${prev.toDay})`);
          else if (cur.fromDay !== prev.toDay + 1)
            errors.push(
              `Day range leaves a gap after slab (${prev.fromDay}-${prev.toDay}); the next slab must start at ${prev.toDay + 1}.`,
            );
        }
      }

      const orderOk = values.length === 4 && values.every((v, i) => v.severity === SEVERITY_ORDER[i]);
      if (!orderOk) {
        errors.push('Value Slabs must contain exactly 4 rows: Low, Medium, High, Very High');
        return errors;
      }
      if (values[0].fromValue !== 0) errors.push('The Low value slab must start at 0.');
      values.forEach((v, i) => {
        const name = label(v.severity);
        if (!Number.isInteger(v.fromValue) || v.fromValue < 0)
          errors.push(`${name} value slab: From Value must be a whole number, 0 or more.`);
        if (i < 3) {
          if (v.toValue === null || !Number.isInteger(v.toValue)) errors.push(`${name} value slab requires a whole-number To Value.`);
          else if (v.toValue < v.fromValue) errors.push(`${name} value slab: To Value must not be less than From Value.`);
          else if (values[i + 1].fromValue !== v.toValue + 1)
            errors.push(`${label(values[i + 1].severity)} value slab must start at ${v.toValue + 1}.`);
        } else if (v.toValue !== null) {
          errors.push('The Very High value slab must not have a To Value.');
        }
      });
      return errors;
    }
    ```
  - [ ] 11.2 CREATE `src/pages/AgingBucketMaster.tsx`
    ```tsx
    import { useCallback, useEffect, useState } from 'react';
    import {
      Alert, Box, Button, MenuItem, Paper, Select, Stack, Table, TableBody, TableCell,
      TableHead, TableRow, TextField, Typography,
    } from '@mui/material';
    import { agingBucketService } from '../services/agingBucket.service';
    import {
      CATEGORY_LABELS, SEVERITY_LABELS,
      type AgingBucketVersionSummary, type AgingDaySlab, type AgingValueSlab, type BucketCategory,
    } from '../models/agingBucket';
    import { MAX_DAY, SEVERITY_ORDER, validateAgingBucket } from '../utils/agingBucketValidation';

    const DEFAULT_DAYS: AgingDaySlab[] = [{ code: 'B1', fromDay: 0, toDay: 30, category: 'Dlinq' }];
    const DEFAULT_VALUES: AgingValueSlab[] = [
      { severity: 'Low', fromValue: 0, toValue: 10000 },
      { severity: 'Medium', fromValue: 10001, toValue: 50000 },
      { severity: 'High', fromValue: 50001, toValue: 200000 },
      { severity: 'VeryHigh', fromValue: 200001, toValue: null },
    ];

    const num = (v: string) => (v === '' ? NaN : Number(v));

    export default function AgingBucketMaster() {
      const [days, setDays] = useState<AgingDaySlab[]>(DEFAULT_DAYS);
      const [values, setValues] = useState<AgingValueSlab[]>(DEFAULT_VALUES);
      const [version, setVersion] = useState<number | null>(null);
      const [history, setHistory] = useState<AgingBucketVersionSummary[]>([]);
      const [errors, setErrors] = useState<string[]>([]);
      const [info, setInfo] = useState<string | null>(null);
      const [saving, setSaving] = useState(false);

      const load = useCallback(async () => {
        const current = await agingBucketService.getCurrent();
        if (current) {
          setDays(current.daySlabs.map(({ code, fromDay, toDay, category }) => ({ code, fromDay, toDay, category })));
          setValues(current.valueSlabs.map(({ severity, fromValue, toValue }) => ({ severity, fromValue, toValue })));
          setVersion(current.versionNumber);
        }
        setHistory(await agingBucketService.listVersions());
      }, []);

      useEffect(() => { void load(); }, [load]);

      const updateDay = (i: number, patch: Partial<AgingDaySlab>) =>
        setDays((rows) => rows.map((r, idx) => (idx === i ? { ...r, ...patch } : r)));
      const updateValue = (i: number, patch: Partial<AgingValueSlab>) =>
        setValues((rows) => rows.map((r, idx) => (idx === i ? { ...r, ...patch } : r)));

      const addDay = () =>
        setDays((rows) => {
          const last = rows[rows.length - 1];
          const from = last ? last.toDay + 1 : 0;
          return [...rows, { code: `B${rows.length + 1}`, fromDay: from, toDay: Math.min(from + 29, MAX_DAY), category: 'Dlinq' }];
        });
      const addValue = () =>
        setValues((rows) => {
          if (rows.length >= 4) return rows;
          const last = rows[rows.length - 1];
          return [...rows, { severity: SEVERITY_ORDER[rows.length], fromValue: (last?.toValue ?? 0) + 1, toValue: null }];
        });

      const save = async () => {
        setInfo(null);
        const found = validateAgingBucket(days, values);
        setErrors(found);
        if (found.length > 0) return;
        setSaving(true);
        try {
          const saved = await agingBucketService.publish({ daySlabs: days, valueSlabs: values, expectedVersion: version });
          setVersion(saved.versionNumber);
          setInfo(`Saved as version ${saved.versionNumber}.`);
          setHistory(await agingBucketService.listVersions());
        } catch (e) {
          setErrors([e instanceof Error ? e.message : 'Save failed. Reload and try again.']);
        } finally {
          setSaving(false);
        }
      };

      return (
        <Box p={3}>
          <Typography variant="h5" gutterBottom>Aging Bucket Parameter Master</Typography>
          {version !== null && <Typography variant="body2" gutterBottom>Current version: {version}</Typography>}
          {errors.length > 0 && (
            <Alert severity="error" sx={{ mb: 2 }}>
              {errors.map((e) => <div key={e}>{e}</div>)}
            </Alert>
          )}
          {info && <Alert severity="success" sx={{ mb: 2 }}>{info}</Alert>}

          <Paper sx={{ p: 2, mb: 3 }}>
            <Typography variant="subtitle1">Days slabs</Typography>
            <Table size="small">
              <TableHead>
                <TableRow><TableCell>Code</TableCell><TableCell>From Day</TableCell><TableCell>To Day</TableCell><TableCell>Category</TableCell><TableCell /></TableRow>
              </TableHead>
              <TableBody>
                {days.map((d, i) => (
                  <TableRow key={i}>
                    <TableCell><TextField size="small" value={d.code} inputProps={{ 'aria-label': `Code ${i + 1}` }} onChange={(e) => updateDay(i, { code: e.target.value.toUpperCase() })} /></TableCell>
                    <TableCell><TextField size="small" type="number" value={Number.isNaN(d.fromDay) ? '' : d.fromDay} inputProps={{ 'aria-label': `From Day ${i + 1}` }} onChange={(e) => updateDay(i, { fromDay: num(e.target.value) })} /></TableCell>
                    <TableCell><TextField size="small" type="number" value={Number.isNaN(d.toDay) ? '' : d.toDay} inputProps={{ 'aria-label': `To Day ${i + 1}` }} onChange={(e) => updateDay(i, { toDay: num(e.target.value) })} /></TableCell>
                    <TableCell>
                      <Select size="small" value={d.category} onChange={(e) => updateDay(i, { category: e.target.value as BucketCategory })}>
                        {(Object.keys(CATEGORY_LABELS) as BucketCategory[]).map((c) => <MenuItem key={c} value={c}>{CATEGORY_LABELS[c]}</MenuItem>)}
                      </Select>
                    </TableCell>
                    <TableCell><Button size="small" disabled={days.length === 1} onClick={() => setDays((r) => r.filter((_, idx) => idx !== i))}>Remove</Button></TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
            <Button sx={{ mt: 1 }} onClick={addDay} disabled={(days[days.length - 1]?.toDay ?? 0) >= MAX_DAY}>Add day slab</Button>
          </Paper>

          <Paper sx={{ p: 2, mb: 3 }}>
            <Typography variant="subtitle1">Value slabs</Typography>
            <Table size="small">
              <TableHead>
                <TableRow><TableCell>Severity</TableCell><TableCell>From Value</TableCell><TableCell>To Value</TableCell></TableRow>
              </TableHead>
              <TableBody>
                {values.map((v, i) => (
                  <TableRow key={v.severity}>
                    <TableCell>{SEVERITY_LABELS[v.severity]}</TableCell>
                    <TableCell><TextField size="small" type="number" value={Number.isNaN(v.fromValue) ? '' : v.fromValue} inputProps={{ 'aria-label': `From Value ${SEVERITY_LABELS[v.severity]}` }} onChange={(e) => updateValue(i, { fromValue: num(e.target.value) })} /></TableCell>
                    <TableCell>
                      {v.severity === 'VeryHigh'
                        ? 'No upper limit'
                        : <TextField size="small" type="number" value={v.toValue === null || Number.isNaN(v.toValue) ? '' : v.toValue} inputProps={{ 'aria-label': `To Value ${SEVERITY_LABELS[v.severity]}` }} onChange={(e) => updateValue(i, { toValue: Number.isNaN(num(e.target.value)) ? null : num(e.target.value) })} />}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
            <Stack direction="row" spacing={1} sx={{ mt: 1 }}>
              <Button onClick={addValue} disabled={values.length >= 4}>Add value slab</Button>
              <Button onClick={() => setValues((r) => r.slice(0, -1))} disabled={values.length <= 1}>Remove last</Button>
            </Stack>
          </Paper>

          <Button variant="contained" onClick={() => void save()} disabled={saving}>Save new version</Button>

          <Paper sx={{ p: 2, mt: 3 }}>
            <Typography variant="subtitle1">Version history</Typography>
            <Table size="small">
              <TableHead><TableRow><TableCell>Version</TableCell><TableCell>Saved by</TableCell><TableCell>Saved at (UTC)</TableCell><TableCell>Day slabs</TableCell><TableCell>Current</TableCell></TableRow></TableHead>
              <TableBody>
                {history.map((h) => (
                  <TableRow key={h.id}><TableCell>{h.versionNumber}</TableCell><TableCell>{h.createdBy}</TableCell><TableCell>{h.createdAtUtc}</TableCell><TableCell>{h.daySlabCount}</TableCell><TableCell>{h.isCurrent ? 'Yes' : ''}</TableCell></TableRow>
                ))}
              </TableBody>
            </Table>
          </Paper>
        </Box>
      );
    }
    ```
  - [ ] 11.3 MODIFY `src/App.tsx`. Add the import and a route next to the other master routes, wrapped the same way as they are (for example the same guard component used for `LookupMaster`):
    ```tsx
    import AgingBucketMaster from './pages/AgingBucketMaster';
    // ...
    <Route path="/collections/aging-bucket" element={<AgingBucketMaster />} />
    ```
  - [ ] 11.4 MODIFY `src/components/Layout.tsx`. Add one navigation entry in a "Collections" group, copying the shape of the neighbouring entries (label, path, program key):
    ```tsx
    { label: 'Aging Bucket Master', path: '/collections/aging-bucket', program: 'AgingBucketMaster' }
    ```

- [ ] 12. Frontend tests (Vitest + React Testing Library)
  - [ ] 12.1 CREATE `src/utils/agingBucketValidation.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { validateAgingBucket } from './agingBucketValidation';
    import type { AgingDaySlab, AgingValueSlab } from '../models/agingBucket';

    const values: AgingValueSlab[] = [
      { severity: 'Low', fromValue: 0, toValue: 10000 },
      { severity: 'Medium', fromValue: 10001, toValue: 50000 },
      { severity: 'High', fromValue: 50001, toValue: 200000 },
      { severity: 'VeryHigh', fromValue: 200001, toValue: null },
    ];
    const days: AgingDaySlab[] = [
      { code: 'B1', fromDay: 0, toDay: 30, category: 'Dlinq' },
      { code: 'B2', fromDay: 31, toDay: 90, category: 'Legal' },
    ];

    describe('validateAgingBucket', () => {
      it('accepts a valid set', () => {
        expect(validateAgingBucket(days, values)).toEqual([]);
      });

      it('rejects overlapping day slabs with the named slab', () => {
        const bad = [days[0], { code: 'B2', fromDay: 25, toDay: 60, category: 'Dlinq' as const }];
        expect(validateAgingBucket(bad, values)).toContain('Day range overlaps with existing slab (0-30)');
      });

      it('rejects a fifth value slab', () => {
        const five = [...values, { severity: 'VeryHigh' as const, fromValue: 1, toValue: null }];
        expect(validateAgingBucket(days, five)).toContain(
          'Value Slabs must contain exactly 4 rows: Low, Medium, High, Very High',
        );
      });
    });
    ```
  - [ ] 12.2 CREATE `src/services/mock/agingBucket.service.test.ts`
    ```ts
    import { describe, expect, it } from 'vitest';
    import { MockAgingBucketService } from './agingBucket.service';

    const request = (expectedVersion: number | null) => ({
      daySlabs: [{ code: 'B1', fromDay: 0, toDay: 30, category: 'Dlinq' as const }],
      valueSlabs: [
        { severity: 'Low' as const, fromValue: 0, toValue: 10 },
        { severity: 'Medium' as const, fromValue: 11, toValue: 20 },
        { severity: 'High' as const, fromValue: 21, toValue: 30 },
        { severity: 'VeryHigh' as const, fromValue: 31, toValue: null },
      ],
      expectedVersion,
    });

    describe('MockAgingBucketService', () => {
      it('versions on publish and rejects a stale expected version', async () => {
        const svc = new MockAgingBucketService();
        expect(await svc.getCurrent()).toBeNull();
        expect((await svc.publish(request(null))).versionNumber).toBe(1);
        expect((await svc.publish(request(1))).versionNumber).toBe(2);
        await expect(svc.publish(request(1))).rejects.toThrow(/changed by another user/);
        expect((await svc.listVersions()).map((v) => v.versionNumber)).toEqual([2, 1]);
      });
    });
    ```
  - [ ] 12.3 CREATE `src/pages/AgingBucketMaster.test.tsx`
    ```tsx
    import { render, screen } from '@testing-library/react';
    import { describe, expect, it, vi } from 'vitest';
    import AgingBucketMaster from './AgingBucketMaster';

    vi.mock('../services/agingBucket.service', () => ({
      agingBucketService: {
        getCurrent: vi.fn().mockResolvedValue(null),
        listVersions: vi.fn().mockResolvedValue([]),
        publish: vi.fn(),
      },
    }));

    describe('AgingBucketMaster', () => {
      it('shows four default value rows and disables adding a fifth', async () => {
        render(<AgingBucketMaster />);
        expect(await screen.findByText('Very High')).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Add value slab' })).toBeDisabled();
      });
    });
    ```
    (Needs `@testing-library/jest-dom` matchers in the Vitest setup file. If it is not set up, replace the two `toBeInTheDocument` / `toBeDisabled` assertions with `expect(...).toBeTruthy()` and `expect((el as HTMLButtonElement).disabled).toBe(true)`.)

## Completion Check (run by you, not by this spec)

- `dotnet build`, `dotnet test`, `npm run build`, `npm test` are green.
- `PUT /api/ua/api/aging-bucket` through the gateway returns version 1, then version 2 with `expectedVersion: 1`.
