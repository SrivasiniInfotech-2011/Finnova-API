# Implementation Tasks: Debt Collector Master

Apply these tasks in order. This file is the implementation handoff for the approved specification. It contains the feature code shape and exact insertion snippets; it is not executed during specification authoring. Resolve the numbered assumptions in `requirements.md` before creating the migration. Every request must use the contracts and routes in `design.md`.

Do not add company code, audit fields, product/bucket/category fields, bilingual values, RTL behavior, Redux, RxJS, or a feature-specific HTTP client unless the corresponding assumption is confirmed and the design and requirements are updated first.

## 1. Backend domain entities, enums, scope, and period types

### 1.1 CREATE `Finnova.Models/Domain/Enums/DebtCollectorType.cs`

```csharp
namespace Finnova.Models.Domain.Enums;

public enum DebtCollectorType
{
    Employee = 1,
    ThirdParty = 2,
}
```

Requirements: REQ-DC-201, REQ-DC-202.

### 1.2 CREATE `Finnova.Models/Domain/Enums/DebtCollectorPeriodGranularity.cs`

```csharp
namespace Finnova.Models.Domain.Enums;

public enum DebtCollectorPeriodGranularity
{
    Month = 1,
    Quarter = 2,
    FinancialYear = 3,
}
```

Requirements: REQ-DC-206, REQ-DC-304, REQ-DC-306.

### 1.3 CREATE `Finnova.Models/Domain/Entities/DebtCollector.cs`

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

public sealed class DebtCollector
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string CompanyCode { get; set; } = string.Empty;
    public DebtCollectorType CollectorType { get; set; }
    public string CollectorCode { get; set; } = string.Empty;
    public string NormalizedCollectorCode { get; set; } = string.Empty;
    public string? ThirdPartyNameAddress { get; set; }
    public Guid? EmployeeReferenceId { get; set; }
    public Guid? NextLevelEmployeeId { get; set; }
    public Guid? SuperLevelEmployeeId { get; set; }
    public Guid? ScopeLineOfBusinessId { get; set; }
    public Guid? ScopeBranchId { get; set; }
    public bool IsDeleted { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public string? ModifiedBy { get; set; }
    public DateTimeOffset TransactionDate { get; set; }
    public string? DeletedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    public ICollection<DebtCollectorDetail> Details { get; set; } = new List<DebtCollectorDetail>();
}
```

### 1.4 CREATE `Finnova.Models/Domain/Entities/DebtCollectorDetail.cs`

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

public sealed class DebtCollectorDetail
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DebtCollectorId { get; set; }
    public Guid? LineOfBusinessId { get; set; }
    public string Period { get; set; } = string.Empty;
    public DebtCollectorPeriodGranularity PeriodGranularity { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal TargetAmount { get; set; }
    public decimal CommissionPercentage { get; set; }
    public decimal? SpecialCommissionPercentage { get; set; }
    public DebtCollector? DebtCollector { get; set; }
}
```

### 1.5 CREATE `Finnova.Service/DebtCollector/Ports/DebtCollectorScope.cs`

```csharp
namespace Finnova.Service.DebtCollector.Ports;

public sealed record DebtCollectorScope(string CompanyCode, Guid? LineOfBusinessId, Guid? BranchId)
{
    public string Key => $"{CompanyCode}|{LineOfBusinessId?.ToString() ?? "*"}|{BranchId?.ToString() ?? "*"}";
}
```

### 1.6 CREATE `Finnova.Service/DebtCollector/Ports/PeriodWindow.cs`

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.DebtCollector.Ports;

public sealed record PeriodWindow(
    string CanonicalValue,
    DebtCollectorPeriodGranularity Granularity,
    DateOnly Start,
    DateOnly End);
```

Requirements: REQ-DC-205, REQ-DC-402.

## 2. Backend request, response, and reference contracts

### 2.1 CREATE `Finnova.Models/Contracts/DebtCollectors/DebtCollectorRequests.cs`

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.DebtCollectors;

public sealed record DebtCollectorDetailRequest(
    Guid? LineOfBusinessId,
    string Period,
    decimal TargetAmount,
    decimal CommissionPercentage,
    decimal? SpecialCommissionPercentage);

public sealed record DebtCollectorRequest(
    DebtCollectorType CollectorType,
    Guid? EmployeeReferenceId,
    string CollectorCode,
    string? ThirdPartyNameAddress,
    Guid? NextLevelEmployeeId,
    Guid? SuperLevelEmployeeId,
    Guid? ScopeLineOfBusinessId,
    Guid? ScopeBranchId,
    IReadOnlyList<DebtCollectorDetailRequest> Details);
```

### 2.2 CREATE `Finnova.Models/Contracts/DebtCollectors/DebtCollectorResponses.cs`

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.DebtCollectors;

public sealed record DebtCollectorReferenceResponse(Guid Id, string Code, string Name, string? Address);

public sealed record DebtCollectorDetailResponse(
    Guid Id,
    Guid? LineOfBusinessId,
    string? LineOfBusinessName,
    string Period,
    DebtCollectorPeriodGranularity PeriodGranularity,
    decimal TargetAmount,
    decimal CommissionPercentage,
    decimal? SpecialCommissionPercentage);

public sealed record DebtCollectorResponse(
    Guid Id,
    DebtCollectorType CollectorType,
    string CollectorCode,
    string? CollectorName,
    string? CollectorAddress,
    DebtCollectorReferenceResponse? Employee,
    DebtCollectorReferenceResponse? NextLevel,
    DebtCollectorReferenceResponse? SuperLevel,
    Guid? ScopeLineOfBusinessId,
    string? ScopeLineOfBusinessName,
    Guid? ScopeBranchId,
    string? ScopeBranchName,
    IReadOnlyList<DebtCollectorDetailResponse> Details,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ModifiedBy,
    DateTimeOffset TransactionDate);

