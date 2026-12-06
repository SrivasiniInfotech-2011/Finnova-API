# Implementation Plan: Aging Bucket Parameter Master Management

## Overview

This plan converts the approved FINNOVA-68 requirements and design into copy-paste-ready backend and frontend implementation steps. It preserves the existing SystemAdmin host, canonical Line of Business and Lookup Value references, shared axios behavior, MUI conventions, and atomic aggregate persistence.

## Implementation preface

This document is the executable implementation handoff for FINNOVA-68. Apply the tasks in numeric order. Every code block is intended to be copied into the named repository path. The task file is the only deliverable for this phase; do not modify `requirements.md` or `design.md`.

The implementation assumes one parameter set per active Line of Business, SQL Server, required Days coverage `0..999`, required non-negative Credit Weightage from `0` through `100` with two decimal places, and four fixed Value severities. The canonical category source is the existing `LookupValue` table under `Module = "SystemAdmin"` and `LookupType = "AGING_BUCKET_CLASSIFICATION"`. The five approved codes are `Dlinq`, `Legal`, `Repos`, `Wrtoff`, and `Oth`. `Cheque Bounce` remains a visible disabled screenshot slot and is never submitted or persisted unless product approval adds a canonical lookup code.

The backend uses the existing `Finnova.SystemAdminService`, `SystemAdmin` policy, `FinnovaDbContext`, MediatR, FluentValidation, and middleware. The frontend uses React hooks, MUI, the shared axios instance, the existing LOB and Lookup services, and the interface/real/mock/toggle pattern. No duplicate reference table, Redux, RxJS, bilingual field, RTL behavior, or feature-specific axios client is permitted.

After the EF model files are copied, the implementation owner must run the migration commands below from `e:\Finnova\Finnova-API`. Do not run them during spec preparation:

```powershell
dotnet ef migrations add AddAgingBucketParameterMaster --project Finnova.Repository --startup-project Finnova.SystemAdminService
dotnet ef database update --project Finnova.Repository --startup-project Finnova.SystemAdminService
```

The migration must contain only the four Aging Bucket tables, their foreign keys, indexes, and the configured decimal/bigint column types. It must not create a Line of Business or Lookup Value table.

## Tasks

- [ ] 1. Create backend domain entities, enum, and exceptions
  - [ ] 1.1 **CREATE `Finnova.Models/Domain/Entities/AgingBucketParameter.cs`**

    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Domain.Entities;

    public sealed class AgingBucketParameter
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid LineOfBusinessId { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public LineOfBusiness? LineOfBusiness { get; set; }
        public ICollection<AgingBucketParameterCategory> Categories { get; set; } = new List<AgingBucketParameterCategory>();
        public ICollection<AgingBucketDaySlab> DaySlabs { get; set; } = new List<AgingBucketDaySlab>();
        public ICollection<AgingBucketValueSlab> ValueSlabs { get; set; } = new List<AgingBucketValueSlab>();
    }
    ```
    _Requirements: 1.1, 2.5, 7.1, 7.2._

  - [ ] 1.2 **CREATE `Finnova.Models/Domain/Entities/AgingBucketParameterCategory.cs`**

    ```csharp
    namespace Finnova.Models.Domain.Entities;

    public sealed class AgingBucketParameterCategory
    {
        public Guid ParameterId { get; set; }
        public Guid LookupValueId { get; set; }
        public AgingBucketParameter? Parameter { get; set; }
        public LookupValue? LookupValue { get; set; }
    }
    ```
    _Requirements: 1.4, 2.1, 2.2, 2.3._

  - [ ] 1.3 **CREATE `Finnova.Models/Domain/Entities/AgingBucketDaySlab.cs`**

    ```csharp
    namespace Finnova.Models.Domain.Entities;

    public sealed class AgingBucketDaySlab
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid ParameterId { get; set; }
        public int Sequence { get; set; }
        public int FromDay { get; set; }
        public int ToDay { get; set; }
        public string Description { get; set; } = string.Empty;
        public decimal CreditWeightage { get; set; }
        public AgingBucketParameter? Parameter { get; set; }
    }
    ```
    _Requirements: 3.1, 3.3, 4.1, 4.3._

  - [ ] 1.4 **CREATE `Finnova.Models/Domain/Entities/AgingBucketValueSlab.cs`**

    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Domain.Entities;

    public sealed class AgingBucketValueSlab
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid ParameterId { get; set; }
        public int Sequence { get; set; }
        public AgingBucketValueSeverity Severity { get; set; }
        public long FromValue { get; set; }
        public long ToValue { get; set; }
        public string Description { get; set; } = string.Empty;
        public AgingBucketParameter? Parameter { get; set; }
    }
    ```
    _Requirements: 5.1, 5.2, 6.1, 6.4._

  - [ ] 1.5 **CREATE `Finnova.Models/Domain/Enums/AgingBucketValueSeverity.cs`**

    ```csharp
    namespace Finnova.Models.Domain.Enums;

    public enum AgingBucketValueSeverity
    {
        Low = 0,
        Medium = 1,
        High = 2,
        VeryHigh = 3,
    }
    ```
    _Requirements: 5.1, 5.2, 5.5, 5.7._

  - [ ] 1.6 **CREATE `Finnova.Models/Domain/Exceptions/AgingBucketParameterExceptions.cs`**

    ```csharp
    namespace Finnova.Models.Domain.Exceptions;

    public abstract class AgingBucketParameterException : Exception
    {
        protected AgingBucketParameterException(string message, string errorCode) : base(message) => ErrorCode = errorCode;
        public string ErrorCode { get; }
    }

    public sealed class AgingBucketParameterNotFoundException : AgingBucketParameterException
    {
        public AgingBucketParameterNotFoundException(Guid id)
            : base($"Aging Bucket Parameter '{id}' was not found.", "ERR-ABP-404") { }
    }

    public sealed class AgingBucketParameterReferenceException : AgingBucketParameterException
    {
        public AgingBucketParameterReferenceException(string message)
            : base(message, "ERR-ABP-400") { }
    }

    public sealed class AgingBucketParameterRuleException : AgingBucketParameterException
    {
        public AgingBucketParameterRuleException(string message)
            : base(message, "ERR-ABP-400") { }
    }

    public sealed class AgingBucketParameterConflictException : AgingBucketParameterException
    {
        public AgingBucketParameterConflictException(string message)
            : base(message, "ERR-ABP-409") { }
    }
    ```
    _Requirements: 1.3, 1.5, 7.5, 7.6, 9.1, 9.5, 9.6._

- [ ] 2. Add backend contracts and EF model configuration
  - [ ] 2.1 **CREATE `Finnova.Models/Contracts/AgingBucketParameters/AgingBucketParameterRequests.cs`**

    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Contracts.AgingBucketParameters;

    public sealed record AgingBucketDaySlabRequest(
        int FromDay,
        int ToDay,
        string Description,
        decimal CreditWeightage);

    public sealed record AgingBucketValueSlabRequest(
        AgingBucketValueSeverity Severity,
        long FromValue,
        long ToValue,
        string Description);

    public sealed record AgingBucketParameterRequest(
        Guid LineOfBusinessId,
        bool? IsActive,
        IReadOnlyList<Guid> CategoryLookupValueIds,
        IReadOnlyList<AgingBucketDaySlabRequest> DaySlabs,
        IReadOnlyList<AgingBucketValueSlabRequest> ValueSlabs);
    ```
    _Requirements: 1.1, 2.1, 3.1, 4.3, 5.1, 6.1, 11.7._

  - [ ] 2.2 **CREATE `Finnova.Models/Contracts/AgingBucketParameters/AgingBucketParameterResponses.cs`**

    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Models.Contracts.AgingBucketParameters;

    public sealed record AgingBucketCategoryResponse(Guid LookupValueId, string Code, string Label);

    public sealed record AgingBucketDaySlabResponse(
        Guid Id,
        int Sequence,
        int FromDay,
        int ToDay,
        string Description,
        decimal CreditWeightage);

    public sealed record AgingBucketValueSlabResponse(
        Guid Id,
        int Sequence,
        AgingBucketValueSeverity Severity,
        long FromValue,
        long ToValue,
        string Description);

    public sealed record AgingBucketParameterResponse(
        Guid Id,
        Guid LineOfBusinessId,
        string LineOfBusinessName,
        bool IsActive,
        IReadOnlyList<AgingBucketCategoryResponse> Categories,
        IReadOnlyList<AgingBucketDaySlabResponse> DaySlabs,
        IReadOnlyList<AgingBucketValueSlabResponse> ValueSlabs,
        DateTime CreatedAt,
        DateTime UpdatedAt);

    public sealed record AgingBucketParameterSummaryResponse(
        Guid Id,
        Guid LineOfBusinessId,
        string LineOfBusinessName,
        bool IsActive,
        int CategoryCount,
        int DaySlabCount,
        int ValueSlabCount,
        DateTime UpdatedAt);
    ```
    _Requirements: 1.2, 1.7, 2.2, 3.8, 5.2, 8.2, 8.5._

  - [ ] 2.3 **CREATE `Finnova.Repository/Configuration/AgingBucketParameterConfiguration.cs`**

    ```csharp
    using Finnova.Models.Domain.Entities;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    namespace Finnova.Repository.Configuration;

    public sealed class AgingBucketParameterConfiguration : IEntityTypeConfiguration<AgingBucketParameter>
    {
        public void Configure(EntityTypeBuilder<AgingBucketParameter> builder)
        {
            builder.ToTable("aging_bucket_parameters");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.LineOfBusinessId).IsRequired();
            builder.Property(x => x.IsActive).IsRequired();
            builder.Property(x => x.CreatedAt).IsRequired();
            builder.Property(x => x.UpdatedAt).IsRequired();
            builder.HasOne(x => x.LineOfBusiness)
                .WithMany()
                .HasForeignKey(x => x.LineOfBusinessId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(x => x.LineOfBusinessId).IsUnique();
            builder.HasIndex(x => new { x.LineOfBusinessId, x.IsActive });
            builder.HasMany(x => x.Categories).WithOne(x => x.Parameter)
                .HasForeignKey(x => x.ParameterId).OnDelete(DeleteBehavior.Cascade);
            builder.HasMany(x => x.DaySlabs).WithOne(x => x.Parameter)
                .HasForeignKey(x => x.ParameterId).OnDelete(DeleteBehavior.Cascade);
            builder.HasMany(x => x.ValueSlabs).WithOne(x => x.Parameter)
                .HasForeignKey(x => x.ParameterId).OnDelete(DeleteBehavior.Cascade);
        }
    }
    ```
    _Requirements: 1.1, 7.1, 7.2, 7.6, 8.1._

  - [ ] 2.4 **CREATE `Finnova.Repository/Configuration/AgingBucketParameterCategoryConfiguration.cs`**

    ```csharp
    using Finnova.Models.Domain.Entities;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    namespace Finnova.Repository.Configuration;

    public sealed class AgingBucketParameterCategoryConfiguration : IEntityTypeConfiguration<AgingBucketParameterCategory>
    {
        public void Configure(EntityTypeBuilder<AgingBucketParameterCategory> builder)
        {
            builder.ToTable("aging_bucket_parameter_categories");
            builder.HasKey(x => new { x.ParameterId, x.LookupValueId });
            builder.HasOne(x => x.Parameter).WithMany(x => x.Categories)
                .HasForeignKey(x => x.ParameterId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.LookupValue).WithMany()
                .HasForeignKey(x => x.LookupValueId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(x => x.LookupValueId);
        }
    }
    ```
    _Requirements: 1.4, 2.2, 2.3._

  - [ ] 2.5 **CREATE `Finnova.Repository/Configuration/AgingBucketDaySlabConfiguration.cs`**

    ```csharp
    using Finnova.Models.Domain.Entities;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    namespace Finnova.Repository.Configuration;

    public sealed class AgingBucketDaySlabConfiguration : IEntityTypeConfiguration<AgingBucketDaySlab>
    {
        public void Configure(EntityTypeBuilder<AgingBucketDaySlab> builder)
        {
            builder.ToTable("aging_bucket_day_slabs");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Description).IsRequired().HasMaxLength(200);
            builder.Property(x => x.CreditWeightage).IsRequired().HasPrecision(5, 2);
            builder.Property(x => x.FromDay).IsRequired();
            builder.Property(x => x.ToDay).IsRequired();
            builder.Property(x => x.Sequence).IsRequired();
            builder.HasOne(x => x.Parameter).WithMany(x => x.DaySlabs)
                .HasForeignKey(x => x.ParameterId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.ParameterId, x.Sequence }).IsUnique();
            builder.HasIndex(x => new { x.ParameterId, x.FromDay });
        }
    }
    ```
    _Requirements: 3.1, 3.3, 4.1, 4.3, 7.1._

  - [ ] 2.6 **CREATE `Finnova.Repository/Configuration/AgingBucketValueSlabConfiguration.cs`**

    ```csharp
    using Finnova.Models.Domain.Entities;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    namespace Finnova.Repository.Configuration;

    public sealed class AgingBucketValueSlabConfiguration : IEntityTypeConfiguration<AgingBucketValueSlab>
    {
        public void Configure(EntityTypeBuilder<AgingBucketValueSlab> builder)
        {
            builder.ToTable("aging_bucket_value_slabs");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.FromValue).HasColumnType("bigint").IsRequired();
            builder.Property(x => x.ToValue).HasColumnType("bigint").IsRequired();
            builder.Property(x => x.Description).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Sequence).IsRequired();
            builder.HasOne(x => x.Parameter).WithMany(x => x.ValueSlabs)
                .HasForeignKey(x => x.ParameterId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.ParameterId, x.Severity }).IsUnique();
            builder.HasIndex(x => new { x.ParameterId, x.Sequence }).IsUnique();
        }
    }
    ```
    _Requirements: 5.1, 5.2, 5.5, 6.1, 6.4._

  - [ ] 2.7 **MODIFY `Finnova.Repository/Context/FinnovaDbContext.cs`**

    Find the existing line:

    ```csharp
    public DbSet<LookupValue> LookupValues => Set<LookupValue>();
    ```

    Insert these complete DbSet declarations immediately after it:

    ```csharp
    public DbSet<AgingBucketParameter> AgingBucketParameters => Set<AgingBucketParameter>();
    public DbSet<AgingBucketParameterCategory> AgingBucketParameterCategories => Set<AgingBucketParameterCategory>();
    public DbSet<AgingBucketDaySlab> AgingBucketDaySlabs => Set<AgingBucketDaySlab>();
    public DbSet<AgingBucketValueSlab> AgingBucketValueSlabs => Set<AgingBucketValueSlab>();
    ```
    The existing `using Finnova.Models.Domain.Entities;` already imports these types. Do not add a second `OnModelCreating` method.
    _Requirements: 7.1, 7.2, 8.1._

  - [ ] 2.8 **MODIFY `Finnova.Repository/DependencyInjection.cs`**

    Find the existing registration:

    ```csharp
    services.AddScoped<ILookupRepository, LookupRepository>();
    ```

    Insert the following immediately after it:

    ```csharp
    services.AddScoped<IAgingBucketParameterRepository, AgingBucketParameterRepository>();
    services.AddScoped<IAgingBucketReferenceRepository, AgingBucketReferenceRepository>();
    ```
    The required namespaces are already covered by the existing `Finnova.Repository.Interfaces` and `Finnova.Repository.Repositories` imports.
    _Requirements: 7.1, 7.2, 10.3._

  - [ ] 2.9 **MODIFY `Finnova.Repository/DependencyInjection.cs`** by running the migration command from the preface after all repository files in Tasks 3 and 4 exist. Review the generated migration and snapshot rather than hand-authoring timestamps. Confirm the generated files contain the four tables and no duplicate reference table.
    _Requirements: 7.1, 7.2, 7.3, 7.4._

