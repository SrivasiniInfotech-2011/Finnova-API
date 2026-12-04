# Implementation Tasks

This file is the copy-paste execution plan for the feature. It is documentation only and has not been applied. Paths are relative to the repository named in each task.

## Execution rules

- Resolve the decision register in `requirements.md` before applying task 2. Do not replace `TODO-CONFIRM` with an unapproved guess.
- Apply tasks in order. Each step is marked `CREATE <path>` or `MODIFY <path>`.
- Existing source changes in the working tree are unrelated to this feature. Do not overwrite them.
- Use English-only values and INR/India conventions. Do not add bilingual fields or RTL behavior.
- Use the existing file-scoped namespace, MediatR, FluentValidation, repository DI, exception middleware, MUI, shared Axios, Vitest, and React Testing Library conventions.
- Run the migration command, builds, and tests only in the implementation workflow. This authoring step does not run them.

## 0. Decision gate

### 0.1 MODIFY `requirements.md`

Before writing code, replace each open decision in the Assumptions/Open Decisions sections with a recorded product decision. At minimum confirm:

- `LoanAccount` versus generic `Account`.
- Existing receipt cheque versus new collection-cheque aggregate.
- ODI source, as-of rule, and editability.
- SOA integration route/reference.
- DNC document types, formats, scope, reset, and number-allocation point.
- Draft, submit, delivery, read/acknowledge, assignment, follow-up, close, cancel, and delete transitions.
- Single or multiple recipients.
- General/confidential roles and branch/LOB inheritance.
- History retention, ordering, export, and exact screenshot field matrix.
- API route, screen names, and host ownership.

**Stop condition:** Do not apply later code tasks while any decision needed by that task remains unresolved.

## 1. Backend domain

### 1.1 CREATE `Finnova.Models/Domain/Enums/DebtCollectorDiaryEnums.cs`

Requirements: R6, R7, R8, R10, R11.

```csharp
namespace Finnova.Models.Domain.Enums;

public enum RemarkVisibility
{
    General = 0,
    Confidential = 1
}

public enum DiaryStatus
{
    Draft = 0,
    Open = 1,
    Closed = 2,
    Cancelled = 3
}

public enum RemarkStatus
{
    Draft = 0,
    Submitted = 1,
    Delivered = 2,
    Read = 3,
    Acknowledged = 4,
    Closed = 5,
    Cancelled = 6
}

public enum DiaryHistoryAction
{
    Created = 0,
    Updated = 1,
    RemarkSubmitted = 2,
    Delivered = 3,
    Read = 4,
    Acknowledged = 5,
    Assigned = 6,
    FollowUpChanged = 7,
    Closed = 8,
    Cancelled = 9
}
```

Delete enum members that are excluded by the approved lifecycle. Do not retain unreachable states.

### 1.2 CREATE `Finnova.Models/Domain/Entities/DebtCollectorDiary.cs`

Requirements: R1, R2, R3, R4, R5, R11, R12.

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

public sealed class DebtCollectorDiary
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DiaryNumber { get; set; } = string.Empty;
    public DateOnly DiaryDate { get; set; }
    public Guid BranchId { get; set; }
    public Guid? LineOfBusinessId { get; set; }
    public Guid CollectorUserId { get; set; }
    public Guid AccountId { get; set; }
    public string AccountNumberSnapshot { get; set; } = string.Empty;
    public string CustomerDisplaySnapshot { get; set; } = string.Empty;
    public Guid? ChequeId { get; set; }
    public string? OdiSourceReference { get; set; }
    public decimal? OdiAmount { get; set; }
    public DateTime? OdiAsOfUtc { get; set; }
    public string? SoaReference { get; set; }
    public string? SoaUrl { get; set; }
    public DiaryStatus Status { get; set; } = DiaryStatus.Open;
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public List<DebtCollectorRemark> Remarks { get; set; } = new();
    public List<DebtCollectorRemarkHistory> History { get; set; } = new();
}
```

### 1.3 CREATE `Finnova.Models/Domain/Entities/DebtCollectorRemark.cs`

Requirements: R6, R7, R8, R10, R11, R12.

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

public sealed class DebtCollectorRemark
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ReferenceNumber { get; set; } = string.Empty;
    public Guid DiaryId { get; set; }
    public Guid AccountId { get; set; }
    public Guid SenderUserId { get; set; }
    public Guid RecipientUserId { get; set; }
    public Guid? AssignedUserId { get; set; }
    public RemarkVisibility Visibility { get; set; }
    public string Text { get; set; } = string.Empty;
    public RemarkStatus Status { get; set; } = RemarkStatus.Submitted;
    public DateOnly? FollowUpDate { get; set; }
    public string? FollowUpNote { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public DebtCollectorDiary Diary { get; set; } = null!;
}
```

### 1.4 CREATE `Finnova.Models/Domain/Entities/DebtCollectorRemarkHistory.cs`

Requirements: R9, R10, R12.

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