public sealed record DebtCollectorSummaryResponse(
    Guid Id,
    DebtCollectorType CollectorType,
    string CollectorCode,
    string? CollectorName,
    string ScopeLabel,
    int DetailCount,
    DateTimeOffset TransactionDate);
```

### 2.3 CREATE `Finnova.Models/Contracts/DebtCollectors/DebtCollectorReferenceResponses.cs`

```csharp
namespace Finnova.Models.Contracts.DebtCollectors;

public sealed record DebtCollectorReferencesResponse(
    IReadOnlyList<DebtCollectorReferenceResponse> LinesOfBusiness,
    IReadOnlyList<DebtCollectorReferenceResponse> Branches,
    IReadOnlyList<DebtCollectorReferenceResponse> Employees);
```

Requirements: REQ-DC-101 through REQ-DC-106.

## 3. Backend exceptions and stable error codes

### 3.1 CREATE `Finnova.Models/Domain/Exceptions/DebtCollectorExceptions.cs`

```csharp
namespace Finnova.Models.Domain.Exceptions;

public abstract class DebtCollectorException : Exception
{
    protected DebtCollectorException(string message, string errorCode) : base(message) => ErrorCode = errorCode;
    public string ErrorCode { get; }
}

public sealed class DebtCollectorValidationException : DebtCollectorException
{
    public DebtCollectorValidationException(string message, string errorCode = "ERR-DC-400") : base(message, errorCode) { }
}

public sealed class DebtCollectorNotFoundException : DebtCollectorException
{
    public DebtCollectorNotFoundException(Guid id) : base($"Debt collector '{id}' was not found.", "ERR-DC-404") { }
}

public sealed class DebtCollectorConflictException : DebtCollectorException
{
    public DebtCollectorConflictException(string message) : base(message, "ERR-DC-409") { }
}

public sealed class DebtCollectorPeriodException : DebtCollectorException
{
    public DebtCollectorPeriodException(string message, string code) : base(message, code) { }
}
```

### 3.2 CREATE `Finnova.Service/DebtCollector/DebtCollectorErrorCodes.cs`

```csharp
namespace Finnova.Service.DebtCollector;

public static class DebtCollectorErrorCodes
{
    public const string InvalidRequest = "ERR-DC-400";
    public const string NotFound = "ERR-DC-404";
    public const string Conflict = "ERR-DC-409";
    public const string InvalidPeriod = "ERR-DC-PERIOD-001";
    public const string InconsistentPeriod = "ERR-DC-PERIOD-002";
    public const string OverlappingPeriod = "ERR-DC-PERIOD-003";
    public const string InvalidReference = "ERR-DC-REF-001";
    public const string MissingContext = "ERR-DC-AUDIT-001";
}
```

Requirements: REQ-DC-301 through REQ-DC-310.

## 4. EF configuration, DbSets, indexes, and migration

### 4.1 CREATE `Finnova.Repository/Configuration/DebtCollectorConfiguration.cs`

```csharp
using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public sealed class DebtCollectorConfiguration : IEntityTypeConfiguration<DebtCollector>
{
    public void Configure(EntityTypeBuilder<DebtCollector> builder)
    {
        builder.ToTable("debt_collectors");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CompanyCode).HasMaxLength(30).IsRequired();
        builder.Property(x => x.CollectorCode).HasMaxLength(10).IsRequired();
        builder.Property(x => x.NormalizedCollectorCode).HasMaxLength(10).IsRequired();
        builder.Property(x => x.ThirdPartyNameAddress).HasMaxLength(100);
        builder.Property(x => x.CreatedBy).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ModifiedBy).HasMaxLength(100);
        builder.Property(x => x.DeletedBy).HasMaxLength(100);
        builder.HasIndex(x => new { x.CompanyCode, x.NormalizedCollectorCode }).IsUnique();
        builder.HasIndex(x => new { x.CompanyCode, x.ScopeLineOfBusinessId, x.ScopeBranchId, x.IsDeleted });
        builder.HasMany(x => x.Details).WithOne(x => x.DebtCollector)
            .HasForeignKey(x => x.DebtCollectorId).OnDelete(DeleteBehavior.Cascade);
    }
}
```

### 4.2 CREATE `Finnova.Repository/Configuration/DebtCollectorDetailConfiguration.cs`

```csharp
using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public sealed class DebtCollectorDetailConfiguration : IEntityTypeConfiguration<DebtCollectorDetail>
{
    public void Configure(EntityTypeBuilder<DebtCollectorDetail> builder)
    {
        builder.ToTable("debt_collector_details");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Period).HasMaxLength(6).IsRequired();
        builder.Property(x => x.PeriodStart).HasColumnType("date").IsRequired();
        builder.Property(x => x.PeriodEnd).HasColumnType("date").IsRequired();
        builder.Property(x => x.TargetAmount).HasPrecision(14, 4).IsRequired();
        builder.Property(x => x.CommissionPercentage).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.SpecialCommissionPercentage).HasPrecision(5, 2);
        builder.HasIndex(x => new { x.DebtCollectorId, x.PeriodStart, x.PeriodEnd });
        builder.HasIndex(x => new { x.DebtCollectorId, x.Period }).IsUnique();
    }
}
```

If the confirmed quarter grammar exceeds six characters, update `Period` length and the frontend input limit before generating the migration. Do not silently diverge from the requirements.

### 4.3 MODIFY `Finnova.Repository/Context/FinnovaDbContext.cs`

Insert these properties beside the existing master `DbSet` properties. Preserve the surrounding namespace, usings, and formatting:

```csharp
public DbSet<DebtCollector> DebtCollectors => Set<DebtCollector>();
public DbSet<DebtCollectorDetail> DebtCollectorDetails => Set<DebtCollectorDetail>();
```

Add this using if it is not already present:

```csharp
using Finnova.Models.Domain.Entities;
```

### 4.4 CREATE `Finnova.Repository/Migrations/<generated>_AddDebtCollectorMaster.cs`

Generate the migration after the entity and configuration tasks, rather than hand-writing provider metadata:

```powershell
dotnet ef migrations add AddDebtCollectorMaster --project Finnova.Repository --startup-project Finnova.SystemAdminService
```

Review the generated migration. It may contain only `debt_collectors`, `debt_collector_details`, their indexes, and foreign keys to existing reference tables. Do not include unrelated pending model changes. Apply later with:

```powershell
dotnet ef database update --project Finnova.Repository --startup-project Finnova.SystemAdminService
```

Requirements: REQ-DC-002, REQ-DC-301, REQ-DC-402, REQ-DC-403.

## 5. Repository, reference ports, and transaction boundary

### 5.1 CREATE `Finnova.Service/DebtCollector/Ports/IDebtCollectorRepository.cs`

```csharp
using Finnova.Models.Domain.Entities;