- [ ] 3. Create repository contracts and implementations
  - [ ] 3.1 **CREATE `Finnova.Repository/Interfaces/IAgingBucketParameterRepository.cs`**

    ```csharp
    using Finnova.Models.Domain.Entities;

    namespace Finnova.Repository.Interfaces;

    public interface IAgingBucketParameterRepository
    {
        Task<AgingBucketParameter?> GetAggregateAsync(Guid id, CancellationToken ct);
        Task<(List<AgingBucketParameter> Items, int Total)> GetPagedAsync(Guid? lineOfBusinessId, bool? isActive, int page, int pageSize, CancellationToken ct);
        Task<AgingBucketParameter?> GetActiveCompleteByLineOfBusinessAsync(Guid lineOfBusinessId, CancellationToken ct);
        Task<bool> ExistsForLineOfBusinessAsync(Guid lineOfBusinessId, Guid? excludingId, CancellationToken ct);
        Task AddAggregateAsync(AgingBucketParameter aggregate, CancellationToken ct);
        Task ReplaceAggregateAsync(Guid id, AgingBucketParameter replacement, CancellationToken ct);
    }
    ```
    _Requirements: 7.1, 7.2, 7.3, 7.5, 8.1, 8.3._

  - [ ] 3.2 **CREATE `Finnova.Repository/Interfaces/IAgingBucketReferenceRepository.cs`**

    ```csharp
    namespace Finnova.Repository.Interfaces;

    public sealed record AgingBucketLineOfBusinessReference(Guid Id, string Name);
    public sealed record AgingBucketCategoryReference(Guid Id, string Code, string Label);

    public interface IAgingBucketReferenceRepository
    {
        Task<AgingBucketLineOfBusinessReference?> GetActiveLineOfBusinessAsync(Guid id, CancellationToken ct);
        Task<List<AgingBucketCategoryReference>> GetActiveCategoriesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    }
    ```
    _Requirements: 1.2, 1.3, 1.4, 1.5, 2.1, 9.4._

  - [ ] 3.3 **CREATE `Finnova.Repository/Repositories/AgingBucketParameterRepository.cs`**

    ```csharp
    using Finnova.Models.Domain.Entities;
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;

    namespace Finnova.Repository.Repositories;

    public sealed class AgingBucketParameterRepository : IAgingBucketParameterRepository
    {
        private readonly FinnovaDbContext _db;
        public AgingBucketParameterRepository(FinnovaDbContext db) => _db = db;

        private IQueryable<AgingBucketParameter> AggregateQuery(bool tracking)
        {
            var query = _db.AgingBucketParameters
                .Include(x => x.LineOfBusiness)
                .Include(x => x.Categories).ThenInclude(x => x.LookupValue)
                .Include(x => x.DaySlabs)
                .Include(x => x.ValueSlabs)
                .AsQueryable();
            return tracking ? query : query.AsNoTracking();
        }

        public Task<AgingBucketParameter?> GetAggregateAsync(Guid id, CancellationToken ct) =>
            AggregateQuery(false).SingleOrDefaultAsync(x => x.Id == id, ct);

        public async Task<(List<AgingBucketParameter> Items, int Total)> GetPagedAsync(
            Guid? lineOfBusinessId, bool? isActive, int page, int pageSize, CancellationToken ct)
        {
            var query = AggregateQuery(false);
            if (lineOfBusinessId.HasValue) query = query.Where(x => x.LineOfBusinessId == lineOfBusinessId.Value);
            if (isActive.HasValue) query = query.Where(x => x.IsActive == isActive.Value);
            var total = await query.CountAsync(ct);
            var items = await query.OrderBy(x => x.LineOfBusinessId).ThenBy(x => x.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return (items, total);
        }

        public async Task<AgingBucketParameter?> GetActiveCompleteByLineOfBusinessAsync(Guid lineOfBusinessId, CancellationToken ct)
        {
            var candidates = await AggregateQuery(false)
                .Where(x => x.LineOfBusinessId == lineOfBusinessId && x.IsActive)
                .OrderBy(x => x.UpdatedAt).ThenBy(x => x.Id)
                .ToListAsync(ct);
            return candidates.FirstOrDefault(x => x.Categories.Count > 0
                && x.DaySlabs.Count > 0
                && x.DaySlabs.OrderBy(y => y.FromDay).First().FromDay == 0
                && x.DaySlabs.OrderBy(y => y.ToDay).Last().ToDay == 999
                && x.ValueSlabs.Count == 4
                && x.ValueSlabs.Select(y => y.Severity).Distinct().Count() == 4);
        }

        public Task<bool> ExistsForLineOfBusinessAsync(Guid lineOfBusinessId, Guid? excludingId, CancellationToken ct) =>
            _db.AgingBucketParameters.AsNoTracking().AnyAsync(x =>
                x.LineOfBusinessId == lineOfBusinessId && (!excludingId.HasValue || x.Id != excludingId.Value), ct);

        public async Task AddAggregateAsync(AgingBucketParameter aggregate, CancellationToken ct)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(ct);
            await _db.AgingBucketParameters.AddAsync(aggregate, ct);
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        public async Task ReplaceAggregateAsync(Guid id, AgingBucketParameter replacement, CancellationToken ct)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(ct);
            var existing = await AggregateQuery(true).SingleOrDefaultAsync(x => x.Id == id, ct);
            if (existing is null) throw new InvalidOperationException($"Aging Bucket Parameter '{id}' was not found.");

            existing.LineOfBusinessId = replacement.LineOfBusinessId;
            existing.IsActive = replacement.IsActive;
            existing.UpdatedAt = replacement.UpdatedAt;
            _db.AgingBucketParameterCategories.RemoveRange(existing.Categories);
            _db.AgingBucketDaySlabs.RemoveRange(existing.DaySlabs);
            _db.AgingBucketValueSlabs.RemoveRange(existing.ValueSlabs);

            foreach (var category in replacement.Categories)
                existing.Categories.Add(new AgingBucketParameterCategory { ParameterId = id, LookupValueId = category.LookupValueId });
            foreach (var slab in replacement.DaySlabs)
                existing.DaySlabs.Add(new AgingBucketDaySlab
                {
                    ParameterId = id, Sequence = slab.Sequence, FromDay = slab.FromDay, ToDay = slab.ToDay,
                    Description = slab.Description, CreditWeightage = slab.CreditWeightage
                });
            foreach (var slab in replacement.ValueSlabs)
                existing.ValueSlabs.Add(new AgingBucketValueSlab
                {
                    ParameterId = id, Sequence = slab.Sequence, Severity = slab.Severity,
                    FromValue = slab.FromValue, ToValue = slab.ToValue, Description = slab.Description
                });

            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
    }
    ```
    _Requirements: 7.1, 7.2, 7.3, 7.4, 7.5, 8.3._

  - [ ] 3.4 **CREATE `Finnova.Repository/Repositories/AgingBucketReferenceRepository.cs`**

    ```csharp
    using Finnova.Repository.Context;
    using Finnova.Repository.Interfaces;
    using Microsoft.EntityFrameworkCore;

    namespace Finnova.Repository.Repositories;

    public sealed class AgingBucketReferenceRepository : IAgingBucketReferenceRepository
    {
        private const string Module = "SystemAdmin";
        private const string LookupType = "AGING_BUCKET_CLASSIFICATION";
        private static readonly string[] AllowedCodes = ["Dlinq", "Legal", "Repos", "Wrtoff", "Oth"];
        private readonly FinnovaDbContext _db;

        public AgingBucketReferenceRepository(FinnovaDbContext db) => _db = db;

        public Task<AgingBucketLineOfBusinessReference?> GetActiveLineOfBusinessAsync(Guid id, CancellationToken ct) =>
            _db.LinesOfBusiness.AsNoTracking()
                .Where(x => x.Id == id && x.IsActive)
                .Select(x => new AgingBucketLineOfBusinessReference(x.Id, x.LOB_Name))
                .SingleOrDefaultAsync(ct);

        public Task<List<AgingBucketCategoryReference>> GetActiveCategoriesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
        {
            if (ids.Count == 0) return Task.FromResult(new List<AgingBucketCategoryReference>());
            return _db.LookupValues.AsNoTracking()
                .Where(x => ids.Contains(x.Id) && x.Module == Module && x.LookupType == LookupType
                    && x.IsActive && AllowedCodes.Contains(x.Code))
                .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id)
                .Select(x => new AgingBucketCategoryReference(x.Id, x.Code, x.Value))
                .ToListAsync(ct);
        }
    }
    ```
    _Requirements: 1.2, 1.3, 1.4, 1.5, 2.1, 9.4._