public sealed class DebtCollectorRemarkHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DiaryId { get; set; }
    public Guid? RemarkId { get; set; }
    public DiaryHistoryAction Action { get; set; }
    public Guid ActorUserId { get; set; }
    public RemarkStatus? FromStatus { get; set; }
    public RemarkStatus? ToStatus { get; set; }
    public Guid? FromAssigneeId { get; set; }
    public Guid? ToAssigneeId { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    public RemarkVisibility? Visibility { get; set; }
    public string DiaryNumber { get; set; } = string.Empty;
    public string? RemarkReferenceNumber { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    public DebtCollectorDiary Diary { get; set; } = null!;
}
```

Do not add a text snapshot to this entity. History must not copy confidential remark text.

## 2. Backend contracts

### 2.1 CREATE `Finnova.Models/Contracts/DebtCollectorDiary/DebtCollectorDiaryContracts.cs`

Requirements: R1, R3, R6, R7, R8, R9, R10, R11.

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Contracts.DebtCollectorDiary;

public sealed record CreateDiaryRequest(
    DateOnly DiaryDate,
    Guid BranchId,
    Guid? LineOfBusinessId,
    Guid CollectorUserId,
    Guid AccountId,
    Guid? ChequeId,
    string? SoaReference,
    string? ClientRequestId);

public sealed record SubmitRemarkRequest(
    Guid DiaryId,
    Guid RecipientUserId,
    Guid? AssignedUserId,
    RemarkVisibility Visibility,
    string Text,
    DateOnly? FollowUpDate,
    string? FollowUpNote,
    string? ClientRequestId,
    string RowVersion);

public sealed record UpdateAssignmentRequest(Guid? AssignedUserId, string RowVersion);
public sealed record SetFollowUpRequest(DateOnly? FollowUpDate, string? FollowUpNote, string RowVersion);

public sealed record DiaryListItemResponse(
    Guid Id,
    string DiaryNumber,
    DateOnly DiaryDate,
    string BranchName,
    string CollectorName,
    string AccountNumber,
    string CustomerDisplay,
    DiaryStatus Status,
    DateTime CreatedAtUtc);

public sealed record DiaryDetailResponse(
    Guid Id,
    string DiaryNumber,
    DateOnly DiaryDate,
    string BranchName,
    string CollectorName,
    string AccountNumber,
    string CustomerDisplay,
    DiaryStatus Status,
    decimal? OdiAmount,
    DateTime? OdiAsOfUtc,
    string? SoaReference,
    string? SoaUrl,
    IReadOnlyList<RemarkListItemResponse> Remarks,
    IReadOnlyList<HistoryItemResponse> History,
    string RowVersion);

public sealed record RemarkListItemResponse(
    Guid Id,
    string ReferenceNumber,
    Guid DiaryId,
    string DiaryNumber,
    string AccountNumber,
    string SenderName,
    string RecipientName,
    string? AssignedUserName,
    RemarkVisibility Visibility,
    RemarkStatus Status,
    DateOnly? FollowUpDate,
    DateTime? SubmittedAtUtc,
    string RowVersion);

public sealed record HistoryItemResponse(
    Guid Id,
    DiaryHistoryAction Action,
    string ActorName,
    RemarkStatus? FromStatus,
    RemarkStatus? ToStatus,
    DateOnly? FollowUpDate,
    DateTime OccurredAtUtc);

public sealed record RemarkDetailResponse(
    Guid Id,
    string ReferenceNumber,
    Guid DiaryId,
    string DiaryNumber,
    string AccountNumber,
    string CustomerDisplay,
    string Text,
    RemarkVisibility Visibility,
    RemarkStatus Status,
    string SenderName,
    string RecipientName,
    string? AssignedUserName,
    DateOnly? FollowUpDate,
    string? FollowUpNote,
    IReadOnlyList<HistoryItemResponse> History,
    string RowVersion);
```

Add query contracts in the same file or the repository's established query-contract file. Use the existing `PaginatedResponse<T>` shape and nullable filters. Do not return entity types from controllers.

### 2.2 MODIFY `Finnova.Models/Contracts/DebtCollectorDiary/DebtCollectorDiaryContracts.cs`

Insert the approved query records at the end of the file:

```csharp
public sealed record DiaryRemarksQuery(
    string? Search,
    Guid? BranchId,
    Guid? LineOfBusinessId,
    Guid? AccountId,
    Guid? SenderUserId,
    Guid? RecipientUserId,
    Guid? AssignedUserId,
    RemarkVisibility? Visibility,
    RemarkStatus? Status,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int Page = 1,
    int PageSize = 25);
```

Add separate `OutboxQuery` and `InboxQuery` records only if existing endpoint query conventions require distinct types.

## 3. EF context and configuration

### 3.1 CREATE `Finnova.Repository/Configuration/DebtCollectorDiaryConfiguration.cs`

Requirements: R1, R2, R6, R9, R11.

```csharp
using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public sealed class DebtCollectorDiaryConfiguration : IEntityTypeConfiguration<DebtCollectorDiary>
{
    public void Configure(EntityTypeBuilder<DebtCollectorDiary> builder)
    {
        builder.ToTable("debt_collector_diaries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DiaryNumber).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => x.DiaryNumber).IsUnique();
        builder.Property(x => x.AccountNumberSnapshot).HasMaxLength(100).IsRequired();
        builder.Property(x => x.CustomerDisplaySnapshot).HasMaxLength(300).IsRequired();
        builder.Property(x => x.SoaReference).HasMaxLength(200);
        builder.Property(x => x.SoaUrl).HasMaxLength(500);
        builder.Property(x => x.OdiSourceReference).HasMaxLength(200);
        builder.Property(x => x.OdiAmount).HasPrecision(18, 4);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.AccountId, x.DiaryDate });
        builder.HasIndex(x => new { x.BranchId, x.DiaryDate });
        builder.HasIndex(x => new { x.CollectorUserId, x.CreatedAtUtc });
        builder.HasMany(x => x.Remarks).WithOne(x => x.Diary)
            .HasForeignKey(x => x.DiaryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.History).WithOne(x => x.Diary)
            .HasForeignKey(x => x.DiaryId).OnDelete(DeleteBehavior.Restrict);
    }
}
```

### 3.2 CREATE `Finnova.Repository/Configuration/DebtCollectorRemarkConfiguration.cs`

```csharp
using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public sealed class DebtCollectorRemarkConfiguration : IEntityTypeConfiguration<DebtCollectorRemark>
{
    public void Configure(EntityTypeBuilder<DebtCollectorRemark> builder)
    {
        builder.ToTable("debt_collector_remarks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ReferenceNumber).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => x.ReferenceNumber).IsUnique();
        builder.Property(x => x.Text).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.FollowUpNote).HasMaxLength(1000);
        builder.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.RecipientUserId, x.Status, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.SenderUserId, x.Status, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.AccountId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.Visibility, x.CreatedAtUtc });
    }
}
```

### 3.3 CREATE `Finnova.Repository/Configuration/DebtCollectorRemarkHistoryConfiguration.cs`

```csharp
using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public sealed class DebtCollectorRemarkHistoryConfiguration : IEntityTypeConfiguration<DebtCollectorRemarkHistory>
{
    public void Configure(EntityTypeBuilder<DebtCollectorRemarkHistory> builder)
    {
        builder.ToTable("debt_collector_remark_histories");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DiaryNumber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.RemarkReferenceNumber).HasMaxLength(100);
        builder.Property(x => x.CorrelationId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Action).HasConversion<string>().HasMaxLength(40);
        builder.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(x => new { x.DiaryId, x.OccurredAtUtc });
        builder.HasIndex(x => new { x.RemarkId, x.OccurredAtUtc });
    }
}
```

### 3.4 MODIFY `Finnova.Repository/FinnovaDbContext.cs`

Add the three DbSets beside the existing operational DbSets:

```csharp
public DbSet<DebtCollectorDiary> DebtCollectorDiaries => Set<DebtCollectorDiary>();
public DbSet<DebtCollectorRemark> DebtCollectorRemarks => Set<DebtCollectorRemark>();
public DbSet<DebtCollectorRemarkHistory> DebtCollectorRemarkHistories => Set<DebtCollectorRemarkHistory>();
```

Ensure the file imports `Finnova.Models.Domain.Entities` and that `OnModelCreating` applies configurations through the repository's existing assembly scan or explicitly:

```csharp
modelBuilder.ApplyConfiguration(new DebtCollectorDiaryConfiguration());
modelBuilder.ApplyConfiguration(new DebtCollectorRemarkConfiguration());
modelBuilder.ApplyConfiguration(new DebtCollectorRemarkHistoryConfiguration());
```

### 3.5 CREATE `Finnova.Repository/Migrations/<timestamp>_AddDebtCollectorDiaryRemarks.cs`

Generate this file with the repository's existing EF migration command after the decision gate and configuration edits. Do not hand-edit a generated migration except to reconcile an approved schema decision. The command is:

```powershell
dotnet ef migrations add AddDebtCollectorDiaryRemarks --project Finnova.Repository --startup-project Finnova.AccountsService --context FinnovaDbContext
```

Apply it only through the repository's approved deployment/migration process. Do not run this command during spec authoring.

## 4. Repositories and dependency injection

### 4.1 CREATE `Finnova.Repository/Repositories/DebtCollectorDiaryRepositories.cs`

Requirements: R1, R3, R4, R6, R7, R8, R9, R10, R12.

Create interfaces and implementations matching the repository's existing async conventions. The critical query shape is:

```csharp
public interface IDebtCollectorScopeReader
{
    Task<bool> CanAccessBranchAsync(Guid userId, Guid branchId, Guid? lineOfBusinessId, CancellationToken ct);
    Task<bool> CanUseAccountAsync(Guid userId, Guid accountId, CancellationToken ct);
    Task<bool> CanAssignUserAsync(Guid actorId, Guid targetUserId, Guid branchId, Guid? lineOfBusinessId, CancellationToken ct);
    Task<bool> CanUseChequeAsync(Guid userId, Guid chequeId, Guid accountId, CancellationToken ct);
}

public interface IDebtCollectorDiaryRepository
{
    Task AddAsync(DebtCollectorDiary diary, CancellationToken ct);
    Task<DebtCollectorDiary?> GetScopedAsync(Guid id, AccessScope scope, CancellationToken ct);
    Task<PaginatedResult<DebtCollectorDiary>> QueryScopedAsync(DiaryRemarksQuery query, AccessScope scope, CancellationToken ct);
}

public interface IDebtCollectorRemarkRepository
{
    Task AddAsync(DebtCollectorRemark remark, CancellationToken ct);
    Task<DebtCollectorRemark?> GetScopedAsync(Guid id, AccessScope scope, CancellationToken ct);
    Task<PaginatedResult<DebtCollectorRemark>> GetOutboxAsync(DiaryRemarksQuery query, AccessScope scope, CancellationToken ct);
    Task<PaginatedResult<DebtCollectorRemark>> GetInboxAsync(DiaryRemarksQuery query, AccessScope scope, CancellationToken ct);
    Task<PaginatedResult<DebtCollectorRemark>> QueryScopedAsync(DiaryRemarksQuery query, AccessScope scope, CancellationToken ct);
}

public interface IDebtCollectorHistoryRepository
{
    Task AddAsync(DebtCollectorRemarkHistory entry, CancellationToken ct);
    Task<IReadOnlyList<DebtCollectorRemarkHistory>> GetScopedAsync(Guid diaryId, AccessScope scope, CancellationToken ct);
}
```

Implement all reads with branch/LOB predicates and a confidential predicate before projection. Use `AsNoTracking` for list/detail reads and the existing tracked pattern for commands. Do not expose a raw `IQueryable` to a controller.

### 4.2 MODIFY `Finnova.Repository/DependencyInjection.cs`

Register the new repositories beside existing repository registrations:

```csharp
services.AddScoped<IDebtCollectorScopeReader, DebtCollectorScopeReader>();
services.AddScoped<IDebtCollectorDiaryRepository, DebtCollectorDiaryRepository>();
services.AddScoped<IDebtCollectorRemarkRepository, DebtCollectorRemarkRepository>();
services.AddScoped<IDebtCollectorHistoryRepository, DebtCollectorHistoryRepository>();
```

Also register the confirmed DNC, ODI, and SOA adapters. If the confirmed source is in another host, use the existing authenticated client abstraction rather than adding a direct HTTP client in a repository.

## 5. Pure rules, validation, and mapping

### 5.1 CREATE `Finnova.Service/DebtCollectorDiary/Rules/DebtCollectorDiaryRules.cs`

```csharp
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.DebtCollectorDiary.Rules;

public static class DebtCollectorDiaryRules
{
    public static bool CanRead(
        RemarkVisibility visibility,
        bool inScope,
        bool hasConfidentialPermission) =>
        inScope && (visibility == RemarkVisibility.General || hasConfidentialPermission);

    public static bool IsValidText(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= maxLength;

    public static bool IsValidDateRange(DateOnly? from, DateOnly? to) =>
        from is null || to is null || from <= to;

    public static bool IsAllowedTransition(RemarkStatus from, RemarkStatus to) =>
        (from, to) switch
        {
            (RemarkStatus.Draft, RemarkStatus.Submitted) => true,
            (RemarkStatus.Submitted, RemarkStatus.Delivered) => true,
            (RemarkStatus.Delivered, RemarkStatus.Read) => true,
            (RemarkStatus.Read, RemarkStatus.Acknowledged) => true,
            (RemarkStatus.Acknowledged, RemarkStatus.Closed) => true,
            _ => false
        };
}
```

Remove transitions not approved in the decision gate. Add FsCheck properties for visibility monotonicity, text bounds, date ranges, and transition validity.

### 5.2 CREATE `Finnova.Service/DebtCollectorDiary/Validators/DebtCollectorDiaryValidators.cs`

```csharp
using FluentValidation;
using Finnova.Models.Contracts.DebtCollectorDiary;

namespace Finnova.Service.DebtCollectorDiary.Validators;

public sealed class CreateDiaryRequestValidator : AbstractValidator<CreateDiaryRequest>
{
    public CreateDiaryRequestValidator()
    {
        RuleFor(x => x.DiaryDate).NotEmpty();
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.CollectorUserId).NotEmpty();
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.SoaReference).MaximumLength(200);
        RuleFor(x => x.ClientRequestId).MaximumLength(100);
    }
}

public sealed class SubmitRemarkRequestValidator : AbstractValidator<SubmitRemarkRequest>
{
    public SubmitRemarkRequestValidator()
    {
        RuleFor(x => x.DiaryId).NotEmpty();
        RuleFor(x => x.RecipientUserId).NotEmpty();
        RuleFor(x => x.Text).NotEmpty().Must(x => x.Trim().Length <= 4000);
        RuleFor(x => x.FollowUpNote).MaximumLength(1000);
        RuleFor(x => x.ClientRequestId).MaximumLength(100);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
```

Add query validators for page bounds and date range. Keep source/relationship checks in handlers because they require the database and actor scope.

### 5.3 CREATE `Finnova.Service/DebtCollectorDiary/Mappers/DebtCollectorDiaryMapper.cs`

Map entities to response records with explicit fields. For confidential data, invoke the authorization rule before selecting `Text`, `FollowUpNote`, account detail, cheque detail, ODI, or SOA values. Never serialize an entity directly.

## 6. CQRS handlers

### 6.1 CREATE `Finnova.Service/DebtCollectorDiary/Commands/CreateDiaryCommand.cs`

```csharp
using Finnova.Models.Contracts.DebtCollectorDiary;

namespace Finnova.Service.DebtCollectorDiary.Commands;

public sealed record CreateDiaryCommand(
    CreateDiaryRequest Request,
    Guid ActorUserId,
    string CorrelationId,
    AccessScope Scope) : IRequest<DiaryDetailResponse>;
```

### 6.2 CREATE `Finnova.Service/DebtCollectorDiary/Commands/CreateDiaryCommandHandler.cs`

The handler must:

1. Validate branch, LOB, collector, account, and confirmed cheque source through `IDebtCollectorScopeReader`.
2. Read approved account/customer snapshots and the confirmed ODI/SOA values.
3. Request the confirmed DNC diary number using `IDocumentNumberIssuer`.
4. Create the diary and append a `Created` history row in one unit of work.
5. Derive actor and scope from the authenticated request, never from the body.
6. Return the response projection.

Use the existing unit-of-work/transaction abstraction and existing exceptions for not-found, forbidden, conflict, and validation errors.

### 6.3 CREATE `Finnova.Service/DebtCollectorDiary/Commands/SubmitRemarkCommandHandler.cs`

The handler must:

1. Load the diary and account through a scoped repository.
2. Confirm recipient and optional assignee eligibility.
3. Validate visibility permission, trimmed text, follow-up rule, and approved lifecycle transition.
4. Request the confirmed DNC remark reference number.
5. Persist the remark and `RemarkSubmitted` history atomically.
6. Return the detail response only after the transaction succeeds.

Use an idempotency lookup keyed by the approved client request ID and actor. A repeated request with a different payload must return a conflict.

### 6.4 CREATE `Finnova.Service/DebtCollectorDiary/Queries/DebtCollectorDiaryQueries.cs`

Create handlers for prerequisites, diary detail, outbox, inbox, query, remark detail/history, and approved read/acknowledge. Each handler passes `AccessScope` to the repository and maps only permitted fields.

### 6.5 CREATE `Finnova.Service/DebtCollectorDiary/Commands/DebtCollectorRemarkMutationHandlers.cs`

Create assignment and follow-up handlers only for approved transitions. They must:

- Require the modify policy.
- Check the current row version.
- Validate target-user scope and follow-up date.
- Update the row and append history in one transaction.
- Return a concurrency conflict for stale versions.

Do not add delete or cancellation handlers unless the decision gate explicitly approves them.

## 7. API host and gateway

### 7.1 CREATE `Finnova.AccountsService/Controllers/DebtCollectorDiaryController.cs`

Requirements: R1, R6, R7, R8, R9, R10, R12, R14.

```csharp
using Finnova.Models.Contracts.DebtCollectorDiary;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.AccountsService.Controllers;

[ApiController]
[Route("api/debt-collector-diary")]
public sealed class DebtCollectorDiaryController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = "DebtCollectorDiaryCreate")]
    public async Task<ActionResult<DiaryDetailResponse>> Create(CreateDiaryRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new CreateDiaryCommand(
            request, User.GetRequiredUserId(), HttpContext.TraceIdentifier, User.GetAccessScope()), ct));

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "DebtCollectorDiaryQuery")]
    public async Task<ActionResult<DiaryDetailResponse>> Get(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetDiaryByIdQuery(id, User.GetRequiredUserId(), User.GetAccessScope()), ct));

    [HttpPost("{id:guid}/remarks")]
    [Authorize(Policy = "DebtCollectorRemarkCreate")]
    public async Task<ActionResult<RemarkDetailResponse>> SubmitRemark(
        Guid id, SubmitRemarkRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new SubmitRemarkCommand(
            id, request, User.GetRequiredUserId(), HttpContext.TraceIdentifier, User.GetAccessScope()), ct));

    [HttpGet("outbox")]
    [Authorize(Policy = "DebtCollectorRemarkQuery")]
    public async Task<ActionResult<PaginatedResponse<RemarkListItemResponse>>> Outbox(
        [FromQuery] DiaryRemarksQuery query, CancellationToken ct)
        => Ok(await mediator.Send(new GetRemarksOutboxQuery(query, User.GetRequiredUserId(), User.GetAccessScope()), ct));

    [HttpGet("inbox")]
    [Authorize(Policy = "DebtCollectorRemarkQuery")]
    public async Task<ActionResult<PaginatedResponse<RemarkListItemResponse>>> Inbox(
        [FromQuery] DiaryRemarksQuery query, CancellationToken ct)
        => Ok(await mediator.Send(new GetRemarksInboxQuery(query, User.GetRequiredUserId(), User.GetAccessScope()), ct));

    [HttpGet("query")]
    [Authorize(Policy = "DebtCollectorRemarkQuery")]
    public async Task<ActionResult<PaginatedResponse<RemarkListItemResponse>>> Query(
        [FromQuery] DiaryRemarksQuery query, CancellationToken ct)
        => Ok(await mediator.Send(new SearchDiaryRemarksQuery(query, User.GetRequiredUserId(), User.GetAccessScope()), ct));

    [HttpGet("remarks/{id:guid}")]
    [Authorize(Policy = "DebtCollectorRemarkQuery")]
    public async Task<ActionResult<RemarkDetailResponse>> Remark(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetRemarkByIdQuery(id, User.GetRequiredUserId(), User.GetAccessScope()), ct));

    [HttpPut("remarks/{id:guid}/assignment")]
    [Authorize(Policy = "DebtCollectorRemarkModify")]
    public async Task<ActionResult<RemarkDetailResponse>> Assignment(
        Guid id, UpdateAssignmentRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new AssignRemarkCommand(
            id, request, User.GetRequiredUserId(), HttpContext.TraceIdentifier, User.GetAccessScope()), ct));

    [HttpPut("remarks/{id:guid}/follow-up")]
    [Authorize(Policy = "DebtCollectorRemarkModify")]
    public async Task<ActionResult<RemarkDetailResponse>> FollowUp(
        Guid id, SetFollowUpRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new SetRemarkFollowUpCommand(
            id, request, User.GetRequiredUserId(), HttpContext.TraceIdentifier, User.GetAccessScope()), ct));
}
```

Use the repository's actual authenticated-user and scope extension methods. If those helpers do not exist, create them in the established authentication helper location and test claim parsing. Do not add alternative claim semantics in the controller.

### 7.2 MODIFY `Finnova.AccountsService/Program.cs`

Register named policies using the existing policy block and actual approved claim names:

```csharp
options.AddPolicy("DebtCollectorDiaryCreate", policy => policy.RequireAuthenticatedUser());
options.AddPolicy("DebtCollectorRemarkCreate", policy => policy.RequireAuthenticatedUser());
options.AddPolicy("DebtCollectorRemarkQuery", policy => policy.RequireAuthenticatedUser());
options.AddPolicy("DebtCollectorRemarkModify", policy => policy.RequireAuthenticatedUser());
options.AddPolicy("DebtCollectorRemarkConfidentialRead", policy =>
    policy.RequireAuthenticatedUser());
```

Replace the placeholder requirements with the approved program/permission claims. Add MediatR scanning for the new service assembly only if the existing scan does not already include it.

### 7.3 MODIFY `Finnova.ApiGateway/appsettings.json`

Insert both root and catch-all aliases beside other AccountsService aliases, preserving JSON syntax. The exact route prefix is blocked on the approved route decision; once confirmed, use this pattern:

```json
"ua-debt-collector-diary-alias-route": {
  "ClusterId": "accounts-cluster",
  "Match": { "Path": "/api/ua/api/debt-collector-diary/{**catch-all}" },
  "Transforms": [
    { "PathRemovePrefix": "/api/ua/api" },
    { "PathPrefix": "/api" }
  ]
},
"ua-debt-collector-diary-alias-root": {
  "ClusterId": "accounts-cluster",
  "Match": { "Path": "/api/ua/api/debt-collector-diary" },
  "Transforms": [
    { "PathRemovePrefix": "/api/ua/api" },
    { "PathPrefix": "/api" }
  ]
}
```

Do not expose an internal DNC, ODI, or SOA endpoint through this alias.

## 8. Backend tests

### 8.1 CREATE `Finnova.Tests/DebtCollectorDiary/DebtCollectorDiaryRulesTests.cs`

Add xUnit facts/theories for required text, date ranges, transition rules, general/confidential visibility, and redaction. Use only English values and fake GUIDs.

### 8.2 CREATE `Finnova.Tests/DebtCollectorDiary/DebtCollectorDiaryProperties.cs`

Use FsCheck.Xunit with at least 100 iterations for pure rules:

- A record outside scope is never readable.
- Confidential visibility is readable only with confidential permission.
- Trimming does not turn a blank remark into valid text.
- Valid date ranges remain valid after equivalent date representation.
- A terminal status has no allowed outgoing transition.

### 8.3 CREATE `Finnova.Tests/DebtCollectorDiary/DebtCollectorDiaryEndpointsIntegrationTests.cs`

Using the existing `WebApplicationFactory<Program>` and authentication helpers, cover:

- unauthenticated create/list/detail returns the established 401 behavior;
- a user cannot create or query outside branch/LOB scope;
- general remarks are visible only in scope;
- confidential remarks require the approved permission;
- diary creation allocates one number and one history event;
- remark submission appears in the sender outbox and eligible recipient inbox;
- invalid recipient, account, cheque, date, and text produce validation/prerequisite errors;
- stale row version produces conflict;
- repeated approved idempotency key does not duplicate a diary or remark;
- history does not expose confidential text.

Do not add integration tests for unresolved lifecycle states.

## 9. Frontend service layer

### 9.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\models\debtCollectorDiary.model.ts`

```typescript
export type RemarkVisibility = 'General' | 'Confidential';
export type DiaryStatus = 'Draft' | 'Open' | 'Closed' | 'Cancelled';
export type RemarkStatus = 'Draft' | 'Submitted' | 'Delivered' | 'Read' | 'Acknowledged' | 'Closed' | 'Cancelled';

export interface DiaryPrerequisites {
  branches: Array<{ id: string; name: string }>;
  collectors: Array<{ id: string; name: string }>;
  accounts: Array<{ id: string; accountNumber: string; customerDisplay: string }>;
}

export interface CreateDiaryRequest {
  diaryDate: string;
  branchId: string;
  lineOfBusinessId?: string;
  collectorUserId: string;
  accountId: string;
  chequeId?: string;
  soaReference?: string;
  clientRequestId?: string;
}

export interface SubmitRemarkRequest {
  diaryId: string;
  recipientUserId: string;
  assignedUserId?: string;
  visibility: RemarkVisibility;
  text: string;
  followUpDate?: string;
  followUpNote?: string;
  clientRequestId?: string;
  rowVersion: string;
}

export interface RemarkListItem {
  id: string;
  referenceNumber: string;
  diaryId: string;
  diaryNumber: string;
  accountNumber: string;
  senderName: string;
  recipientName: string;
  assignedUserName?: string;
  visibility: RemarkVisibility;
  status: RemarkStatus;
  followUpDate?: string;
  submittedAtUtc?: string;
  rowVersion: string;
}

export interface DiaryDetail {
  id: string;
  diaryNumber: string;
  diaryDate: string;
  branchName: string;
  collectorName: string;
  accountNumber: string;
  customerDisplay: string;
  status: DiaryStatus;
  odiAmount?: number;
  odiAsOfUtc?: string;
  soaReference?: string;
  soaUrl?: string;
  remarks: RemarkListItem[];
  history: Array<{ id: string; action: string; actorName: string; occurredAtUtc: string }>;
  rowVersion: string;
}

export interface RemarkDetail extends RemarkListItem {
  customerDisplay: string;
  text: string;
  followUpNote?: string;
  history: Array<{ id: string; action: string; actorName: string; occurredAtUtc: string }>;
}

export interface Paginated<T> {
  data: T[];
  total: number;
  page: number;
  pageSize: number;
  totalPages: number;
}
```

Remove fields not approved by the final field matrix. Keep confidential text out of URL state.

### 9.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\interfaces\debtCollectorDiary.interface.ts`

```typescript
import type {
  CreateDiaryRequest, DiaryDetail, DiaryPrerequisites, Paginated, RemarkDetail,
  RemarkListItem, SubmitRemarkRequest,
} from '../../models/debtCollectorDiary.model';

export interface DiaryRemarksQuery {
  search?: string;
  branchId?: string;
  lineOfBusinessId?: string;
  accountId?: string;
  status?: string;
  visibility?: string;
  page?: number;
  pageSize?: number;
}

export interface IDebtCollectorDiaryService {
  getPrerequisites(): Promise<DiaryPrerequisites>;
  createDiary(request: CreateDiaryRequest): Promise<DiaryDetail>;
  submitRemark(request: SubmitRemarkRequest): Promise<RemarkDetail>;
  getOutbox(query: DiaryRemarksQuery): Promise<Paginated<RemarkListItem>>;
  getInbox(query: DiaryRemarksQuery): Promise<Paginated<RemarkListItem>>;
  query(query: DiaryRemarksQuery): Promise<Paginated<RemarkListItem>>;
  getRemark(id: string): Promise<RemarkDetail>;
  assign(id: string, assignedUserId: string | undefined, rowVersion: string): Promise<RemarkDetail>;
  setFollowUp(id: string, followUpDate: string | undefined, followUpNote: string | undefined, rowVersion: string): Promise<RemarkDetail>;
}
```

### 9.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\real\debtCollectorDiary.real.ts`

```typescript
import api from '../api';
import type { IDebtCollectorDiaryService, DiaryRemarksQuery } from '../interfaces/debtCollectorDiary.interface';
import type { CreateDiaryRequest, DiaryDetail, DiaryPrerequisites, Paginated, RemarkDetail, RemarkListItem, SubmitRemarkRequest } from '../../models/debtCollectorDiary.model';

class DebtCollectorDiaryRealService implements IDebtCollectorDiaryService {
  private readonly base = '/debt-collector-diary';

  getPrerequisites() { return api.get<DiaryPrerequisites>(`${this.base}/prerequisites`).then(r => r.data); }
  createDiary(request: CreateDiaryRequest) { return api.post<DiaryDetail>(this.base, request).then(r => r.data); }
  submitRemark(request: SubmitRemarkRequest) { return api.post<RemarkDetail>(`${this.base}/${request.diaryId}/remarks`, request).then(r => r.data); }
  getOutbox(query: DiaryRemarksQuery) { return api.get<Paginated<RemarkListItem>>(`${this.base}/outbox`, { params: query }).then(r => r.data); }
  getInbox(query: DiaryRemarksQuery) { return api.get<Paginated<RemarkListItem>>(`${this.base}/inbox`, { params: query }).then(r => r.data); }
  query(query: DiaryRemarksQuery) { return api.get<Paginated<RemarkListItem>>(`${this.base}/query`, { params: query }).then(r => r.data); }
  getRemark(id: string) { return api.get<RemarkDetail>(`${this.base}/remarks/${id}`).then(r => r.data); }
  assign(id: string, assignedUserId: string | undefined, rowVersion: string) { return api.put<RemarkDetail>(`${this.base}/remarks/${id}/assignment`, { assignedUserId, rowVersion }).then(r => r.data); }
  setFollowUp(id: string, followUpDate: string | undefined, followUpNote: string | undefined, rowVersion: string) { return api.put<RemarkDetail>(`${this.base}/remarks/${id}/follow-up`, { followUpDate, followUpNote, rowVersion }).then(r => r.data); }
}

export const debtCollectorDiaryRealService: IDebtCollectorDiaryService = new DebtCollectorDiaryRealService();
```

### 9.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\mock\debtCollectorDiary.mock.ts`

Implement the same interface with deterministic in-memory English-only records. Validate required diary date, branch, collector, account, recipient, and trimmed text exactly as the real service contract does. Do not use real account numbers, customer data, or confidential text in fixtures.

### 9.5 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\debtCollectorDiary.service.ts`

Follow the existing `VITE_USE_MOCK_API` toggle pattern:

```typescript
import { debtCollectorDiaryMockService } from './mock/debtCollectorDiary.mock';
import { debtCollectorDiaryRealService } from './real/debtCollectorDiary.real';

export const debtCollectorDiaryService = import.meta.env.VITE_USE_MOCK_API === 'true'
  ? debtCollectorDiaryMockService
  : debtCollectorDiaryRealService;
```

## 10. Frontend pages and navigation

### 10.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorDiaryEntry.tsx`

Build the form with MUI and existing page conventions. It must:

- load prerequisites on mount;
- disable dependent selectors until their parent selection is valid;
- validate required fields before calling the service;
- show account, approved cheque, ODI, and SOA fields only from confirmed contract data;
- provide general/confidential selection only when the user has the approved permission;
- preserve unsaved text after recoverable errors;
- prevent duplicate submission;
- show the server-generated diary/reference number after success.

Do not invent screenshot labels, tabs, defaults, or field ordering. Add a `TODO-CONFIRM` comment beside each UI element awaiting the field matrix, then remove all such comments after confirmation.

### 10.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorRemarkOutbox.tsx`

Use MUI `DataGrid` and the service's `getOutbox` method. Include only approved columns, server-side pagination, loading/error/empty states, visibility-safe detail navigation, and permission-gated modify actions.

### 10.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorRemarkInbox.tsx`

Use the same table conventions with `getInbox`. Do not display confidential text in a grid row unless the approved permission and screenshot matrix explicitly require it. Use a detail view for full text.

### 10.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorRemarkQuery.tsx`

Add approved filters and server-side pagination. Send filters as query parameters. Never treat a client-side filtered result as authorization.

### 10.5 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorDiaryDetail.tsx`

Load `getRemark`, render approved account/diary/remark fields and history, and conditionally render assignment/follow-up actions. Redact fields when the API response omits them. Do not render raw error responses.

### 10.6 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\App.tsx`

Insert route registrations beside the existing authenticated feature routes after the route names and permission keys are approved:

```tsx
<Route path="/debt-collector-diary" element={<DebtCollectorDiaryEntry />} />
<Route path="/debt-collector-diary/outbox" element={<DebtCollectorRemarkOutbox />} />
<Route path="/debt-collector-diary/inbox" element={<DebtCollectorRemarkInbox />} />
<Route path="/debt-collector-diary/query" element={<DebtCollectorRemarkQuery />} />
<Route path="/debt-collector-diary/remarks/:id" element={<DebtCollectorDiaryDetail />} />
```

Add imports using the existing path style. Protect routes with the existing permission wrapper if one is already used. Do not add a new router or permission system.

### 10.7 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\components\Layout.tsx`

Add navigation entries only after the approved ProgramAccessCatalog names are available. Use `useScreenPermissions` and existing menu styling. Do not show a menu item to a user lacking the relevant screen permission.

## 11. Frontend tests

### 11.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\debtCollectorDiary.service.test.ts`

Cover mock validation, create success, submit success, inbox/outbox filtering, query pagination, concurrency-error propagation, and real-service URL/method/parameter behavior with the existing Axios mocking convention.

### 11.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorDiaryEntry.test.tsx`

Using Vitest and React Testing Library, cover prerequisite loading, required-field errors, successful save/submit, server error with preserved text, duplicate-submit prevention, general/confidential permission gating, and English-only labels from the approved field matrix.

### 11.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorRemarkLists.test.tsx`

Cover outbox/inbox/query loading, empty state, pagination, detail navigation, confidential-row behavior, and modify-action permission gating.

## 12. Verification and completion

### 12.1 MODIFY `.kiro/specs/debt-collector-diary-remarks-entry/tasks.md`

Before implementation is declared complete, remove every unresolved `TODO-CONFIRM` marker and update routes/contracts to the approved decision register. Record the approved field matrix in the feature's review notes, not in application logs or source comments.

### 12.2 Verification commands

Run once after all code tasks are applied, from the relevant repositories:

```powershell
# Backend
 dotnet build Finnova.Backend.slnx
 dotnet test Finnova.Backend.slnx

# Frontend
 Set-Location E:\Finnova\Finnova-UI\Finnova-UI
 npm run build
 npm test -- --run
```

This specification-authoring step must not run these commands. The implementation workflow must fix failures rather than skip or deselect tests.