namespace Finnova.Service.DebtCollector.Ports;

public interface IDebtCollectorRepository
{
    Task<DebtCollector?> GetAsync(string companyCode, Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<DebtCollector>> ListAsync(string companyCode, CancellationToken cancellationToken);
    Task<bool> CodeExistsAsync(string companyCode, string normalizedCode, Guid? excludingId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DebtCollectorDetail>> GetScopeDetailsAsync(
        string companyCode,
        DebtCollectorScope scope,
        Guid? excludingCollectorId,
        CancellationToken cancellationToken);
    Task AddAsync(DebtCollector collector, CancellationToken cancellationToken);
    Task SaveAsync(DebtCollector collector, CancellationToken cancellationToken);
    Task CommitAsync(CancellationToken cancellationToken);
}
```

### 5.2 CREATE `Finnova.Service/DebtCollector/Ports/IDebtCollectorReferencePort.cs`

```csharp
namespace Finnova.Service.DebtCollector.Ports;

public sealed record DebtCollectorReference(Guid Id, string Code, string Name, string? Address);

public interface IDebtCollectorReferencePort
{
    Task<IReadOnlyList<DebtCollectorReference>> GetActiveLobsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<DebtCollectorReference>> GetActiveBranchesAsync(Guid? lineOfBusinessId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DebtCollectorReference>> GetActiveEmployeesAsync(CancellationToken cancellationToken);
    Task<DebtCollectorReference?> GetEmployeeAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> IsActiveLobAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> IsActiveBranchAsync(Guid id, CancellationToken cancellationToken);
}
```

### 5.3 CREATE `Finnova.Service/DebtCollector/Ports/ICompanyContextAccessor.cs`

```csharp
using System.Security.Claims;

namespace Finnova.Service.DebtCollector.Ports;

public interface ICompanyContextAccessor
{
    string GetRequiredCompanyCode(ClaimsPrincipal user);
    string GetRequiredUserCode(ClaimsPrincipal user);
}
```

### 5.4 CREATE `Finnova.Repository/Repositories/DebtCollectorRepository.cs`

Implement `IDebtCollectorRepository` with `FinnovaDbContext`. Every read filters by `CompanyCode`; list excludes `IsDeleted`; detail queries use `Include(x => x.Details)` and deterministic ordering. `CodeExistsAsync` compares `NormalizedCollectorCode`, excluding the current ID when modifying. `GetScopeDetailsAsync` joins headers and details, filters non-deleted rows in the same company, and matches nullable scope values according to `DebtCollectorScope.Key`. `AddAsync` and `SaveAsync` stage changes; `CommitAsync` calls the existing context transaction/unit-of-work convention exactly once.

The implementation must be a complete class in this file with constructor injection of the existing `FinnovaDbContext`. Use `AsNoTracking` for list/detail reads where the handler does not mutate the returned object. Use a transaction for mutation if the existing repository abstraction does not already provide one.

Requirements: REQ-DC-301, REQ-DC-310, REQ-DC-403.

### 5.5 CREATE `Finnova.Repository/Repositories/DebtCollectorReferenceAdapter.cs`

Implement `IDebtCollectorReferencePort` using the existing `LineOfBusiness`, level-5 `Location`, and approved employee/UTPA source. Return `DebtCollectorReference` records ordered by English code then name. Do not couple the Service layer to a User Management controller. If employee address is unavailable, return null and keep the field read-only. Apply the confirmed branch/LOB filter only when the existing branch relation exists.

### 5.6 CREATE `Finnova.SystemAdminService/Services/CompanyContextAccessor.cs`

Implement `ICompanyContextAccessor` using the existing authenticated claims/global company parameter convention. Throw a typed `DebtCollectorValidationException` with `ERR-DC-AUDIT-001` when company or user context is absent. Never accept an HTTP body value for either field.

## 6. Repository and service DI registration

### 6.1 MODIFY `Finnova.Repository/DependencyInjection.cs` or the existing repository registration file

Insert the registrations beside other repository registrations:

```csharp
services.AddScoped<IDebtCollectorRepository, DebtCollectorRepository>();
services.AddScoped<IDebtCollectorReferencePort, DebtCollectorReferenceAdapter>();
```

Add the required `using` directives for the Service ports and Repository implementations. If the repository project exposes a different existing extension method, insert the same registrations inside that method rather than creating a second DI entry point.

### 6.2 MODIFY `Finnova.SystemAdminService/Program.cs`

Insert the context accessor registration beside host-specific services:

```csharp
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICompanyContextAccessor, CompanyContextAccessor>();
```

Do not duplicate an existing `AddHttpContextAccessor` call. Preserve existing JWT, MediatR, validation, middleware, and repository registration.

Requirements: REQ-DC-002, REQ-DC-003, REQ-DC-106.

## 7. Pure scope and period validation

### 7.1 CREATE `Finnova.Service/DebtCollector/Rules/DebtCollectorScopeRules.cs`

```csharp
using Finnova.Models.Domain.Exceptions;
using Finnova.Service.DebtCollector.Ports;

namespace Finnova.Service.DebtCollector.Rules;

public static class DebtCollectorScopeRules
{
    public static DebtCollectorScope Normalize(
        string companyCode,
        Guid? lineOfBusinessId,
        Guid? branchId)
    {
        if (string.IsNullOrWhiteSpace(companyCode))
            throw new DebtCollectorValidationException("Company context is required.", "ERR-DC-AUDIT-001");

        return new DebtCollectorScope(companyCode.Trim(), lineOfBusinessId, branchId);
    }

    public static bool DetailIsApplicable(DebtCollectorScope scope, Guid? detailLineOfBusinessId) =>
        detailLineOfBusinessId is null || scope.LineOfBusinessId is null ||
        detailLineOfBusinessId == scope.LineOfBusinessId;
}
```

### 7.2 CREATE `Finnova.Service/DebtCollector/Rules/DebtCollectorPeriodRules.cs`

```csharp
using System.Globalization;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Service.DebtCollector.Ports;

namespace Finnova.Service.DebtCollector.Rules;

public static class DebtCollectorPeriodRules
{
    public static PeriodWindow Parse(string value)
    {
        var text = value.Trim().ToUpperInvariant();
        if (DateTime.TryParseExact(text, "yyyyMM", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var month) && month.Month is >= 1 and <= 12)
        {
            return new PeriodWindow(text, DebtCollectorPeriodGranularity.Month,
                new DateOnly(month.Year, month.Month, 1),
                new DateOnly(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month)));
        }

        if (text.Length == 4 && int.TryParse(text, out var year) && year >= 1)
        {
            return new PeriodWindow(text, DebtCollectorPeriodGranularity.FinancialYear,
                new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        }

        if (text.Length == 6 && text[4] == 'Q' && int.TryParse(text[..4], out var quarterYear) &&
            int.TryParse(text[5..], out var quarter) && quarter is >= 1 and <= 4)
        {
            var startMonth = ((quarter - 1) * 3) + 1;
            var start = new DateOnly(quarterYear, startMonth, 1);
            var end = start.AddMonths(3).AddDays(-1);
            return new PeriodWindow(text, DebtCollectorPeriodGranularity.Quarter, start, end);
        }

        throw new DebtCollectorPeriodException(
            $"Period '{value}' is not in an approved format.", "ERR-DC-PERIOD-001");
    }

    public static void ValidateConsistentAndNonOverlapping(
        IReadOnlyList<PeriodWindow> existing,
        IReadOnlyList<PeriodWindow> candidates)
    {
        var all = existing.Concat(candidates).ToArray();
        var expected = all.FirstOrDefault()?.Granularity;
        if (expected is null) return;
        if (all.Any(x => x.Granularity != expected))
            throw new DebtCollectorPeriodException(
                "All periods for the selected scope must use the first record's frequency.",
                "ERR-DC-PERIOD-002");

        for (var i = 0; i < all.Length; i++)
        for (var j = i + 1; j < all.Length; j++)
            if (all[i].Start <= all[j].End && all[j].Start <= all[i].End)
                throw new DebtCollectorPeriodException(
                    "The selected period overlaps another period for this scope.",
                    "ERR-DC-PERIOD-003");
    }
}
```

If assumption 8 changes the grammar, update this one helper, its request validator, EF length, and frontend parser together.

### 7.3 CREATE `Finnova.Service/DebtCollector/Rules/DebtCollectorPeriodRulesTests.cs`

Add xUnit and FsCheck.Xunit properties with at least 100 iterations. Cover parse round trips, interval overlap symmetry, adjacent month acceptance, mixed-granularity rejection, and rejection of invalid month/quarter values. Keep all generated strings and messages English.

Requirements: REQ-DC-205, REQ-DC-206, REQ-DC-304 through REQ-DC-306, REQ-DC-402, REQ-DC-405.

## 8. CQRS handlers and validators

### 8.1 CREATE `Finnova.Service/DebtCollector/Commands/CreateDebtCollector/CreateDebtCollectorCommand.cs`

```csharp
using System.Security.Claims;
using Finnova.Models.Contracts.DebtCollectors;
using MediatR;

namespace Finnova.Service.DebtCollector.Commands.CreateDebtCollector;

public sealed record CreateDebtCollectorCommand(DebtCollectorRequest Request, ClaimsPrincipal User)
    : IRequest<DebtCollectorResponse>;
```

Use the repository's existing authenticated-user command convention if it passes `ClaimsPrincipal` through a request context instead. Do not expose company or audit fields.

### 8.2 CREATE `Finnova.Service/DebtCollector/Commands/CreateDebtCollector/CreateDebtCollectorValidator.cs`

Implement `AbstractValidator<CreateDebtCollectorCommand>` with rules for:

- Employee or ThirdParty type only.
- Collector code required and at most 10 characters.
- Third Party requires name/address and forbids employee reference; Employee requires active employee reference and forbids third-party identity.
- Next Level and Super Level are optional but only valid for Employee.
- Details are non-empty; period is required; target is non-negative with four fractional places; commission is 0..100 with two fractional places; special commission follows assumption 13.
- Scope IDs and detail LOBs use `DebtCollectorReferencePort` in the handler because validators must remain compatible with existing async validation conventions.

Map period exceptions to their stable codes and never validate only in the controller.

### 8.3 CREATE `Finnova.Service/DebtCollector/Commands/ModifyDebtCollector/ModifyDebtCollectorCommand.cs`

```csharp
using System.Security.Claims;
using Finnova.Models.Contracts.DebtCollectors;
using MediatR;

namespace Finnova.Service.DebtCollector.Commands.ModifyDebtCollector;

public sealed record ModifyDebtCollectorCommand(Guid Id, DebtCollectorRequest Request, ClaimsPrincipal User)
    : IRequest<DebtCollectorResponse>;
```

### 8.4 CREATE `Finnova.Service/DebtCollector/Commands/DeleteDebtCollector/DeleteDebtCollectorCommand.cs`

```csharp
using System.Security.Claims;
using MediatR;

namespace Finnova.Service.DebtCollector.Commands.DeleteDebtCollector;

public sealed record DeleteDebtCollectorCommand(Guid Id, ClaimsPrincipal User) : IRequest;
```

### 8.5 CREATE query records

Create the following complete records in the indicated paths:

- `Finnova.Service/DebtCollector/Queries/GetDebtCollectors/GetDebtCollectorsQuery.cs`
- `Finnova.Service/DebtCollector/Queries/GetDebtCollector/GetDebtCollectorQuery.cs`
- `Finnova.Service/DebtCollector/Queries/GetDebtCollectorReferences/GetDebtCollectorReferencesQuery.cs`

```csharp
public sealed record GetDebtCollectorsQuery(ClaimsPrincipal User)
    : IRequest<IReadOnlyList<DebtCollectorSummaryResponse>>;
public sealed record GetDebtCollectorQuery(Guid Id, ClaimsPrincipal User)
    : IRequest<DebtCollectorResponse>;
public sealed record GetDebtCollectorReferencesQuery(Guid? LineOfBusinessId)
    : IRequest<DebtCollectorReferencesResponse>;
```

Add the namespace imports required by the existing project conventions.

### 8.6 CREATE handlers and mapper

Create one handler file per command/query under the paths above and `Finnova.Service/DebtCollector/DebtCollectorMapper.cs`. The handlers must:

1. Resolve company and user from `ICompanyContextAccessor`.
2. Resolve and validate active LOB, branch, employee, Next Level, and Super Level references.
3. Normalize collector code with the confirmed case rule and check `CodeExistsAsync`.
4. Normalize scope and parse every candidate period with `DebtCollectorPeriodRules`.
5. Load existing scope details excluding the current collector during modify and call `ValidateConsistentAndNonOverlapping`.
6. Create or replace details in one aggregate transaction.
7. Set `CreatedBy`/`CreatedAt` only on create and `ModifiedBy`/`TransactionDate` on modify. Delete sets the provisional soft-delete fields.
8. Map names and addresses from reference data into responses without persisting display duplicates.

The mapper must sort details by `PeriodStart`, list summaries by `CollectorCode`, and produce a scope label of `Company`, `LOB`, `Branch`, or `LOB and Branch` in English.

Requirements: REQ-DC-101 through REQ-DC-106, REQ-DC-201 through REQ-DC-206, REQ-DC-301 through REQ-DC-310, REQ-DC-403.

## 9. Mappers and service-layer tests

### 9.1 CREATE `Finnova.Service/DebtCollector/DebtCollectorTestData.cs`

Provide builders for an Employee and Third Party request, each of the four scopes, monthly periods `200904` and `200905`, and a deliberately overlapping period. Use deterministic GUIDs and English values.

### 9.2 CREATE `Finnova.Tests/DebtCollector/DebtCollectorHandlerTests.cs`

Add xUnit tests with mocked repository, reference, and context ports for:

- Create Employee and Third Party success.
- Employee read-only name/address mapping.
- Optional escalation fields.
- Four scope meanings.
- Duplicate code conflict.
- Invalid/inactive references.
- Mixed granularity and overlap rejection.
- Atomic failure with no commit call.
- Modify audit update and creation-audit preservation.
- Provisional soft delete and company isolation.

### 9.3 CREATE `Finnova.Tests/DebtCollector/DebtCollectorProperties.cs`

Use FsCheck.Xunit with a minimum of 100 generated cases per property for canonical period parse/compare and scope normalization. Assert that adjacent same-granularity windows do not overlap, every overlap is detected in either ordering, and null scope values remain stable.

## 10. SystemAdmin controller, policies, and middleware

### 10.1 CREATE `Finnova.SystemAdminService/Controllers/DebtCollectorController.cs`

```csharp
using Finnova.Models.Contracts.DebtCollectors;
using Finnova.Service.DebtCollector.Commands.CreateDebtCollector;
using Finnova.Service.DebtCollector.Commands.DeleteDebtCollector;
using Finnova.Service.DebtCollector.Commands.ModifyDebtCollector;
using Finnova.Service.DebtCollector.Queries.GetDebtCollector;
using Finnova.Service.DebtCollector.Queries.GetDebtCollectorReferences;
using Finnova.Service.DebtCollector.Queries.GetDebtCollectors;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.SystemAdminService.Controllers;

[ApiController]
[Route("api/debt-collectors")]
[Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorRead)]
public sealed class DebtCollectorController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<DebtCollectorSummaryResponse>> List(CancellationToken cancellationToken) =>
        mediator.Send(new GetDebtCollectorsQuery(User), cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<DebtCollectorResponse> Get(Guid id, CancellationToken cancellationToken) =>
        mediator.Send(new GetDebtCollectorQuery(id, User), cancellationToken);

    [HttpGet("references")]
    public Task<DebtCollectorReferencesResponse> References(Guid? lineOfBusinessId, CancellationToken cancellationToken) =>
        mediator.Send(new GetDebtCollectorReferencesQuery(lineOfBusinessId), cancellationToken);

    [HttpPost]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorWrite)]
    public Task<DebtCollectorResponse> Create([FromBody] DebtCollectorRequest request, CancellationToken cancellationToken) =>
        mediator.Send(new CreateDebtCollectorCommand(request, User), cancellationToken);