- [ ] 4. Implement pure slab rules and normalization
  - [ ] 4.1 **CREATE `Finnova.Service/AgingBucketParameter/Validation/AgingBucketParameterRules.cs`**

    ```csharp
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Service.AgingBucketParameter.Validation;

    public static class AgingBucketParameterRules
    {
        public const string CategoryLookupType = "AGING_BUCKET_CLASSIFICATION";
        public const string CategoryModule = "SystemAdmin";
        public static readonly IReadOnlyList<string> AllowedCategoryCodes = ["Dlinq", "Legal", "Repos", "Wrtoff", "Oth"];
        public static readonly IReadOnlyList<AgingBucketValueSeverity> SeverityOrder =
            [AgingBucketValueSeverity.Low, AgingBucketValueSeverity.Medium, AgingBucketValueSeverity.High, AgingBucketValueSeverity.VeryHigh];

        public static string Normalize(string value) => value.Trim();
    }
    ```
    _Requirements: 2.1, 2.7, 4.1, 5.2, 5.7._

  - [ ] 4.2 **CREATE `Finnova.Service/AgingBucketParameter/Validation/AgingBucketSlabValidator.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Service.AgingBucketParameter.Validation;

    public sealed record AgingBucketRuleViolation(string Field, string Message);

    public sealed class AgingBucketSlabValidator
    {
        public IReadOnlyList<AgingBucketRuleViolation> ValidateDays(
            IReadOnlyList<AgingBucketDaySlabRequest> rows, bool requireFullCoverage)
        {
            var errors = new List<AgingBucketRuleViolation>();
            if (rows.Count == 0)
            {
                errors.Add(new("DaySlabs", "At least one Days slab is required."));
                return errors;
            }

            foreach (var row in rows.Select((value, index) => (value, index)))
            {
                var prefix = $"DaySlabs[{row.index}]";
                if (row.value.FromDay < 0 || row.value.FromDay > 999)
                    errors.Add(new($"{prefix}.FromDay", "From Day must be an integer between 0 and 999."));
                if (row.value.ToDay < 0 || row.value.ToDay > 999)
                    errors.Add(new($"{prefix}.ToDay", "To Day must be an integer between 0 and 999."));
                if (row.value.FromDay > row.value.ToDay)
                    errors.Add(new(prefix, "From Day must be less than or equal to To Day."));
                var description = row.value.Description?.Trim() ?? string.Empty;
                if (description.Length == 0)
                    errors.Add(new($"{prefix}.Description", "Description is required."));
                else if (description.Length > 200)
                    errors.Add(new($"{prefix}.Description", "Description must not exceed 200 characters."));
                if (row.value.CreditWeightage < 0m || row.value.CreditWeightage > 100m
                    || decimal.Round(row.value.CreditWeightage, 2) != row.value.CreditWeightage)
                    errors.Add(new($"{prefix}.CreditWeightage", "Credit Weightage must be between 0 and 100 with at most two decimal places."));
            }

            var ordered = rows.OrderBy(x => x.FromDay).ThenBy(x => x.ToDay).ToList();
            for (var index = 1; index < ordered.Count; index++)
            {
                var previous = ordered[index - 1];
                var current = ordered[index];
                if (current.FromDay <= previous.ToDay)
                    errors.Add(new("DaySlabs", $"Day range overlaps with existing slab ({previous.FromDay}-{previous.ToDay})"));
                else if (current.FromDay > previous.ToDay + 1)
                    errors.Add(new("DaySlabs", $"Day range has a gap between {previous.ToDay} and {current.FromDay}."));
            }

            if (requireFullCoverage && ordered.Count > 0)
            {
                if (ordered[0].FromDay != 0)
                    errors.Add(new("DaySlabs", "Active Days slabs must begin at day 0."));
                if (ordered[^1].ToDay != 999)
                    errors.Add(new("DaySlabs", "Active Days slabs must end at day 999."));
            }
            return errors;
        }

        public IReadOnlyList<AgingBucketRuleViolation> ValidateValues(
            IReadOnlyList<AgingBucketValueSlabRequest> rows)
        {
            var errors = new List<AgingBucketRuleViolation>();
            if (rows.Count != 4)
            {
                errors.Add(new("ValueSlabs", "Exactly four Value severity rows are required: Low, Medium, High, and Very High."));
                return errors;
            }

            var groups = rows.GroupBy(x => x.Severity).ToList();
            foreach (var severity in Enum.GetValues<AgingBucketValueSeverity>())
            {
                if (groups.All(x => x.Key != severity))
                    errors.Add(new("ValueSlabs", $"Value severity '{severity}' is required."));
            }
            if (groups.Any(x => x.Count() > 1))
                errors.Add(new("ValueSlabs", "Value severity rows must be unique."));

            foreach (var row in rows.Select((value, index) => (value, index)))
            {
                var prefix = $"ValueSlabs[{row.index}]";
                if (row.value.FromValue < 0 || row.value.ToValue < 0)
                    errors.Add(new(prefix, "Value thresholds must be non-negative integers."));
                if (row.value.FromValue > row.value.ToValue)
                    errors.Add(new(prefix, "From value must be less than or equal to To value."));
                var description = row.value.Description?.Trim() ?? string.Empty;
                if (description.Length == 0)
                    errors.Add(new($"{prefix}.Description", "Description is required."));
                else if (description.Length > 200)
                    errors.Add(new($"{prefix}.Description", "Description must not exceed 200 characters."));
            }
            return errors;
        }
    }
    ```
    _Requirements: 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7, 4.1, 4.2, 4.3, 4.4, 5.1, 5.3, 5.4, 5.5, 6.1, 6.2, 6.3._

  - [ ] 4.3 **CREATE `Finnova.Service/AgingBucketParameter/References/AgingBucketParameterReferenceResolver.cs`**

    ```csharp
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.AgingBucketParameter.Validation;

    namespace Finnova.Service.AgingBucketParameter.References;

    public sealed class AgingBucketParameterReferenceResolver
    {
        private readonly IAgingBucketReferenceRepository _references;
        public AgingBucketParameterReferenceResolver(IAgingBucketReferenceRepository references) => _references = references;

        public async Task<(AgingBucketLineOfBusinessReference Lob, List<AgingBucketCategoryReference> Categories)> ResolveAsync(
            Guid lineOfBusinessId, IReadOnlyList<Guid> categoryIds, CancellationToken ct)
        {
            var lob = await _references.GetActiveLineOfBusinessAsync(lineOfBusinessId, ct);
            if (lob is null)
                throw new AgingBucketParameterReferenceException($"Line of Business '{lineOfBusinessId}' was not found or is inactive.");
            if (categoryIds.Count == 0)
                throw new AgingBucketParameterReferenceException("At least one classification category is required.");
            if (categoryIds.Distinct().Count() != categoryIds.Count)
                throw new AgingBucketParameterReferenceException("Duplicate classification category references are not permitted.");

            var categories = await _references.GetActiveCategoriesAsync(categoryIds, ct);
            if (categories.Count != categoryIds.Count)
                throw new AgingBucketParameterReferenceException("One or more classification references are invalid, inactive, or unsupported.");
            if (categories.Any(x => !AgingBucketParameterRules.AllowedCategoryCodes.Contains(x.Code, StringComparer.Ordinal)))
                throw new AgingBucketParameterReferenceException("One or more classification references are outside the approved category set.");
            return (lob, categories);
        }
    }
    ```
    _Requirements: 1.3, 1.5, 2.1, 2.3, 2.4, 9.4._