    [HttpPut("{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorWrite)]
    public Task<DebtCollectorResponse> Modify(Guid id, [FromBody] DebtCollectorRequest request, CancellationToken cancellationToken) =>
        mediator.Send(new ModifyDebtCollectorCommand(id, request, User), cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDelete)]
    public Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) => DeleteCore(id, cancellationToken);

    private async Task<IActionResult> DeleteCore(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteDebtCollectorCommand(id, User), cancellationToken);
        return NoContent();
    }
}
```

If the project uses a different controller primary-constructor style, preserve that style while keeping the exact route and operation paths.

### 10.2 MODIFY `Finnova.SystemAdminService/Authorization/ProgramAccessPolicyNames.cs`

Insert constants beside the existing SystemAdmin feature policies:

```csharp
public const string DebtCollectorRead = "DebtCollector.Read";
public const string DebtCollectorWrite = "DebtCollector.Write";
public const string DebtCollectorDelete = "DebtCollector.Delete";
```

### 10.3 MODIFY `Finnova.SystemAdminService/Authorization/ProgramAccessCatalog.cs`

Insert catalog entries using the existing record/type and permission identifiers:

```csharp
new("DebtCollectorMaster", "Debt Collector Master", ProgramAccessPolicyNames.DebtCollectorRead),
new("DebtCollectorMasterWrite", "Debt Collector Master Write", ProgramAccessPolicyNames.DebtCollectorWrite),
new("DebtCollectorMasterDelete", "Debt Collector Master Delete", ProgramAccessPolicyNames.DebtCollectorDelete),
```

Use the repository's exact catalog constructor and existing English naming convention if its signature differs.

### 10.4 MODIFY `Finnova.SystemAdminService/Middleware/ExceptionHandlingMiddleware.cs`

Insert the typed exception branch before the generic exception branch, preserving existing response serialization:

```csharp
if (exception is DebtCollectorException debtCollectorException)
{
    await WriteProblemDetailsAsync(
        context,
        StatusCodeFor(debtCollectorException),
        debtCollectorException.Message,
        debtCollectorException.ErrorCode);
    return;
}
```

`StatusCodeFor` must return 404 for `DebtCollectorNotFoundException`, 409 for `DebtCollectorConflictException`, and 400 for validation/period exceptions. Reuse the existing middleware's ProblemDetails writer rather than adding a second response format.

Requirements: REQ-DC-003, REQ-DC-104, REQ-DC-105, REQ-DC-310.

## 11. API Gateway route and alias

### 11.1 MODIFY `Finnova.ApiGateway/appsettings.json`

Add a route beside the existing UI-prefix SystemAdmin aliases. Preserve valid JSON and the existing route property names:

```json
{
  "RouteId": "debt-collector-master",
  "ClusterId": "systemadmin-cluster",
  "Match": { "Path": "/api/ua/api/debt-collectors/{**catch-all}" },
  "Transforms": [ { "PathPattern": "/api/debt-collectors/{**catch-all}" } ]
}
```

If routes are stored under a JSON array with a different key, insert the same object into that existing array. Do not collapse hosts or alter unrelated routes. Verify that `/api/ua/api/debt-collectors` reaches `/api/debt-collectors` on the SystemAdmin cluster.

Requirements: REQ-DC-104 through REQ-DC-106, REQ-DC-405.

## 12. Backend authorization, unit, repository, and integration tests

### 12.1 CREATE `Finnova.Tests/DebtCollector/DebtCollectorAuthorizationTests.cs`

Use the existing authorization test helpers to assert anonymous requests return 401, authenticated users without read permission return 403, write permissions protect POST/PUT, delete permission protects DELETE, and all successful reads filter by company context.

### 12.2 CREATE `Finnova.Tests/DebtCollector/DebtCollectorEndpointsIntegrationTests.cs`

Use `WebApplicationFactory<Program>` and the existing test host overrides to cover:

- Reference endpoints and deterministic list output.
- Create then list/detail.
- Modify audit fields and complete replacement details.
- Delete then hidden-from-list behavior.
- Duplicate code, invalid reference, mixed granularity, and overlap ProblemDetails codes.
- Query-mode-compatible detail retrieval.
- Cross-company not-found behavior.

Do not disable an existing test or use a second test host configuration. These tests are run later with the normal project command.

## 13. Frontend models and barrel exports

### 13.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\models\debtCollector.ts`

```typescript
export type DebtCollectorType = 'Employee' | 'ThirdParty';
export type DebtCollectorPeriodGranularity = 'Month' | 'Quarter' | 'FinancialYear';

export interface DebtCollectorDetail {
  id?: string;
  lineOfBusinessId: string | null;
  lineOfBusinessName?: string | null;
  period: string;
  periodGranularity?: DebtCollectorPeriodGranularity;
  targetAmount: number;
  commissionPercentage: number;
  specialCommissionPercentage?: number | null;
}

export interface DebtCollector {
  id: string;
  collectorType: DebtCollectorType;
  collectorCode: string;
  collectorName?: string | null;
  collectorAddress?: string | null;
  employee?: DebtCollectorReference | null;
  nextLevel?: DebtCollectorReference | null;
  superLevel?: DebtCollectorReference | null;
  scopeLineOfBusinessId: string | null;
  scopeLineOfBusinessName?: string | null;
  scopeBranchId: string | null;
  scopeBranchName?: string | null;
  details: DebtCollectorDetail[];
  createdBy: string;
  createdAt: string;
  modifiedBy?: string | null;
  transactionDate: string;
}

export interface DebtCollectorSummary {
  id: string;
  collectorType: DebtCollectorType;
  collectorCode: string;
  collectorName?: string | null;
  scopeLabel: string;
  detailCount: number;
  transactionDate: string;
}

export interface DebtCollectorReference {
  id: string;
  code: string;
  name: string;
  address?: string | null;
}

export interface DebtCollectorFormData {
  collectorType: DebtCollectorType;
  employeeReferenceId: string | null;
  collectorCode: string;
  thirdPartyNameAddress: string;
  nextLevelEmployeeId: string | null;
  superLevelEmployeeId: string | null;
  scopeLineOfBusinessId: string | null;
  scopeBranchId: string | null;
  details: Omit<DebtCollectorDetail, 'id' | 'lineOfBusinessName' | 'periodGranularity'>[];
}
```