- [ ] 5. Add CQRS commands, queries, validators, and mapper
  - [ ] 5.1 **CREATE `Finnova.Service/AgingBucketParameter/Mappers/AgingBucketParameterMapper.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Enums;

    namespace Finnova.Service.AgingBucketParameter.Mappers;

    public static class AgingBucketParameterMapper
    {
        public static AgingBucketParameterResponse ToResponse(this AgingBucketParameter entity) => new(
            entity.Id,
            entity.LineOfBusinessId,
            entity.LineOfBusiness?.LOB_Name ?? string.Empty,
            entity.IsActive,
            entity.Categories.OrderBy(x => x.LookupValue?.DisplayOrder).ThenBy(x => x.LookupValueId)
                .Select(x => new AgingBucketCategoryResponse(x.LookupValueId, x.LookupValue?.Code ?? string.Empty, x.LookupValue?.Value ?? string.Empty)).ToList(),
            entity.DaySlabs.OrderBy(x => x.Sequence).Select(x => new AgingBucketDaySlabResponse(
                x.Id, x.Sequence, x.FromDay, x.ToDay, x.Description, x.CreditWeightage)).ToList(),
            entity.ValueSlabs.OrderBy(x => x.Sequence).Select(x => new AgingBucketValueSlabResponse(
                x.Id, x.Sequence, x.Severity, x.FromValue, x.ToValue, x.Description)).ToList(),
            entity.CreatedAt,
            entity.UpdatedAt);

        public static AgingBucketParameterSummaryResponse ToSummary(this AgingBucketParameter entity) => new(
            entity.Id,
            entity.LineOfBusinessId,
            entity.LineOfBusiness?.LOB_Name ?? string.Empty,
            entity.IsActive,
            entity.Categories.Count,
            entity.DaySlabs.Count,
            entity.ValueSlabs.Count,
            entity.UpdatedAt);
    }
    ```
    _Requirements: 1.2, 1.7, 2.2, 3.8, 5.2, 8.2, 8.5._

  - [ ] 5.2 **CREATE `Finnova.Service/AgingBucketParameter/Commands/CreateAgingBucketParameter/CreateAgingBucketParameterCommand.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Commands.CreateAgingBucketParameter;

    public sealed record CreateAgingBucketParameterCommand(AgingBucketParameterRequest Request)
        : IRequest<AgingBucketParameterResponse>;
    ```

  - [ ] 5.3 **CREATE `Finnova.Service/AgingBucketParameter/Commands/CreateAgingBucketParameter/CreateAgingBucketParameterCommandValidator.cs`**

    ```csharp
    using FluentValidation;

    namespace Finnova.Service.AgingBucketParameter.Commands.CreateAgingBucketParameter;

    public sealed class CreateAgingBucketParameterCommandValidator : AbstractValidator<CreateAgingBucketParameterCommand>
    {
        public CreateAgingBucketParameterCommandValidator()
        {
            RuleFor(x => x.Request.LineOfBusinessId).NotEmpty();
            RuleFor(x => x.Request.CategoryLookupValueIds).NotNull().Must(x => x.Count > 0);
            RuleFor(x => x.Request.DaySlabs).NotNull().Must(x => x.Count > 0);
            RuleFor(x => x.Request.ValueSlabs).NotNull().Must(x => x.Count == 4)
                .WithMessage("Exactly four Value severity rows are required.");
        }
    }
    ```

  - [ ] 5.4 **CREATE `Finnova.Service/AgingBucketParameter/Commands/CreateAgingBucketParameter/CreateAgingBucketParameterCommandHandler.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.AgingBucketParameter.Mappers;
    using Finnova.Service.AgingBucketParameter.References;
    using Finnova.Service.AgingBucketParameter.Validation;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Commands.CreateAgingBucketParameter;

    public sealed class CreateAgingBucketParameterCommandHandler : IRequestHandler<CreateAgingBucketParameterCommand, AgingBucketParameterResponse>
    {
        private readonly IAgingBucketParameterRepository _repository;
        private readonly AgingBucketParameterReferenceResolver _resolver;
        private readonly AgingBucketSlabValidator _rules;

        public CreateAgingBucketParameterCommandHandler(IAgingBucketParameterRepository repository, IAgingBucketReferenceRepository references)
        {
            _repository = repository;
            _resolver = new AgingBucketParameterReferenceResolver(references);
            _rules = new AgingBucketSlabValidator();
        }

        public async Task<AgingBucketParameterResponse> Handle(CreateAgingBucketParameterCommand command, CancellationToken ct)
        {
            var request = command.Request;
            var dayErrors = _rules.ValidateDays(request.DaySlabs, request.IsActive ?? true);
            var valueErrors = _rules.ValidateValues(request.ValueSlabs);
            var errors = dayErrors.Concat(valueErrors).ToList();
            if (errors.Count > 0) throw new AgingBucketParameterRuleException(string.Join(" ", errors.Select(x => x.Message)));

            var references = await _resolver.ResolveAsync(request.LineOfBusinessId, request.CategoryLookupValueIds, ct);
            if (await _repository.ExistsForLineOfBusinessAsync(request.LineOfBusinessId, null, ct))
                throw new AgingBucketParameterConflictException("An Aging Bucket Parameter already exists for this Line of Business.");

            var now = DateTime.UtcNow;
            var entity = new AgingBucketParameter
            {
                LineOfBusinessId = request.LineOfBusinessId,
                IsActive = request.IsActive ?? true,
                CreatedAt = now,
                UpdatedAt = now,
                Categories = references.Categories.Select(x => new AgingBucketParameterCategory { LookupValueId = x.Id }).ToList(),
                DaySlabs = request.DaySlabs.OrderBy(x => x.FromDay).Select((x, i) => new AgingBucketDaySlab
                {
                    Sequence = i, FromDay = x.FromDay, ToDay = x.ToDay, Description = x.Description.Trim(), CreditWeightage = x.CreditWeightage
                }).ToList(),
                ValueSlabs = AgingBucketParameterRules.SeverityOrder.Select((severity, i) =>
                {
                    var x = request.ValueSlabs.Single(v => v.Severity == severity);
                    return new AgingBucketValueSlab { Sequence = i, Severity = severity, FromValue = x.FromValue, ToValue = x.ToValue, Description = x.Description.Trim() };
                }).ToList()
            };
            await _repository.AddAggregateAsync(entity, ct);
            var saved = await _repository.GetAggregateAsync(entity.Id, ct) ?? throw new AgingBucketParameterNotFoundException(entity.Id);
            return saved.ToResponse();
        }
    }
    ```
    _Requirements: 1.1, 1.2, 1.3, 1.5, 1.7, 2.1, 2.2, 3.3, 3.6, 5.1, 5.2, 6.4, 7.1, 7.3, 7.4._

  - [ ] 5.5 **CREATE `Finnova.Service/AgingBucketParameter/Commands/UpdateAgingBucketParameter/UpdateAgingBucketParameterCommand.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Commands.UpdateAgingBucketParameter;

    public sealed record UpdateAgingBucketParameterCommand(Guid Id, AgingBucketParameterRequest Request)
        : IRequest<AgingBucketParameterResponse>;
    ```

  - [ ] 5.6 **CREATE `Finnova.Service/AgingBucketParameter/Commands/UpdateAgingBucketParameter/UpdateAgingBucketParameterCommandValidator.cs`**

    ```csharp
    using FluentValidation;

    namespace Finnova.Service.AgingBucketParameter.Commands.UpdateAgingBucketParameter;

    public sealed class UpdateAgingBucketParameterCommandValidator : AbstractValidator<UpdateAgingBucketParameterCommand>
    {
        public UpdateAgingBucketParameterCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Request.LineOfBusinessId).NotEmpty();
            RuleFor(x => x.Request.CategoryLookupValueIds).NotNull().Must(x => x.Count > 0);
            RuleFor(x => x.Request.DaySlabs).NotNull().Must(x => x.Count > 0);
            RuleFor(x => x.Request.ValueSlabs).NotNull().Must(x => x.Count == 4)
                .WithMessage("Exactly four Value severity rows are required.");
        }
    }
    ```

  - [ ] 5.7 **CREATE `Finnova.Service/AgingBucketParameter/Commands/UpdateAgingBucketParameter/UpdateAgingBucketParameterCommandHandler.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Domain.Entities;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.AgingBucketParameter.Mappers;
    using Finnova.Service.AgingBucketParameter.References;
    using Finnova.Service.AgingBucketParameter.Validation;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Commands.UpdateAgingBucketParameter;

    public sealed class UpdateAgingBucketParameterCommandHandler : IRequestHandler<UpdateAgingBucketParameterCommand, AgingBucketParameterResponse>
    {
        private readonly IAgingBucketParameterRepository _repository;
        private readonly AgingBucketParameterReferenceResolver _resolver;
        private readonly AgingBucketSlabValidator _rules;

        public UpdateAgingBucketParameterCommandHandler(IAgingBucketParameterRepository repository, IAgingBucketReferenceRepository references)
        {
            _repository = repository;
            _resolver = new AgingBucketParameterReferenceResolver(references);
            _rules = new AgingBucketSlabValidator();
        }

        public async Task<AgingBucketParameterResponse> Handle(UpdateAgingBucketParameterCommand command, CancellationToken ct)
        {
            var current = await _repository.GetAggregateAsync(command.Id, ct);
            if (current is null) throw new AgingBucketParameterNotFoundException(command.Id);
            var request = command.Request;
            var errors = _rules.ValidateDays(request.DaySlabs, request.IsActive ?? current.IsActive)
                .Concat(_rules.ValidateValues(request.ValueSlabs)).ToList();
            if (errors.Count > 0) throw new AgingBucketParameterRuleException(string.Join(" ", errors.Select(x => x.Message)));

            var references = await _resolver.ResolveAsync(request.LineOfBusinessId, request.CategoryLookupValueIds, ct);
            if (await _repository.ExistsForLineOfBusinessAsync(request.LineOfBusinessId, command.Id, ct))
                throw new AgingBucketParameterConflictException("An Aging Bucket Parameter already exists for this Line of Business.");

            var replacement = new AgingBucketParameter
            {
                Id = command.Id,
                LineOfBusinessId = request.LineOfBusinessId,
                IsActive = request.IsActive ?? current.IsActive,
                CreatedAt = current.CreatedAt,
                UpdatedAt = DateTime.UtcNow,
                Categories = references.Categories.Select(x => new AgingBucketParameterCategory { LookupValueId = x.Id }).ToList(),
                DaySlabs = request.DaySlabs.OrderBy(x => x.FromDay).Select((x, i) => new AgingBucketDaySlab
                {
                    Sequence = i, FromDay = x.FromDay, ToDay = x.ToDay, Description = x.Description.Trim(), CreditWeightage = x.CreditWeightage
                }).ToList(),
                ValueSlabs = AgingBucketParameterRules.SeverityOrder.Select((severity, i) =>
                {
                    var x = request.ValueSlabs.Single(v => v.Severity == severity);
                    return new AgingBucketValueSlab { Sequence = i, Severity = severity, FromValue = x.FromValue, ToValue = x.ToValue, Description = x.Description.Trim() };
                }).ToList()
            };
            await _repository.ReplaceAggregateAsync(command.Id, replacement, ct);
            var saved = await _repository.GetAggregateAsync(command.Id, ct) ?? throw new AgingBucketParameterNotFoundException(command.Id);
            return saved.ToResponse();
        }
    }
    ```
    _Requirements: 1.7, 2.5, 2.6, 2.7, 3.6, 5.2, 7.2, 7.3, 7.5, 7.6._

  - [ ] 5.8 **CREATE `Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParametersPaged/GetAgingBucketParametersPagedQuery.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Contracts.Common;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Queries.GetAgingBucketParametersPaged;

    public sealed record GetAgingBucketParametersPagedQuery(Guid? LineOfBusinessId, bool? IsActive, int Page = 1, int PageSize = 20)
        : IRequest<PaginatedResponse<AgingBucketParameterSummaryResponse>>;
    ```

  - [ ] 5.9 **CREATE `Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParametersPaged/GetAgingBucketParametersPagedQueryValidator.cs`**

    ```csharp
    using FluentValidation;

    namespace Finnova.Service.AgingBucketParameter.Queries.GetAgingBucketParametersPaged;

    public sealed class GetAgingBucketParametersPagedQueryValidator : AbstractValidator<GetAgingBucketParametersPagedQuery>
    {
        public GetAgingBucketParametersPagedQueryValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        }
    }
    ```

  - [ ] 5.10 **CREATE `Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParametersPaged/GetAgingBucketParametersPagedQueryHandler.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Contracts.Common;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.AgingBucketParameter.Mappers;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Queries.GetAgingBucketParametersPaged;

    public sealed class GetAgingBucketParametersPagedQueryHandler : IRequestHandler<GetAgingBucketParametersPagedQuery, PaginatedResponse<AgingBucketParameterSummaryResponse>>
    {
        private readonly IAgingBucketParameterRepository _repository;
        public GetAgingBucketParametersPagedQueryHandler(IAgingBucketParameterRepository repository) => _repository = repository;

        public async Task<PaginatedResponse<AgingBucketParameterSummaryResponse>> Handle(GetAgingBucketParametersPagedQuery request, CancellationToken ct)
        {
            var result = await _repository.GetPagedAsync(request.LineOfBusinessId, request.IsActive, request.Page, request.PageSize, ct);
            return new PaginatedResponse<AgingBucketParameterSummaryResponse>(
                result.Items.Select(x => x.ToSummary()).ToList(), result.Total, request.Page, request.PageSize,
                Math.Max(1, (int)Math.Ceiling(result.Total / (double)request.PageSize)));
        }
    }
    ```

  - [ ] 5.11 **CREATE `Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParameterById/GetAgingBucketParameterByIdQuery.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Queries.GetAgingBucketParameterById;

    public sealed record GetAgingBucketParameterByIdQuery(Guid Id) : IRequest<AgingBucketParameterResponse>;
    ```

  - [ ] 5.12 **CREATE `Finnova.Service/AgingBucketParameter/Queries/GetAgingBucketParameterById/GetAgingBucketParameterByIdQueryHandler.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Domain.Exceptions;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.AgingBucketParameter.Mappers;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Queries.GetAgingBucketParameterById;

    public sealed class GetAgingBucketParameterByIdQueryHandler : IRequestHandler<GetAgingBucketParameterByIdQuery, AgingBucketParameterResponse>
    {
        private readonly IAgingBucketParameterRepository _repository;
        public GetAgingBucketParameterByIdQueryHandler(IAgingBucketParameterRepository repository) => _repository = repository;

        public async Task<AgingBucketParameterResponse> Handle(GetAgingBucketParameterByIdQuery request, CancellationToken ct)
        {
            var entity = await _repository.GetAggregateAsync(request.Id, ct);
            return entity is null ? throw new AgingBucketParameterNotFoundException(request.Id) : entity.ToResponse();
        }
    }
    ```

  - [ ] 5.13 **CREATE `Finnova.Service/AgingBucketParameter/Queries/GetActiveAgingBucketParameter/GetActiveAgingBucketParameterQuery.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Queries.GetActiveAgingBucketParameter;

    public sealed record GetActiveAgingBucketParameterQuery(Guid LineOfBusinessId) : IRequest<AgingBucketParameterResponse?>;
    ```

  - [ ] 5.14 **CREATE `Finnova.Service/AgingBucketParameter/Queries/GetActiveAgingBucketParameter/GetActiveAgingBucketParameterQueryHandler.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.AgingBucketParameter.Mappers;
    using MediatR;

    namespace Finnova.Service.AgingBucketParameter.Queries.GetActiveAgingBucketParameter;

    public sealed class GetActiveAgingBucketParameterQueryHandler : IRequestHandler<GetActiveAgingBucketParameterQuery, AgingBucketParameterResponse?>
    {
        private readonly IAgingBucketParameterRepository _repository;
        public GetActiveAgingBucketParameterQueryHandler(IAgingBucketParameterRepository repository) => _repository = repository;

        public async Task<AgingBucketParameterResponse?> Handle(GetActiveAgingBucketParameterQuery request, CancellationToken ct)
        {
            var entity = await _repository.GetActiveCompleteByLineOfBusinessAsync(request.LineOfBusinessId, ct);
            return entity?.ToResponse();
        }
    }
    ```
    _Requirements: 8.3, 8.4._

- [ ] 6. Wire controller, middleware, host, and gateway
  - [ ] 6.1 **CREATE `Finnova.SystemAdminService/Controllers/AgingBucketParameterController.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Contracts.Common;
    using Finnova.Service.AgingBucketParameter.Commands.CreateAgingBucketParameter;
    using Finnova.Service.AgingBucketParameter.Commands.UpdateAgingBucketParameter;
    using Finnova.Service.AgingBucketParameter.Queries.GetActiveAgingBucketParameter;
    using Finnova.Service.AgingBucketParameter.Queries.GetAgingBucketParameterById;
    using Finnova.Service.AgingBucketParameter.Queries.GetAgingBucketParametersPaged;
    using MediatR;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    namespace Finnova.SystemAdminService.Controllers;

    [ApiController]
    [Route("api/aging-bucket-parameter")]
    [Authorize(Policy = "SystemAdmin")]
    public sealed class AgingBucketParameterController : ControllerBase
    {
        private readonly IMediator _mediator;
        public AgingBucketParameterController(IMediator mediator) => _mediator = mediator;

        [HttpGet]
        public Task<PaginatedResponse<AgingBucketParameterSummaryResponse>> GetPaged(
            [FromQuery] Guid? lineOfBusinessId, [FromQuery] bool? isActive,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
            _mediator.Send(new GetAgingBucketParametersPagedQuery(lineOfBusinessId, isActive, page, pageSize));

        [HttpGet("{id:guid}")]
        public Task<AgingBucketParameterResponse> GetById(Guid id) =>
            _mediator.Send(new GetAgingBucketParameterByIdQuery(id));

        [HttpGet("active")]
        public Task<AgingBucketParameterResponse?> GetActive([FromQuery] Guid lineOfBusinessId) =>
            _mediator.Send(new GetActiveAgingBucketParameterQuery(lineOfBusinessId));

        [HttpPost]
        public async Task<ActionResult<AgingBucketParameterResponse>> Create([FromBody] AgingBucketParameterRequest request)
        {
            var response = await _mediator.Send(new CreateAgingBucketParameterCommand(request));
            return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
        }

        [HttpPut("{id:guid}")]
        public Task<AgingBucketParameterResponse> Update(Guid id, [FromBody] AgingBucketParameterRequest request) =>
            _mediator.Send(new UpdateAgingBucketParameterCommand(id, request));
    }
    ```
    _Requirements: 8.1, 8.2, 8.3, 10.1, 10.2, 10.3, 10.4._

  - [ ] 6.2 **MODIFY `Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs`**

    Find the existing switch arm block beginning with `LookupLockedException =>` and insert these typed arms immediately before it:

    ```csharp
                AgingBucketParameterNotFoundException agingNotFound =>
                    (StatusCodes.Status404NotFound, agingNotFound.ErrorCode, agingNotFound.Message),
                AgingBucketParameterReferenceException agingReference =>
                    (StatusCodes.Status400BadRequest, agingReference.ErrorCode, agingReference.Message),
                AgingBucketParameterRuleException agingRule =>
                    (StatusCodes.Status400BadRequest, agingRule.ErrorCode, agingRule.Message),
                AgingBucketParameterConflictException agingConflict =>
                    (StatusCodes.Status409Conflict, agingConflict.ErrorCode, agingConflict.Message),
    ```

    Find the existing lines:

    ```csharp
            var validationIdentityCode = isIdentityVerification ? "ERR-IVF-400" : validationCustomerCode;
            var fallbackIdentityCode = isIdentityVerification ? "ERR-IVF-500" : fallbackCustomerCode;
    ```

    Insert immediately after them:

    ```csharp
            var isAgingBucket = ctx.Request.Path.StartsWithSegments("/api/aging-bucket-parameter", StringComparison.OrdinalIgnoreCase);
            var agingValidationCode = isAgingBucket ? "ERR-ABP-400" : validationIdentityCode;
            var agingFallbackCode = isAgingBucket ? "ERR-ABP-500" : fallbackIdentityCode;
    ```

    Replace only the two existing shared switch arms:

    ```csharp
                FluentValidation.ValidationException v => (StatusCodes.Status400BadRequest, validationIdentityCode, v.Message),
                _ => (StatusCodes.Status500InternalServerError, fallbackIdentityCode, "Unexpected error.")
    ```

    with:

    ```csharp
                FluentValidation.ValidationException v => (StatusCodes.Status400BadRequest, agingValidationCode, v.Message),
                _ => (StatusCodes.Status500InternalServerError, agingFallbackCode, "Unexpected error.")
    ```

    Add this using at the top if it is not already present:

    ```csharp
    using Finnova.Models.Domain.Exceptions;
    ```

    Also add the frontend-compatible `message` extension immediately after the existing `problem.Extensions["code"] = code;` line:

    ```csharp
            problem.Extensions["message"] = detail;
    ```
    Preserve all existing exception arms and middleware order.
    _Requirements: 9.1, 9.2, 9.3, 9.5, 9.6._

  - [ ] 6.3 **MODIFY `Finnova.SystemAdminService/Program.cs`**

    Keep the existing `AddFinnovaRepository`, `AddFinnovaServices`, JWT, and `SystemAdmin` policy registrations. Add this comment immediately after the existing `builder.Services.AddFinnovaServices(builder.Configuration, FinnovaServiceModules.IdentityVerification);` anchor to document host registration without adding a duplicate DI graph:

    ```csharp
    // FINNOVA-68 uses the existing SystemAdmin host, JWT scheme, SystemAdmin policy,
    // MediatR assembly scan, FluentValidation pipeline, and AddFinnovaRepository registrations.
    // Aging Bucket handlers and validators are discovered from Finnova.Service automatically.
    ```

    Confirm that the existing middleware order remains `UseAuthentication`, then `UseAuthorization`, then `MapControllers`. Do not add a second host, JWT scheme, or authorization policy.
    _Requirements: 10.1, 10.2, 10.3, 10.4._

  - [ ] 6.4 **MODIFY `Finnova.ApiGateway/appsettings.json`**

    Find the existing `"Routes": {` opening inside `"ReverseProxy"`. Insert this complete route pair as the first entries inside `Routes`, before `ua-lookup-alias-route`:

    ```json
      "ua-aging-bucket-parameter-alias-route": {
        "ClusterId": "systemadmin-cluster",
        "Match": {
          "Path": "/api/ua/api/aging-bucket-parameter/{**catch-all}"
        },
        "Transforms": [
          { "PathRemovePrefix": "/api/ua/api" },
          { "PathPrefix": "/api" }
        ]
      },
      "ua-aging-bucket-parameter-alias-root": {
        "ClusterId": "systemadmin-cluster",
        "Match": {
          "Path": "/api/ua/api/aging-bucket-parameter"
        },
        "Transforms": [
          { "PathRemovePrefix": "/api/ua/api" },
          { "PathPrefix": "/api" }
        ]
      },
    ```

    The resulting UI paths are `/api/ua/api/aging-bucket-parameter`, `/api/ua/api/aging-bucket-parameter/{id}`, and `/api/ua/api/aging-bucket-parameter/active`. The transformed backend paths are `/api/aging-bucket-parameter`, `/api/aging-bucket-parameter/{id}`, and `/api/aging-bucket-parameter/active`. Keep `systemadmin-cluster` and default YARP Authorization forwarding unchanged.
    _Requirements: 10.5, 10.6._

- [ ] 7. Add backend unit and property tests
  - [ ] 7.1 **CREATE `Finnova.Tests/Unit/AgingBucketParameter/AgingBucketSlabValidatorTests.cs`**

    ```csharp
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Domain.Enums;
    using Finnova.Service.AgingBucketParameter.Validation;
    using Xunit;

    namespace Finnova.Tests.Unit.AgingBucketParameter;

    public sealed class AgingBucketSlabValidatorTests
    {
        private static AgingBucketDaySlabRequest Day(int from, int to) => new(from, to, $"Days {from}-{to}", 10m);
        private static AgingBucketValueSlabRequest Value(AgingBucketValueSeverity severity) => new(severity, 0, 1000, severity.ToString());
        private static IReadOnlyList<AgingBucketValueSlabRequest> Values() => Enum.GetValues<AgingBucketValueSeverity>().Select(Value).ToList();

        [Fact]
        public void Accepts_contiguous_full_coverage_days()
        {
            var result = new AgingBucketSlabValidator().ValidateDays(new[] { Day(0, 30), Day(31, 999) }, true);
            Assert.Empty(result);
        }

        [Fact]
        public void Returns_exact_overlap_message_for_zero_to_thirty_then_twenty_five()
        {
            var result = new AgingBucketSlabValidator().ValidateDays(new[] { Day(0, 30), Day(25, 999) }, false);
            Assert.Contains(result, x => x.Message == "Day range overlaps with existing slab (0-30)");
        }

        [Fact]
        public void Rejects_gap_and_out_of_range_boundary()
        {
            var result = new AgingBucketSlabValidator().ValidateDays(new[] { Day(0, 30), Day(32, 1000) }, true);
            Assert.Contains(result, x => x.Message.Contains("gap", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(result, x => x.Message.Contains("0 and 999", StringComparison.Ordinal));
        }

        [Fact]
        public void Rejects_weightage_with_more_than_two_decimal_places()
        {
            var result = new AgingBucketSlabValidator().ValidateDays(new[] { new AgingBucketDaySlabRequest(0, 999, "All", 10.123m) }, true);
            Assert.Contains(result, x => x.Field.EndsWith("CreditWeightage", StringComparison.Ordinal));
        }

        [Fact]
        public void Accepts_exactly_four_value_severities()
        {
            Assert.Empty(new AgingBucketSlabValidator().ValidateValues(Values()));
        }

        [Fact]
        public void Rejects_duplicate_value_severity_and_fifth_row()
        {
            var rows = Values().Concat(new[] { Value(AgingBucketValueSeverity.Low) }).ToList();
            var result = new AgingBucketSlabValidator().ValidateValues(rows);
            Assert.Contains(result, x => x.Message.Contains("Exactly four", StringComparison.Ordinal));
        }
    }
    ```
    _Requirements: 3.1, 3.2, 3.4, 3.5, 3.6, 4.3, 5.1, 5.3, 5.4, 5.5, 6.3._

  - [ ]* 7.2 **CREATE `Finnova.Tests/Property/AgingBucketParameter/AgingBucketSlabProperties.cs`**

    ```csharp
    using FsCheck;
    using FsCheck.Xunit;
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Domain.Enums;
    using Finnova.Service.AgingBucketParameter.Validation;

    namespace Finnova.Tests.Property.AgingBucketParameter;

    public sealed class AgingBucketSlabProperties
    {
        // Feature: aging-bucket-parameter-master-management, Property 1: Days endpoints stay within the supported domain.
        [Property(MaxTest = 100)]
        public Property DaysEndpointsAreAcceptedExactlyWithinDomain(int value)
        {
            var row = new AgingBucketDaySlabRequest(value, value, "Valid", 10m);
            var valid = new AgingBucketSlabValidator().ValidateDays(new[] { row }, false).All(x => !x.Field.EndsWith("Day", StringComparison.Ordinal));
            return (valid == (value is >= 0 and <= 999)).ToProperty();
        }

        // Feature: aging-bucket-parameter-master-management, Property 2: Days ranges have a valid direction.
        [Property(MaxTest = 100)]
        public Property DaysRangesRejectReverseDirection(PositiveInt seed)
        {
            var high = seed.Get % 999 + 1;
            var row = new AgingBucketDaySlabRequest(high, high - 1, "Invalid", 10m);
            var result = new AgingBucketSlabValidator().ValidateDays(new[] { row }, false);
            return result.Any(x => x.Message.Contains("less than or equal", StringComparison.Ordinal)).ToProperty();
        }

        // Feature: aging-bucket-parameter-master-management, Property 3: Ordered Days rows are contiguous.
        [Property(MaxTest = 100)]
        public Property ValidAdjacentRowsHaveNoGapOrOverlap(NonNegativeInt seed)
        {
            var split = seed.Get % 998;
            var rows = new[]
            {
                new AgingBucketDaySlabRequest(0, split, "A", 10m),
                new AgingBucketDaySlabRequest(split + 1, 999, "B", 20m)
            };
            return (!new AgingBucketSlabValidator().ValidateDays(rows, true).Any(x => x.Field == "DaySlabs" && x.Message.Contains("gap", StringComparison.OrdinalIgnoreCase))).ToProperty();
        }

        // Feature: aging-bucket-parameter-master-management, Property 4: Days descriptions satisfy the trimmed English length rule.
        [Property(MaxTest = 100)]
        public Property DescriptionsRequireTrimmedNonEmptyAtMostTwoHundred(NonNegativeInt seed)
        {
            var length = seed.Get % 201;
            var row = new AgingBucketDaySlabRequest(0, 999, new string('A', length), 10m);
            var hasDescriptionError = new AgingBucketSlabValidator().ValidateDays(new[] { row }, true).Any(x => x.Field.EndsWith("Description", StringComparison.Ordinal));
            return (hasDescriptionError == (length == 0 || length > 200)).ToProperty();
        }

        // Feature: aging-bucket-parameter-master-management, Property 5: Credit Weightage obeys percentage precision.
        [Property(MaxTest = 100)]
        public Property WeightageAcceptsOnlyPercentagePrecision(NonNegativeInt seed)
        {
            var value = seed.Get % 10001 / 100m;
            var row = new AgingBucketDaySlabRequest(0, 999, "Valid", value);
            return (!new AgingBucketSlabValidator().ValidateDays(new[] { row }, true).Any(x => x.Field.EndsWith("CreditWeightage", StringComparison.Ordinal))).ToProperty();
        }

        // Feature: aging-bucket-parameter-master-management, Property 6: Value ranges preserve integer order.
        [Property(MaxTest = 100)]
        public Property ValueRangesPreserveIntegerOrder(NonNegativeInt seed)
        {
            var from = seed.Get % 100000;
            var rows = Enum.GetValues<AgingBucketValueSeverity>().Select(x => new AgingBucketValueSlabRequest(x, from, from + 10, x.ToString())).ToList();
            var result = new AgingBucketSlabValidator().ValidateValues(rows);
            return result.All(x => !x.Message.Contains("less than or equal", StringComparison.Ordinal)).ToProperty();
        }
    }
    ```
    _Requirements: 3.1, 3.2, 3.3, 3.5, 4.1, 4.2, 4.3, 6.1, 6.3, 6.4._

  - [ ]* 7.3 **CREATE `Finnova.Tests/Unit/AgingBucketParameter/AgingBucketParameterHandlerTests.cs`**

    ```csharp
    using FluentValidation;
    using Moq;
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Domain.Enums;
    using Finnova.Models.Domain.Entities;
    using Finnova.Repository.Interfaces;
    using Finnova.Service.AgingBucketParameter.Commands.CreateAgingBucketParameter;
    using Xunit;

    namespace Finnova.Tests.Unit.AgingBucketParameter;

    public sealed class AgingBucketParameterHandlerTests
    {
        private static readonly Guid LobId = Guid.Parse("00000000-0000-0000-0000-000000000201");
        private static readonly Guid CategoryId = Guid.Parse("00000000-0000-0000-0000-000000000301");

        private static AgingBucketParameterRequest Request(bool active = true) => new(
            LobId,
            active,
            new[] { CategoryId },
            new[] { new AgingBucketDaySlabRequest(0, 999, "All overdue days", 100m) },
            Enum.GetValues<AgingBucketValueSeverity>().Select(x => new AgingBucketValueSlabRequest(x, 0, 1000, x.ToString())).ToList());

        [Fact]
        public async Task Rejects_unknown_lob_without_persisting()
        {
            var repository = new Mock<IAgingBucketParameterRepository>();
            var references = new Mock<IAgingBucketReferenceRepository>();
            references.Setup(x => x.GetActiveLineOfBusinessAsync(LobId, It.IsAny<CancellationToken>())).ReturnsAsync((AgingBucketLineOfBusinessReference?)null);
            var handler = new CreateAgingBucketParameterCommandHandler(repository.Object, references.Object);
            await Assert.ThrowsAsync<Exception>(() => handler.Handle(new(Request()), CancellationToken.None));
            repository.Verify(x => x.AddAggregateAsync(It.IsAny<AgingBucketParameter>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Rejects_duplicate_lob_configuration()
        {
            var repository = new Mock<IAgingBucketParameterRepository>();
            repository.Setup(x => x.ExistsForLineOfBusinessAsync(LobId, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);
            var references = new Mock<IAgingBucketReferenceRepository>();
            references.Setup(x => x.GetActiveLineOfBusinessAsync(LobId, It.IsAny<CancellationToken>())).ReturnsAsync(new AgingBucketLineOfBusinessReference(LobId, "Retail Lending"));
            references.Setup(x => x.GetActiveCategoriesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync(new List<AgingBucketCategoryReference> { new(CategoryId, "Dlinq", "Delinquent") });
            var handler = new CreateAgingBucketParameterCommandHandler(repository.Object, references.Object);
            await Assert.ThrowsAsync<Exception>(() => handler.Handle(new(Request()), CancellationToken.None);
            repository.Verify(x => x.AddAggregateAsync(It.IsAny<AgingBucketParameter>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }
    ```
    _Requirements: 1.3, 7.3, 7.6, 9.4._