### 13.2 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\models\index.ts`

Insert:

```typescript
export * from './debtCollector';
```

Requirements: REQ-DC-001, REQ-DC-201 through REQ-DC-206.

## 14. Frontend service interface, real/mock services, toggle, and barrels

### 14.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\interfaces\debtCollector.interface.ts`

```typescript
import type {
  DebtCollector,
  DebtCollectorFormData,
  DebtCollectorReference,
  DebtCollectorSummary,
} from '../../models';

export interface IDebtCollectorService {
  list(): Promise<DebtCollectorSummary[]>;
  getById(id: string): Promise<DebtCollector>;
  create(data: DebtCollectorFormData): Promise<DebtCollector>;
  update(id: string, data: DebtCollectorFormData): Promise<DebtCollector>;
  delete(id: string): Promise<void>;
  getLobs(): Promise<DebtCollectorReference[]>;
  getBranches(lineOfBusinessId: string | null): Promise<DebtCollectorReference[]>;
  getEmployees(): Promise<DebtCollectorReference[]>;
}
```

### 14.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\real\debtCollector.real.ts`

```typescript
import api from '../api';
import type { DebtCollector, DebtCollectorFormData, DebtCollectorReference, DebtCollectorSummary } from '../../models';
import type { IDebtCollectorService } from '../interfaces';

class DebtCollectorRealService implements IDebtCollectorService {
  private readonly basePath = '/debt-collectors';

  async list(): Promise<DebtCollectorSummary[]> { return (await api.get<DebtCollectorSummary[]>(this.basePath)).data; }
  async getById(id: string): Promise<DebtCollector> { return (await api.get<DebtCollector>(`${this.basePath}/${id}`)).data; }
  async create(data: DebtCollectorFormData): Promise<DebtCollector> { return (await api.post<DebtCollector>(this.basePath, data)).data; }
  async update(id: string, data: DebtCollectorFormData): Promise<DebtCollector> { return (await api.put<DebtCollector>(`${this.basePath}/${id}`, data)).data; }
  async delete(id: string): Promise<void> { await api.delete(`${this.basePath}/${id}`); }
  private async getReferences(lineOfBusinessId: string | null): Promise<{
    linesOfBusiness: DebtCollectorReference[];
    branches: DebtCollectorReference[];
    employees: DebtCollectorReference[];
  }> {
    return (await api.get(`${this.basePath}/references`, { params: { lineOfBusinessId } })).data;
  }
  async getLobs(): Promise<DebtCollectorReference[]> { return (await this.getReferences(null)).linesOfBusiness; }
  async getBranches(lineOfBusinessId: string | null): Promise<DebtCollectorReference[]> {
    return (await this.getReferences(lineOfBusinessId)).branches;
  }
  async getEmployees(): Promise<DebtCollectorReference[]> { return (await this.getReferences(null)).employees; }
}

export const debtCollectorRealService = new DebtCollectorRealService();
```