- [ ] 8. Add backend integration fixture and API tests
  - [ ] 8.1 **MODIFY `Finnova.Tests/Integration/SystemAdminAppFactory.cs`**

    Find the two existing `EnsureRow` calls in `SeedTestData`:

    ```csharp
        EnsureRow("SystemAdmin", "SYS_TXN_TYPE", "DEBIT", "Debit", 1, active: true, locked: true);
        EnsureRow("Origination", "MARITAL_STATUS", "SIN", "Single", 1, active: true, locked: false);
    ```

    Insert the following complete seed calls immediately after them:

    ```csharp
        EnsureRow("SystemAdmin", "AGING_BUCKET_CLASSIFICATION", "Dlinq", "Delinquent", 1, active: true, locked: true);
        EnsureRow("SystemAdmin", "AGING_BUCKET_CLASSIFICATION", "Legal", "Legal Action / Court Cases", 2, active: true, locked: true);
        EnsureRow("SystemAdmin", "AGING_BUCKET_CLASSIFICATION", "Repos", "Repossession", 3, active: true, locked: true);
        EnsureRow("SystemAdmin", "AGING_BUCKET_CLASSIFICATION", "Wrtoff", "Written Off", 4, active: true, locked: true);
        EnsureRow("SystemAdmin", "AGING_BUCKET_CLASSIFICATION", "Oth", "Others", 5, active: true, locked: true);
        if (!db.LinesOfBusiness.Any(x => x.Id == Guid.Parse("00000000-0000-0000-0000-000000000201")))
        {
            db.LinesOfBusiness.Add(new LineOfBusiness
            {
                Id = Guid.Parse("00000000-0000-0000-0000-000000000201"),
                LOB_Name = "Retail Lending",
                LOB_Description = "Retail Lending business line",
                IsActive = true,
                CreatedAt = seedDate,
                UpdatedAt = seedDate
            });
        }
    ```
    _Requirements: 1.2, 2.1, 10.3, 13.3._

  - [ ]* 8.2 **CREATE `Finnova.Tests/Integration/AgingBucketParameter/AgingBucketParameterApiTests.cs`**

    ```csharp
    using System.Net;
    using System.Net.Http.Headers;
    using System.Net.Http.Json;
    using System.IdentityModel.Tokens.Jwt;
    using System.Security.Claims;
    using System.Text;
using System.Text.Json;
    using Microsoft.IdentityModel.Tokens;
    using Finnova.Models.Contracts.AgingBucketParameters;
    using Finnova.Models.Domain.Enums;
    using Xunit;

    namespace Finnova.Tests.Integration.AgingBucketParameter;

    public sealed class AgingBucketParameterApiTests : IClassFixture<Finnova.Tests.Integration.SystemAdminAppFactory>
    {
        private readonly HttpClient _client;
        private static readonly Guid LobId = Guid.Parse("00000000-0000-0000-0000-000000000201");

        public AgingBucketParameterApiTests(Finnova.Tests.Integration.SystemAdminAppFactory factory)
        {
            _client = factory.CreateClient();
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token("SystemAdmin"));
        }

        private static string Token(string role)
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("dev-only-signing-key-change-me-min-32-bytes-long-0123456789"));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var token = new JwtSecurityToken("Finnova", "FinnovaClients", new[] { new Claim(ClaimTypes.Role, role) }, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10), credentials);
            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private static AgingBucketParameterRequest ValidRequest(Guid categoryId) => new(
            LobId, true,
            new[] { categoryId },
            new[] { new AgingBucketDaySlabRequest(0, 999, "All overdue days", 100m) },
            Enum.GetValues<AgingBucketValueSeverity>().Select(x => new AgingBucketValueSlabRequest(x, 0, 1000, x.ToString())).ToList());

        private async Task<Guid> CategoryId()
        {
            var values = await _client.GetFromJsonAsync<JsonElement>("api/lookup/dropdown?module=SystemAdmin&type=AGING_BUCKET_CLASSIFICATION");
            return values.EnumerateArray().Single(x => x.GetProperty("code").GetString() == "Dlinq").GetProperty("id").GetGuid();
        }

        [Fact]
        public async Task Missing_token_returns_401()
        {
            using var client = new HttpClient { BaseAddress = _client.BaseAddress };
            var response = await client.GetAsync("api/aging-bucket-parameter");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Non_admin_returns_403()
        {
            using var client = new HttpClient { BaseAddress = _client.BaseAddress };
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token("User"));
            var response = await client.GetAsync("api/aging-bucket-parameter");
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Create_then_get_returns_complete_configuration()
        {
            var create = await _client.PostAsJsonAsync("api/aging-bucket-parameter", ValidRequest(await CategoryId()));
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            var response = await create.Content.ReadFromJsonAsync<AgingBucketParameterResponse>();
            Assert.NotNull(response);
            Assert.Equal("Retail Lending", response!.LineOfBusinessName);
            Assert.Single(response.DaySlabs);
            Assert.Equal(4, response.ValueSlabs.Count);

            var get = await _client.GetAsync($"api/aging-bucket-parameter/{response.Id}");
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        }

        [Fact]
        public async Task Invalid_overlap_returns_400_and_exact_message()
        {
            var request = ValidRequest(await CategoryId()) with
            {
                DaySlabs = new[]
                {
                    new AgingBucketDaySlabRequest(0, 30, "First", 50m),
                    new AgingBucketDaySlabRequest(25, 999, "Second", 50m)
                }
            };
            var response = await _client.PostAsJsonAsync("api/aging-bucket-parameter", request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("Day range overlaps with existing slab (0-30)", await response.Content.ReadAsStringAsync());
        }
    }
    ```
    _Requirements: 9.1, 9.2, 10.1, 10.2, 13.3._

- [ ] 9. Add frontend models and service abstraction
  - [ ] 9.1 **CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\models\agingBucketParameter.model.ts`**

    ```typescript
    export type AgingBucketValueSeverity = 'Low' | 'Medium' | 'High' | 'VeryHigh';

    export interface AgingBucketCategory {
      lookupValueId: string;
      code: string;
      label: string;
    }

    export interface AgingBucketDaySlab {
      id?: string;
      sequence: number;
      fromDay: number;
      toDay: number;
      description: string;
      creditWeightage: number;
    }

    export interface AgingBucketValueSlab {
      id?: string;
      sequence: number;
      severity: AgingBucketValueSeverity;
      fromValue: number;
      toValue: number;
      description: string;
    }

    export interface AgingBucketParameter {
      id: string;
      lineOfBusinessId: string;
      lineOfBusinessName: string;
      isActive: boolean;
      categories: AgingBucketCategory[];
      daySlabs: AgingBucketDaySlab[];
      valueSlabs: AgingBucketValueSlab[];
      createdAt: string;
      updatedAt: string;
    }

    export interface AgingBucketParameterFormData {
      lineOfBusinessId: string;
      isActive: boolean;
      categoryLookupValueIds: string[];
      daySlabs: AgingBucketDaySlab[];
      valueSlabs: AgingBucketValueSlab[];
    }

    export interface AgingBucketParameterSummary {
      id: string;
      lineOfBusinessId: string;
      lineOfBusinessName: string;
      isActive: boolean;
      categoryCount: number;
      daySlabCount: number;
      valueSlabCount: number;
      updatedAt: string;
    }

    export interface AgingBucketParameterQuery {
      lineOfBusinessId?: string;
      isActive?: boolean;
      page?: number;
      pageSize?: number;
    }
    ```

  - [ ] 9.2 **MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\models\index.ts`**

    Find the existing final model export:

    ```typescript
    export * from './receipt.model';
    ```

    Insert immediately after it:

    ```typescript
    export * from './agingBucketParameter.model';
    ```

  - [ ] 9.3 **CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\interfaces\agingBucketParameter.interface.ts`**

    ```typescript
    import type {
      AgingBucketParameter,
      AgingBucketParameterFormData,
      AgingBucketParameterQuery,
      AgingBucketParameterSummary,
      PaginatedResponse,
    } from '../../models';

    export interface IAgingBucketParameterService {
      getPaged(params: AgingBucketParameterQuery): Promise<PaginatedResponse<AgingBucketParameterSummary>>;
      getById(id: string): Promise<AgingBucketParameter>;
      getActive(lineOfBusinessId: string): Promise<AgingBucketParameter | null>;
      create(data: AgingBucketParameterFormData): Promise<AgingBucketParameter>;
      update(id: string, data: AgingBucketParameterFormData): Promise<AgingBucketParameter>;
    }
    ```

  - [ ] 9.4 **MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\services\interfaces\index.ts`**

    Find:

    ```typescript
    export type { ILookupService, LookupQueryParams } from './lookup.interface';
    ```

    Insert immediately after it:

    ```typescript
    export type { IAgingBucketParameterService } from './agingBucketParameter.interface';
    ```

  - [ ] 9.5 **CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\real\agingBucketParameter.real.ts`**

    ```typescript
    import api from '../api';
    import type { IAgingBucketParameterService } from '../interfaces';
    import type {
      AgingBucketParameter,
      AgingBucketParameterFormData,
      AgingBucketParameterQuery,
      AgingBucketParameterSummary,
      PaginatedResponse,
    } from '../../models';

    const basePath = '/aging-bucket-parameter';
    const timeout = 10000;

    function toParameter(value: AgingBucketParameter): AgingBucketParameter { return value; }

    export const agingBucketParameterRealService: IAgingBucketParameterService = {
      async getPaged(params: AgingBucketParameterQuery): Promise<PaginatedResponse<AgingBucketParameterSummary>> {
        const response = await api.get<PaginatedResponse<AgingBucketParameterSummary>>(basePath, { params, timeout });
        return response.data;
      },
      async getById(id: string): Promise<AgingBucketParameter> {
        const response = await api.get<AgingBucketParameter>(`${basePath}/${id}`, { timeout });
        return toParameter(response.data);
      },
      async getActive(lineOfBusinessId: string): Promise<AgingBucketParameter | null> {
        const response = await api.get<AgingBucketParameter | null>(`${basePath}/active`, { params: { lineOfBusinessId }, timeout });
        return response.data;
      },
      async create(data: AgingBucketParameterFormData): Promise<AgingBucketParameter> {
        const response = await api.post<AgingBucketParameter>(basePath, data, { timeout });
        return toParameter(response.data);
      },
      async update(id: string, data: AgingBucketParameterFormData): Promise<AgingBucketParameter> {
        const response = await api.put<AgingBucketParameter>(`${basePath}/${id}`, data, { timeout });
        return toParameter(response.data);
      },
    };
    ```
    _Requirements: 10.6, 12.4, 12.5, 12.6, 12.7._

  - [ ] 9.6 **CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\mock\agingBucketParameter.mock.ts`**

    ```typescript
    import type { IAgingBucketParameterService } from '../interfaces';
    import type { AgingBucketParameter, AgingBucketParameterFormData, AgingBucketParameterQuery, AgingBucketParameterSummary, PaginatedResponse } from '../../models';

    const lobId = '00000000-0000-0000-0000-000000000201';
    const categoryId = '00000000-0000-0000-0001-000000000201';
    const now = '2024-01-01T00:00:00.000Z';
    let saved: AgingBucketParameter | null = null;

    const error = (status: number, message: string) => {
      const value = new Error(message) as Error & { response: { status: number; data: { code: string; message: string } } };
      value.response = { status, data: { code: status === 409 ? 'ERR-ABP-409' : 'ERR-ABP-400', message } };
      return value;
    };

    function clone<T>(value: T): T { return JSON.parse(JSON.stringify(value)) as T; }

    function createValue(data: AgingBucketParameterFormData): AgingBucketParameter {
      return {
        id: '00000000-0000-0000-0000-000000000501',
        lineOfBusinessId: data.lineOfBusinessId,
        lineOfBusinessName: 'Retail Lending',
        isActive: data.isActive,
        categories: data.categoryLookupValueIds.map((id, index) => ({ lookupValueId: id, code: index === 0 ? 'Dlinq' : 'Oth', label: index === 0 ? 'Delinquent' : 'Others' })),
        daySlabs: data.daySlabs,
        valueSlabs: data.valueSlabs,
        createdAt: now,
        updatedAt: now,
      };
    }

    export const agingBucketParameterMockService: IAgingBucketParameterService = {
      async getPaged(params: AgingBucketParameterQuery): Promise<PaginatedResponse<AgingBucketParameterSummary>> {
        const items = saved && (!params.lineOfBusinessId || saved.lineOfBusinessId === params.lineOfBusinessId)
          ? [{ id: saved.id, lineOfBusinessId: saved.lineOfBusinessId, lineOfBusinessName: saved.lineOfBusinessName, isActive: saved.isActive, categoryCount: saved.categories.length, daySlabCount: saved.daySlabs.length, valueSlabCount: saved.valueSlabs.length, updatedAt: saved.updatedAt }]
          : [];
        return { data: items, total: items.length, page: 1, pageSize: 20, totalPages: 1 };
      },
      async getById(id: string) {
        if (!saved || saved.id !== id) throw error(404, `Aging Bucket Parameter '${id}' was not found.`);
        return clone(saved);
      },
      async getActive(lineOfBusinessId: string) {
        return saved && saved.lineOfBusinessId === lineOfBusinessId && saved.isActive ? clone(saved) : null;
      },
      async create(data: AgingBucketParameterFormData) {
        if (saved && saved.lineOfBusinessId === data.lineOfBusinessId) throw error(409, 'An Aging Bucket Parameter already exists for this Line of Business.');
        saved = createValue(data);
        return clone(saved);
      },
      async update(id: string, data: AgingBucketParameterFormData) {
        if (!saved || saved.id !== id) throw error(404, `Aging Bucket Parameter '${id}' was not found.`);
        saved = { ...createValue(data), id, createdAt: saved.createdAt, updatedAt: new Date().toISOString() };
        return clone(saved);
      },
    };

    export const AGING_BUCKET_MOCK_IDS = { lobId, categoryId };
    ```

  - [ ] 9.7 **CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\agingBucketParameter.service.ts`**

    ```typescript
    import type { IAgingBucketParameterService } from './interfaces';
    import { agingBucketParameterMockService } from './mock/agingBucketParameter.mock';
    import { agingBucketParameterRealService } from './real/agingBucketParameter.real';

    const useMock = import.meta.env.VITE_USE_MOCK_API === 'true';
    export const agingBucketParameterService: IAgingBucketParameterService = useMock
      ? agingBucketParameterMockService
      : agingBucketParameterRealService;
    ```

  - [ ] 9.8 **MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\services\index.ts`**

    Find the existing lookup export:

    ```typescript
    export { lookupService } from './lookup.service';
    ```

    Insert immediately after it:

    ```typescript
    export { agingBucketParameterService } from './agingBucketParameter.service';
    ```