The controller exposes one combined `/references` response. The interface remains split for page consumers, and each method maps the relevant list without creating a second Axios instance.

### 14.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\mock\debtCollector.mock.ts`

Implement `IDebtCollectorService` with an in-memory English data set, deterministic IDs, both collector types, all four scope examples, monthly `200904`/`200905` rows, and replacement behavior for create/update/delete. Return copies so tests cannot mutate the fixture accidentally. Use no Arabic, non-English, bilingual, or RTL values.

### 14.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\debtCollector.service.ts`

```typescript
import type { IDebtCollectorService } from './interfaces';
import { debtCollectorMockService } from './mock/debtCollector.mock';
import { debtCollectorRealService } from './real/debtCollector.real';

const useMock = import.meta.env.VITE_USE_MOCK_API === 'true';
export const debtCollectorService: IDebtCollectorService = useMock
  ? debtCollectorMockService
  : debtCollectorRealService;
```

### 14.5 MODIFY frontend barrels

Insert into `src/services/interfaces/index.ts`:

```typescript
export type { IDebtCollectorService } from './debtCollector.interface';
```

Insert into `src/services/index.ts`:

```typescript
export { debtCollectorService } from './debtCollector.service';
```

Requirements: REQ-DC-104 through REQ-DC-106, REQ-DC-405.

## 15. Frontend master, form, details, modes, validation, and delete confirmation

### 15.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorMaster.tsx`

Build a MUI page following `LocationMaster.tsx` and `LookupMaster.tsx`. Load `debtCollectorService.list()` on mount, show loading/error/empty states, render the summary columns from the contract, and provide New, Modify, and Query actions. Query navigates to `/debt-collectors/view/:id`; Modify navigates to `/debt-collectors/edit/:id`; New navigates to `/debt-collectors/new`. Use the existing permission hook and notification pattern.

### 15.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorForm.tsx`

Read the route mode and optional ID. Load LOB, branch, and employee references, then load detail data for edit/view. Render:

- Scope LOB and Branch selects with English Select all option represented as null.
- Employee/Third Party type select.
- Employee code LOV with read-only employee name/address.
- Third-party code and name/address inputs.
- Optional employee-only Next Level and Super Level LOVs.
- Detail editor and add/remove row controls.
- Save in create/modify only; disabled in view/query mode.
- Delete confirmation in modify only.

Do not render or submit company code. Preserve form state when the API returns a validation error. Query mode must never call create/update/delete.

### 15.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\components\DebtCollectorDetailsEditor.tsx`

Implement controlled detail rows with LOB, period, target, commission, and optional special commission. Validate required values, decimal precision, period grammar, duplicate periods within the draft, and consistent granularity within the draft before submitting. Keep server validation authoritative and display the returned English message beside the affected field or form.

### 15.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\utils\debtCollectorValidation.ts`

Export pure functions:

```typescript
export function periodGranularity(period: string): 'Month' | 'Quarter' | 'FinancialYear' | null {
  const value = period.trim().toUpperCase();
  if (/^\d{6}$/.test(value) && Number(value.slice(4)) >= 1 && Number(value.slice(4)) <= 12) return 'Month';
  if (/^\d{4}$/.test(value)) return 'FinancialYear';
  if (/^\d{4}Q[1-4]$/.test(value)) return 'Quarter';
  return null;
}

export function validateDebtCollectorForm(/* form */): Record<string, string> {
  // Return English field messages. Keep server validation authoritative.
  return {};
}
```

Use the same grammar as the backend and update both sides together when assumption 8 is confirmed.

Requirements: REQ-DC-201 through REQ-DC-205, REQ-DC-304 through REQ-DC-307, REQ-DC-404.

## 16. Frontend routes and navigation

### 16.1 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\App.tsx`

Add the import beside other page imports:

```typescript
import DebtCollectorMaster from './pages/DebtCollectorMaster';
import DebtCollectorForm from './pages/DebtCollectorForm';
```

Add these routes inside the existing protected `Layout` route:

```tsx
<Route path="/debt-collectors" element={<DebtCollectorMaster />} />
<Route path="/debt-collectors/new" element={<DebtCollectorForm mode="create" />} />
<Route path="/debt-collectors/edit/:id" element={<DebtCollectorForm mode="modify" />} />
<Route path="/debt-collectors/view/:id" element={<DebtCollectorForm mode="query" />} />
```

### 16.2 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\components\Layout.tsx`

Add an existing MUI icon import if not already present:

```typescript
import ManageSearchIcon from '@mui/icons-material/ManageSearch';
```

Add this item to the existing `Administration` group:

```typescript
{ text: 'Debt Collector Master', icon: <ManageSearchIcon />, path: '/debt-collectors' },
```

Use an already imported icon instead if the file currently contains `ManageSearchIcon`. Do not alter unrelated navigation entries.

Requirements: REQ-DC-001, REQ-DC-104, REQ-DC-204, REQ-DC-404.

## 17. Frontend service and component tests

### 17.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\debtCollector.service.test.ts`

Use Vitest to verify the mock service returns both types and all scope meanings, create/update/delete behavior, real-service endpoint paths, and the mock/real toggle. Mock the shared `api` instance rather than creating an HTTP client.

### 17.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorForm.test.tsx`

Use React Testing Library to verify reference loading, Employee read-only identity, Third Party editable identity, optional escalation fields, detail validation, create success, modify success, server error preservation, and delete confirmation.

### 17.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorMaster.test.tsx`

Verify list rendering, English scope labels, Query navigation, Modify navigation, empty/error states, and New navigation.

### 17.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\utils\debtCollectorValidation.test.ts`

Test monthly `200904`, adjacent `200905`, yearly `2009`, quarterly `2009Q2`, invalid months, invalid quarters, and mixed-granularity draft errors. Add an explicit assertion that query mode does not submit mutation calls.

## Later implementation verification commands

Run these only after all implementation tasks are complete and after the migration is reviewed:

```powershell
dotnet build Finnova.Backend.slnx
dotnet test Finnova.Tests/Finnova.Tests.csproj
```

From `E:\Finnova\Finnova-UI\Finnova-UI` run:

```powershell
npm run build
npm test
```

The documentation authoring step must not execute these commands.