- [ ] 10. Create the MUI page and wire routing/navigation
  - [ ] 10.1 **CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\AgingBucketParameterMaster.tsx`**

    ```tsx
    import { useCallback, useEffect, useMemo, useState } from 'react';
    import { useNavigate } from 'react-router-dom';
    import { Alert, Box, Button, Card, CardContent, Checkbox, CircularProgress, FormControlLabel, MenuItem, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography } from '@mui/material';
    import SaveIcon from '@mui/icons-material/Save';
    import ClearIcon from '@mui/icons-material/Clear';
    import CancelIcon from '@mui/icons-material/Cancel';
    import TuneIcon from '@mui/icons-material/Tune';
    import type { AgingBucketDaySlab, AgingBucketParameterFormData, AgingBucketValueSlab, AgingBucketValueSeverity, LineOfBusinessRef, LookupDropdownItem } from '../models';
    import { agingBucketParameterService, lobProgramService, lookupService } from '../services';

    const severities: AgingBucketValueSeverity[] = ['Low', 'Medium', 'High', 'VeryHigh'];
    const screenshotCategories = ['Cheque Bounce', 'Dlinq', 'Legal', 'Oth', 'Repos', 'Wrtoff'];
    const defaults = (): AgingBucketParameterFormData => ({
      lineOfBusinessId: '', isActive: true, categoryLookupValueIds: [],
      daySlabs: [{ sequence: 0, fromDay: 0, toDay: 999, description: 'All overdue days', creditWeightage: 100 }],
      valueSlabs: severities.map((severity, sequence) => ({ sequence, severity, fromValue: 0, toValue: 1000, description: severity })),
    });

    type FieldErrors = Record<string, string>;
    const categoryLabels: Record<string, string> = { Dlinq: 'Delinquent', Legal: 'Legal', Repos: 'Repossession', Wrtoff: 'Write off', Oth: 'Others' };

    export default function AgingBucketParameterMaster() {
      const navigate = useNavigate();
      const [form, setForm] = useState<AgingBucketParameterFormData>(defaults);
      const [recordId, setRecordId] = useState<string | null>(null);
      const [lobs, setLobs] = useState<LineOfBusinessRef[]>([]);
      const [categories, setCategories] = useState<LookupDropdownItem[]>([]);
      const [errors, setErrors] = useState<FieldErrors>({});
      const [loadingReferences, setLoadingReferences] = useState(true);
      const [loadingRecord, setLoadingRecord] = useState(false);
      const [saving, setSaving] = useState(false);
      const [message, setMessage] = useState<string | null>(null);

      useEffect(() => {
        let mounted = true;
        Promise.all([
          lobProgramService.getLinesOfBusiness(),
          lookupService.getDropdown('SystemAdmin', 'AGING_BUCKET_CLASSIFICATION'),
        ]).then(([lobItems, categoryItems]) => {
          if (!mounted) return;
          setLobs(lobItems);
          setCategories(categoryItems.filter((item) => ['Dlinq', 'Legal', 'Repos', 'Wrtoff', 'Oth'].includes(item.code)));
        }).catch(() => {
          if (mounted) setMessage('Canonical Line of Business or classification references could not be loaded.');
        }).finally(() => { if (mounted) setLoadingReferences(false); });
        return () => { mounted = false; };
      }, []);

      const selectedCategoryCodes = useMemo(() => new Set(form.categoryLookupValueIds.map((id) => categories.find((x) => x.id === id)?.code).filter(Boolean)), [form.categoryLookupValueIds, categories]);

      const loadActive = useCallback(async (lineOfBusinessId: string) => {
        setLoadingRecord(true); setMessage(null); setErrors({});
        try {
          const value = await agingBucketParameterService.getActive(lineOfBusinessId);
          if (!value) { setRecordId(null); setForm((previous) => ({ ...defaults(), lineOfBusinessId, isActive: previous.isActive })); return; }
          setRecordId(value.id);
          setForm({ lineOfBusinessId: value.lineOfBusinessId, isActive: value.isActive, categoryLookupValueIds: value.categories.map((x) => x.lookupValueId), daySlabs: value.daySlabs, valueSlabs: value.valueSlabs });
        } catch { setMessage('The Aging Bucket Parameter could not be loaded.'); }
        finally { setLoadingRecord(false); }
      }, []);

      const validate = (): FieldErrors => {
        const next: FieldErrors = {};
        if (!form.lineOfBusinessId) next.lineOfBusinessId = 'Line of Business is required.';
        if (form.categoryLookupValueIds.length === 0) next.categories = 'Select at least one classification category.';
        if (form.daySlabs.length === 0) next.daySlabs = 'At least one Days slab is required.';
        const ordered = [...form.daySlabs].sort((a, b) => a.fromDay - b.fromDay);
        ordered.forEach((row, index) => {
          if (!Number.isInteger(row.fromDay) || row.fromDay < 0 || row.fromDay > 999) next[`day-${index}`] = 'Days must be integers from 0 through 999.';
          if (!Number.isInteger(row.toDay) || row.toDay < 0 || row.toDay > 999 || row.fromDay > row.toDay) next[`day-${index}`] = 'Enter a valid inclusive Days range.';
          if (!row.description.trim()) next[`day-description-${index}`] = 'Description is required.';
          if (row.creditWeightage < 0 || row.creditWeightage > 100 || Math.round(row.creditWeightage * 100) !== row.creditWeightage * 100) next[`day-weight-${index}`] = 'Credit Weightage must be 0 to 100 with two decimals.';
          if (index > 0 && row.fromDay !== ordered[index - 1].toDay + 1) next[`day-${index}`] = row.fromDay <= ordered[index - 1].toDay ? `Day range overlaps with existing slab (${ordered[index - 1].fromDay}-${ordered[index - 1].toDay})` : `Day range has a gap after ${ordered[index - 1].toDay}.`;
        });
        if (form.isActive && (ordered[0]?.fromDay !== 0 || ordered[ordered.length - 1]?.toDay !== 999)) next.dayCoverage = 'Active Days slabs must cover every day from 0 through 999.';
        if (form.valueSlabs.length !== 4) next.valueSlabs = 'Only four Value severity rows are permitted.';
        severities.forEach((severity) => {
          const row = form.valueSlabs.find((x) => x.severity === severity);
          if (!row) next[`value-${severity}`] = `${severity} severity is required.`;
          else if (!Number.isInteger(row.fromValue) || !Number.isInteger(row.toValue) || row.fromValue < 0 || row.toValue < row.fromValue) next[`value-${severity}`] = 'Value thresholds must be non-negative integers with From less than or equal to To.';
          else if (!row.description.trim()) next[`value-description-${severity}`] = 'Description is required.';
        });
        return next;
      };

      const updateDay = (index: number, patch: Partial<AgingBucketDaySlab>) => setForm((previous) => ({ ...previous, daySlabs: previous.daySlabs.map((row, i) => i === index ? { ...row, ...patch } : row) }));
      const updateValue = (severity: AgingBucketValueSeverity, patch: Partial<AgingBucketValueSlab>) => setForm((previous) => ({ ...previous, valueSlabs: previous.valueSlabs.map((row) => row.severity === severity ? { ...row, ...patch } : row) }));

      const save = async () => {
        const next = validate(); setErrors(next); setMessage(null); if (Object.keys(next).length > 0) return;
        setSaving(true);
        try {
          const saved = recordId ? await agingBucketParameterService.update(recordId, form) : await agingBucketParameterService.create(form);
          setRecordId(saved.id);
          setForm({ lineOfBusinessId: saved.lineOfBusinessId, isActive: saved.isActive, categoryLookupValueIds: saved.categories.map((x) => x.lookupValueId), daySlabs: saved.daySlabs, valueSlabs: saved.valueSlabs });
          setMessage('Aging Bucket Parameter saved successfully.');
        } catch (error) {
          const value = error as { response?: { data?: { message?: string; detail?: string } }; code?: string };
          setMessage(value.response?.data?.message ?? value.response?.data?.detail ?? (value.code === 'ECONNABORTED' ? 'The request timed out. Please retry.' : 'The Aging Bucket Parameter could not be saved.'));
        } finally { setSaving(false); }
      };

      const clear = () => { setRecordId(null); setForm(defaults()); setErrors({}); setMessage(null); };
      const cancel = () => navigate('/dashboard');
      const toggleCategory = (item: LookupDropdownItem) => setForm((previous) => ({ ...previous, categoryLookupValueIds: previous.categoryLookupValueIds.includes(item.id) ? previous.categoryLookupValueIds.filter((id) => id !== item.id) : [...previous.categoryLookupValueIds, item.id] }));

      return <Box>
        <Stack direction="row" spacing={1.5} alignItems="center" sx={{ mb: 3 }}><TuneIcon color="primary" fontSize="large" /><Box><Typography variant="h5" fontWeight={700}>Aging Bucket Parameter</Typography><Typography variant="body2" color="text.secondary">Maintain English India-market delinquency classification slabs</Typography></Box></Stack>
        {message && <Alert severity={message.includes('successfully') ? 'success' : 'error'} sx={{ mb: 2 }}>{message}</Alert>}
        <Card sx={{ mb: 2 }}><CardContent><Stack spacing={2}>
          {loadingReferences ? <CircularProgress size={24} /> : <TextField select required label="Line of Business" value={form.lineOfBusinessId} error={!!errors.lineOfBusinessId} helperText={errors.lineOfBusinessId} onChange={(event) => { setForm((previous) => ({ ...previous, lineOfBusinessId: event.target.value })); void loadActive(event.target.value); }}>
            {lobs.map((lob) => <MenuItem key={lob.id} value={lob.id}>{lob.lobName}</MenuItem>)}
          </TextField>}
          <FormControlLabel control={<Checkbox checked={form.isActive} onChange={(event) => setForm((previous) => ({ ...previous, isActive: event.target.checked }))} />} label="Active" />
          <Typography variant="subtitle1" fontWeight={700}>Classification Categories</Typography>
          <Stack direction="row" flexWrap="wrap">{screenshotCategories.map((code) => { const item = categories.find((x) => x.code === code); return <FormControlLabel key={code} control={<Checkbox checked={item ? selectedCategoryCodes.has(code) : false} disabled={!item || code === 'Cheque Bounce'} onChange={() => item && toggleCategory(item)} />} label={code === 'Cheque Bounce' ? code : categoryLabels[code] ?? code} />; })}</Stack>
          {!!errors.categories && <Typography color="error" variant="caption">{errors.categories}</Typography>}
        </Stack></CardContent></Card>
        <Card sx={{ mb: 2 }}><CardContent><Typography variant="subtitle1" fontWeight={700} sx={{ mb: 1 }}>Days Slabs</Typography>{loadingRecord ? <CircularProgress size={24} /> : <Table size="small"><TableHead><TableRow><TableCell>From</TableCell><TableCell>To</TableCell><TableCell>Description</TableCell><TableCell>Credit Weightage</TableCell></TableRow></TableHead><TableBody>{form.daySlabs.map((row, index) => <TableRow key={row.id ?? index}><TableCell><TextField type="number" size="small" value={row.fromDay} onChange={(event) => updateDay(index, { fromDay: Number(event.target.value) })} error={!!errors[`day-${index}`]} /></TableCell><TableCell><TextField type="number" size="small" value={row.toDay} onChange={(event) => updateDay(index, { toDay: Number(event.target.value) })} error={!!errors[`day-${index}`]} /></TableCell><TableCell><TextField size="small" value={row.description} onChange={(event) => updateDay(index, { description: event.target.value })} error={!!errors[`day-description-${index}`]} /></TableCell><TableCell><TextField type="number" size="small" value={row.creditWeightage} onChange={(event) => updateDay(index, { creditWeightage: Number(event.target.value) })} error={!!errors[`day-weight-${index}`]} /></TableCell></TableRow>)}</TableBody></Table>}{errors.dayCoverage && <Typography color="error" variant="caption">{errors.dayCoverage}</Typography>}</CardContent></Card>
        <Card sx={{ mb: 2 }}><CardContent><Typography variant="subtitle1" fontWeight={700} sx={{ mb: 1 }}>Value Ranges</Typography><Table size="small"><TableHead><TableRow><TableCell>Severity</TableCell><TableCell>From</TableCell><TableCell>To</TableCell><TableCell>Description</TableCell></TableRow></TableHead><TableBody>{severities.map((severity) => { const row = form.valueSlabs.find((x) => x.severity === severity); return <TableRow key={severity}><TableCell>{severity}</TableCell><TableCell><TextField type="number" size="small" value={row?.fromValue ?? ''} onChange={(event) => updateValue(severity, { fromValue: Number(event.target.value) })} error={!!errors[`value-${severity}`]} /></TableCell><TableCell><TextField type="number" size="small" value={row?.toValue ?? ''} onChange={(event) => updateValue(severity, { toValue: Number(event.target.value) })} error={!!errors[`value-${severity}`]} /></TableCell><TableCell><TextField size="small" value={row?.description ?? ''} onChange={(event) => updateValue(severity, { description: event.target.value })} error={!!errors[`value-description-${severity}`]} /></TableCell></TableRow>; })}</TableBody></Table>{errors.valueSlabs && <Typography color="error" variant="caption">{errors.valueSlabs}</Typography>}</CardContent></Card>
        <Stack direction="row" spacing={2} justifyContent="flex-end"><Button startIcon={<CancelIcon />} onClick={cancel} disabled={saving}>Cancel</Button><Button startIcon={<ClearIcon />} onClick={clear} disabled={saving}>Clear</Button><Button variant="contained" startIcon={<SaveIcon />} onClick={() => void save()} disabled={saving || loadingReferences || loadingRecord}>{saving ? 'Saving...' : 'Save'}</Button></Stack>
      </Box>;
    }
    ```
    _Requirements: 11.1, 11.3, 11.4, 11.5, 11.6, 11.7, 11.8, 11.9, 11.10, 12.1, 12.2, 12.3, 12.4, 12.6, 12.7, 12.8, 12.9, 12.10._

  - [ ] 10.2 **MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\App.tsx`**

    Find the existing import:

    ```typescript
    import LookupForm from './pages/LookupForm';
    ```

    Insert immediately after it:

    ```typescript
    import AgingBucketParameterMaster from './pages/AgingBucketParameterMaster';
    ```

    Find the existing route:

    ```tsx
                  <Route path="/lookups/edit/:id" element={<LookupForm />} />
    ```

    Insert immediately after it:

    ```tsx
                  <Route path="/aging-bucket-parameters" element={<AgingBucketParameterMaster />} />
    ```
    _Requirements: 11.1, 11.11._

  - [ ] 10.3 **MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\components\Layout.tsx`**

    Find the existing Administration item:

    ```tsx
      { text: 'Lookup Master', icon: <ListAltIcon />, path: '/lookups' },
    ```

    Insert immediately after it:

    ```tsx
      { text: 'Aging Bucket Parameter', icon: <TuneIcon />, path: '/aging-bucket-parameters' },
    ```
    `TuneIcon` is already imported in this file. Do not add a new navigation framework or permission system.
    _Requirements: 11.11._

- [ ] 11. Add frontend Vitest and React Testing Library coverage
  - [ ]* 11.1 **CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\agingBucketParameter.service.test.ts`**

    ```typescript
    import { describe, expect, it, vi } from 'vitest';
    import type { AgingBucketParameterFormData } from '../models';

    const getMock = vi.fn();
    const postMock = vi.fn();
    const putMock = vi.fn();
    vi.mock('./api', () => ({ default: { get: getMock, post: postMock, put: putMock } }));

    const form: AgingBucketParameterFormData = {
      lineOfBusinessId: 'lob-1', isActive: true, categoryLookupValueIds: ['cat-1'],
      daySlabs: [{ sequence: 0, fromDay: 0, toDay: 999, description: 'All overdue days', creditWeightage: 100 }],
      valueSlabs: [
        { sequence: 0, severity: 'Low', fromValue: 0, toValue: 1000, description: 'Low' },
        { sequence: 1, severity: 'Medium', fromValue: 0, toValue: 1000, description: 'Medium' },
        { sequence: 2, severity: 'High', fromValue: 0, toValue: 1000, description: 'High' },
        { sequence: 3, severity: 'VeryHigh', fromValue: 0, toValue: 1000, description: 'Very High' },
      ],
    };

    describe('aging bucket real service contract', () => {
      it('uses the shared axios instance and ten-second timeout', async () => {
        getMock.mockResolvedValue({ data: null });
        const { agingBucketParameterRealService } = await import('./real/agingBucketParameter.real');
        await agingBucketParameterRealService.getActive('lob-1');
        expect(getMock).toHaveBeenCalledWith('/aging-bucket-parameter/active', { params: { lineOfBusinessId: 'lob-1' }, timeout: 10000 });
      });

      it('sends the complete create payload without creating an axios client', async () => {
        postMock.mockResolvedValue({ data: { id: 'p-1', ...form } });
        const { agingBucketParameterRealService } = await import('./real/agingBucketParameter.real');
        await agingBucketParameterRealService.create(form);
        expect(postMock).toHaveBeenCalledWith('/aging-bucket-parameter', form, { timeout: 10000 });
      });

      it('uses the detail route for updates', async () => {
        putMock.mockResolvedValue({ data: { id: 'p-1', ...form } });
        const { agingBucketParameterRealService } = await import('./real/agingBucketParameter.real');
        await agingBucketParameterRealService.update('p-1', form);
        expect(putMock).toHaveBeenCalledWith('/aging-bucket-parameter/p-1', form, { timeout: 10000 });
      });
    });
    ```
    _Requirements: 10.6, 12.4, 12.7, 13.4._

  - [ ]* 11.2 **CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\AgingBucketParameterMaster.test.tsx`**

    ```tsx
    import { describe, expect, it, vi, beforeEach } from 'vitest';
    import { render, screen, waitFor } from '@testing-library/react';
    import userEvent from '@testing-library/user-event';
    import { MemoryRouter } from 'react-router-dom';
    import AgingBucketParameterMaster from './AgingBucketParameterMaster';

    const getActive = vi.fn();
    const create = vi.fn();
    const update = vi.fn();
    const getLinesOfBusiness = vi.fn();
    const getDropdown = vi.fn();

    vi.mock('../services', () => ({
      agingBucketParameterService: { getActive, getPaged: vi.fn(), getById: vi.fn(), create, update },
      lobProgramService: { getLinesOfBusiness },
      lookupService: { getDropdown },
    }));

    const lobs = [{ id: 'lob-1', lobName: 'Retail Lending', lobDescription: 'Retail Lending business line' }];
    const categories = [
      { id: 'cat-1', code: 'Dlinq', label: 'Delinquent' },
      { id: 'cat-2', code: 'Legal', label: 'Legal Action / Court Cases' },
      { id: 'cat-3', code: 'Repos', label: 'Repossession' },
      { id: 'cat-4', code: 'Wrtoff', label: 'Written Off' },
      { id: 'cat-5', code: 'Oth', label: 'Others' },
    ];

    beforeEach(() => {
      getLinesOfBusiness.mockResolvedValue(lobs);
      getDropdown.mockResolvedValue(categories);
      getActive.mockResolvedValue(null);
      create.mockReset();
      update.mockReset();
    });

    function renderPage() { return render(<MemoryRouter><AgingBucketParameterMaster /></MemoryRouter>); }

    describe('AgingBucketParameterMaster', () => {
      it('loads canonical references and renders English screenshot controls', async () => {
        renderPage();
        expect(await screen.findByLabelText('Line of Business')).toBeInTheDocument();
        expect(screen.getByText('Classification Categories')).toBeInTheDocument();
        expect(screen.getByText('Days Slabs')).toBeInTheDocument();
        expect(screen.getByText('Value Ranges')).toBeInTheDocument();
        expect(screen.getByLabelText('Cheque Bounce')).toBeDisabled();
      });

      it('loads the active configuration when a canonical LOB is selected', async () => {
        const user = userEvent.setup();
        renderPage();
        const select = await screen.findByRole('combobox', { name: 'Line of Business' });
        await user.click(select);
        await user.click(await screen.findByRole('option', { name: 'Retail Lending' }));
        await waitFor(() => expect(getActive).toHaveBeenCalledWith('lob-1'));
      });

      it('blocks save when no category is selected and preserves the form', async () => {
        const user = userEvent.setup();
        renderPage();
        await user.click(await screen.findByRole('button', { name: 'Save' }));
        expect(await screen.findByText('Select at least one classification category.')).toBeInTheDocument();
        expect(create).not.toHaveBeenCalled();
      });

      it('preserves row values after a conflict response', async () => {
        const user = userEvent.setup();
        create.mockRejectedValue({ response: { data: { message: 'An Aging Bucket Parameter already exists for this Line of Business.' } } });
        renderPage();
        const lob = await screen.findByRole('combobox', { name: 'Line of Business' });
        await user.click(lob);
        await user.click(await screen.findByRole('option', { name: 'Retail Lending' }));
        await user.click(screen.getByLabelText('Delinquent'));
        await user.click(screen.getByRole('button', { name: 'Save' }));
        await waitFor(() => expect(create).toHaveBeenCalledTimes(1));
        expect(await screen.findByText('An Aging Bucket Parameter already exists for this Line of Business.')).toBeInTheDocument();
        expect(screen.getByDisplayValue('All overdue days')).toBeInTheDocument();
      });

      it('Clear restores create defaults without calling the service', async () => {
        const user = userEvent.setup();
        renderPage();
        await user.click(await screen.findByRole('button', { name: 'Clear' }));
        expect(create).not.toHaveBeenCalled();
        expect(screen.getByDisplayValue('All overdue days')).toBeInTheDocument();
      });
    });
    ```
    _Requirements: 11.2, 11.3, 11.4, 11.5, 11.6, 11.9, 12.1, 12.2, 12.4, 12.6, 13.4, 13.5._

## Notes

- Tasks marked with `*` are optional test tasks and may be skipped only if the implementation owner explicitly accepts reduced automated coverage. The requirements and product standards recommend executing every test task.
- Every mutation is a complete replacement of categories and slabs inside one EF transaction. Generic per-entity repositories must not be used for this aggregate save.
- The backend accepts IDs only for Line of Business and classification references. It resolves English labels from the existing canonical tables.
- `CreditWeightage` is stored as SQL Server `decimal(5,2)`. Value thresholds are stored as SQL Server `bigint` and are never converted through floating-point arithmetic.
- All values and fixtures are English-only and India-specific. No Arabic, non-English, bilingual, or RTL fixture is permitted.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "1.2", "1.3", "1.4", "1.5", "1.6"] },
    { "id": 1, "tasks": ["2.1", "2.2", "2.3", "2.4", "2.5", "2.6"] },
    { "id": 2, "tasks": ["2.7", "3.1", "3.2"] },
    { "id": 3, "tasks": ["3.3", "3.4", "2.8"] },
    { "id": 4, "tasks": ["2.9"] },
    { "id": 5, "tasks": ["4.1", "4.2", "4.3"] },
    { "id": 6, "tasks": ["5.1", "5.2", "5.3", "5.4", "5.5", "5.6", "5.7", "5.8", "5.9", "5.10", "5.11", "5.12", "5.13", "5.14"] },
    { "id": 7, "tasks": ["6.1", "6.2", "6.3", "6.4"] },
    { "id": 8, "tasks": ["7.1", "7.2", "7.3"] },
    { "id": 9, "tasks": ["8.1", "8.2"] },
    { "id": 10, "tasks": ["9.1", "9.2", "9.3", "9.4", "9.5", "9.6", "9.7", "9.8"] },
    { "id": 11, "tasks": ["10.1", "10.2", "10.3"] },
    { "id": 12, "tasks": ["11.1", "11.2"] }
  ]
}
```

## User verification commands

Run these commands only after all implementation tasks are applied. They are instructions for the implementation owner; they were not executed while creating this document.

```powershell
# Backend migration review and application
dotnet ef migrations add AddAgingBucketParameterMaster --project Finnova.Repository --startup-project Finnova.SystemAdminService
dotnet ef database update --project Finnova.Repository --startup-project Finnova.SystemAdminService

# Backend verification
dotnet build Finnova.Backend.slnx
dotnet test Finnova.Tests/Finnova.Tests.csproj --no-build

# Frontend verification
npm test -- --run
npm run build
```
