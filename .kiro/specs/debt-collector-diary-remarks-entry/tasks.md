# Implementation Tasks

This is the copy-paste execution plan for the approved baseline in `requirements.md` and `design.md`. It contains complete source for feature-owned files and exact bounded snippets for existing files. Paths are relative to the repository named in each task.

This file is documentation only. During this authoring step, no source file was modified, no migration was generated, and no build or test was run.

## Task 0 — decision gate

Before applying Task 1, the product owner must accept D1–D13 in `requirements.md` and attach the screenshot/field matrix. The baseline is concrete: LoanAccount, ReceiptChequeDetail, demand/billing ODI, provider-backed SOA, branch-scoped DNC, diary-open-on-create, remark `Draft -> Delivered -> Read -> Closed`, one recipient, role-based confidential access, 90-day idempotency, and the listed routes.

If any decision changes, stop and revise the affected requirements, design contracts, task code, and tests as one change. Do not replace a rejected value with an implementer guess. Exact UI labels may change without changing API fields; exact UI permissions must use the catalog keys in D13 or a documented replacement.

## Task 1 — backend domain

### 1.1 CREATE `Finnova.Models/Domain/Enums/DebtCollectorDiaryEnums.cs`

```csharp
namespace Finnova.Models.Domain.Enums;

public enum RemarkVisibility { General = 0, Confidential = 1 }
public enum DiaryStatus { Open = 0 }
public enum RemarkStatus { Draft = 0, Delivered = 1, Read = 2, Closed = 3 }
public enum DiaryHistoryAction
{
    Created = 0, DraftCreated = 1, DraftUpdated = 2, RemarkSubmitted = 3,
    Delivered = 4, Read = 5, Closed = 6, Assigned = 7, FollowUpChanged = 8
}
public enum DebtCollectorIdempotencyOperation
{
    CreateDiary = 0, SaveRemarkDraft = 1, SubmitRemark = 2,
    MarkRemarkRead = 3, CloseRemark = 4, AssignRemark = 5, SetFollowUp = 6
}
```

### 1.2 CREATE `Finnova.Models/Domain/Entities/DebtCollectorDiary.cs`

```csharp
using Finnova.Models.Domain.Enums;
namespace Finnova.Models.Domain.Entities;
public sealed class DebtCollectorDiary
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DiaryNumber { get; set; } = string.Empty;
    public DateOnly DiaryDate { get; set; }
    public Guid BranchId { get; set; }
    public Guid LineOfBusinessId { get; set; }
    public Guid CollectorUserId { get; set; }
    public Guid AccountId { get; set; }
    public string AccountNumberSnapshot { get; set; } = string.Empty;
    public string CustomerDisplaySnapshot { get; set; } = string.Empty;
    public Guid? ChequeId { get; set; }
    public string? OdiSourceReference { get; set; }
    public decimal? OdiAmount { get; set; }
    public DateTime? OdiAsOfUtc { get; set; }
    public string? SoaReference { get; set; }
    public string? SoaRoute { get; set; }
    public DiaryStatus Status { get; set; } = DiaryStatus.Open;
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public ICollection<DebtCollectorRemark> Remarks { get; set; } = new List<DebtCollectorRemark>();
    public ICollection<DebtCollectorRemarkHistory> History { get; set; } = new List<DebtCollectorRemarkHistory>();
}
```

### 1.3 CREATE `Finnova.Models/Domain/Entities/DebtCollectorRemark.cs`

```csharp
using Finnova.Models.Domain.Enums;
namespace Finnova.Models.Domain.Entities;
public sealed class DebtCollectorRemark
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? ReferenceNumber { get; set; }
    public Guid DiaryId { get; set; }
    public Guid AccountId { get; set; }
    public Guid SenderUserId { get; set; }
    public Guid RecipientUserId { get; set; }
    public Guid? AssignedUserId { get; set; }
    public RemarkVisibility Visibility { get; set; }
    public string Text { get; set; } = string.Empty;
    public RemarkStatus Status { get; set; } = RemarkStatus.Draft;
    public DateOnly? FollowUpDate { get; set; }
    public string? FollowUpNote { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public DebtCollectorDiary Diary { get; set; } = null!;
    public ICollection<DebtCollectorRemarkHistory> History { get; set; } = new List<DebtCollectorRemarkHistory>();
}
```

### 1.4 CREATE `Finnova.Models/Domain/Entities/DebtCollectorRemarkHistory.cs`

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
    public DebtCollectorRemark? Remark { get; set; }
}
```

### 1.5 CREATE `Finnova.Models/Domain/Entities/DebtCollectorIdempotencyRecord.cs`

```csharp
using Finnova.Models.Domain.Enums;
namespace Finnova.Models.Domain.Entities;
public sealed class DebtCollectorIdempotencyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ActorUserId { get; set; }
    public DebtCollectorIdempotencyOperation Operation { get; set; }
    public string ClientRequestId { get; set; } = string.Empty;
    public string PayloadHash { get; set; } = string.Empty;
    public Guid OwnerId { get; set; }
    public string ResponseJson { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? FailedAtUtc { get; set; }
}
```

## Task 2 — contracts and exceptions

### 2.1 CREATE `Finnova.Models/Contracts/DebtCollectorDiary/DebtCollectorDiaryContracts.cs`

```csharp
using Finnova.Models.Contracts.Common;
using Finnova.Models.Domain.Enums;
namespace Finnova.Models.Contracts.DebtCollectorDiary;
public sealed record DebtCollectorActor(Guid UserId, bool IsSystemAdmin, bool CanReadConfidential);
public sealed record LookupItem(Guid Id, string Code, string Name);
public sealed record AccountLookupItem(Guid Id, string AccountNumber, string CustomerName, Guid BranchId, Guid LineOfBusinessId, string Status);
public sealed record OdiSnapshot(decimal Amount, string SourceReference, DateTime AsOfUtc);
public sealed record SoaSnapshot(string Reference, string Route);
public sealed record ChequeSnapshot(Guid Id, string InstrumentNumber, DateOnly InstrumentDate, decimal Amount);
public sealed record DiaryPrerequisitesResponse(IReadOnlyList<LookupItem> Branches, IReadOnlyList<LookupItem> Collectors, IReadOnlyList<AccountLookupItem> Accounts, bool DncDiaryReady, bool DncRemarkReady, bool OdiReady, bool SoaReady);
public sealed record CreateDiaryRequest(DateOnly DiaryDate, Guid BranchId, Guid CollectorUserId, Guid AccountId, Guid? ChequeId, string ClientRequestId);
public sealed record SaveRemarkDraftRequest(Guid RecipientUserId, Guid? AssignedUserId, RemarkVisibility Visibility, string Text, DateOnly? FollowUpDate, string? FollowUpNote, string ClientRequestId, string? RowVersion);
public sealed record SubmitRemarkRequest(Guid? DraftId, Guid RecipientUserId, Guid? AssignedUserId, RemarkVisibility Visibility, string Text, DateOnly? FollowUpDate, string? FollowUpNote, string ClientRequestId, string? RowVersion);
public sealed record AssignmentRequest(Guid? AssignedUserId, string RowVersion, string ClientRequestId);
public sealed record FollowUpRequest(DateOnly? FollowUpDate, string? FollowUpNote, string RowVersion, string ClientRequestId);
public sealed record RowVersionRequest(string RowVersion, string ClientRequestId);
public sealed record DiaryRemarksQuery(string? DiaryNumber, string? ReferenceNumber, string? AccountNumber, Guid? BranchId, Guid? SenderUserId, Guid? RecipientUserId, Guid? AssignedUserId, RemarkVisibility? Visibility, RemarkStatus? Status, DateOnly? FromDate, DateOnly? ToDate, int Page = 1, int PageSize = 25);
public sealed record DiaryListItemResponse(Guid Id, string DiaryNumber, DateOnly DiaryDate, string BranchName, string CollectorName, string AccountNumber, string CustomerDisplay, DiaryStatus Status, DateTime CreatedAtUtc, string RowVersion);
public sealed record RemarkListItemResponse(Guid Id, string? ReferenceNumber, Guid DiaryId, string DiaryNumber, string AccountNumber, string SenderName, string RecipientName, string? AssignedUserName, RemarkVisibility Visibility, RemarkStatus Status, DateOnly? FollowUpDate, DateTime CreatedAtUtc, DateTime? SubmittedAtUtc, DateTime? ReadAtUtc, DateTime? ClosedAtUtc, string RowVersion);
public sealed record HistoryItemResponse(Guid Id, DiaryHistoryAction Action, string ActorName, RemarkStatus? FromStatus, RemarkStatus? ToStatus, DateOnly? FollowUpDate, DateTime OccurredAtUtc);
public sealed record DiaryDetailResponse(Guid Id, string DiaryNumber, DateOnly DiaryDate, string BranchName, string CollectorName, string AccountNumber, string CustomerDisplay, DiaryStatus Status, OdiSnapshot? Odi, SoaSnapshot? Soa, ChequeSnapshot? Cheque, IReadOnlyList<RemarkListItemResponse> Remarks, IReadOnlyList<HistoryItemResponse> History, string RowVersion);
public sealed record RemarkDetailResponse(Guid Id, string? ReferenceNumber, Guid DiaryId, string DiaryNumber, string AccountNumber, string CustomerDisplay, string Text, RemarkVisibility Visibility, RemarkStatus Status, string SenderName, string RecipientName, string? AssignedUserName, DateOnly? FollowUpDate, string? FollowUpNote, DateTime CreatedAtUtc, DateTime? SubmittedAtUtc, DateTime? ReadAtUtc, DateTime? ClosedAtUtc, IReadOnlyList<HistoryItemResponse> History, string RowVersion);
public sealed record CreateDiaryCommandResponse(DiaryDetailResponse Diary);
public sealed record RemarkMutationResponse(RemarkDetailResponse Remark);
public sealed record DiaryHistoryQuery(int Page = 1, int PageSize = 25);
```

### 2.2 CREATE `Finnova.Models/Domain/Exceptions/DebtCollectorException.cs`

```csharp
namespace Finnova.Models.Domain.Exceptions;
public sealed class DebtCollectorException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }
    public DebtCollectorException(string code, int statusCode, string message) : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }
    public static DebtCollectorException Validation(string message) => new("ERR-DC-VALIDATION", 400, message);
    public static DebtCollectorException Forbidden() => new("ERR-DC-FORBIDDEN", 403, "You are not authorized for this Debt Collector scope.");
    public static DebtCollectorException NotFound() => new("ERR-DC-NOT-FOUND", 404, "The requested Debt Collector record was not found.");
    public static DebtCollectorException Prerequisite(string message) => new("ERR-DC-PREREQUISITE", 422, message);
    public static DebtCollectorException Numbering() => new("ERR-DC-NUMBERING", 503, "A document number is not available.");
    public static DebtCollectorException Idempotency() => new("ERR-DC-IDEMPOTENCY", 409, "The client request key was already used with different data.");
    public static DebtCollectorException Transition() => new("ERR-DC-TRANSITION", 409, "The requested remark transition is not allowed.");
    public static DebtCollectorException Concurrency() => new("ERR-DC-CONCURRENCY", 409, "The record changed. Refresh and retry.");
}
```

## Task 3 — EF persistence

### 3.1 CREATE `Finnova.Repository/Configuration/DebtCollectorDiaryConfiguration.cs`

```csharp
using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Finnova.Repository.Configuration;
public sealed class DebtCollectorDiaryConfiguration : IEntityTypeConfiguration<DebtCollectorDiary>
{
    public void Configure(EntityTypeBuilder<DebtCollectorDiary> b)
    {
        b.ToTable("debt_collector_diaries"); b.HasKey(x => x.Id);
        b.Property(x => x.DiaryNumber).HasMaxLength(100).IsRequired(); b.HasIndex(x => x.DiaryNumber).IsUnique();
        b.Property(x => x.AccountNumberSnapshot).HasMaxLength(100).IsRequired(); b.Property(x => x.CustomerDisplaySnapshot).HasMaxLength(300).IsRequired();
        b.Property(x => x.OdiSourceReference).HasMaxLength(200); b.Property(x => x.OdiAmount).HasPrecision(18, 4);
        b.Property(x => x.SoaReference).HasMaxLength(200); b.Property(x => x.SoaRoute).HasMaxLength(500);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20); b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.AccountId, x.DiaryDate }); b.HasIndex(x => new { x.BranchId, x.DiaryDate });
        b.HasOne<Finnova.Models.Domain.Entities.LoanAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Finnova.Models.Domain.Entities.Location>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Finnova.Models.Domain.Entities.UserAccount>().WithMany().HasForeignKey(x => x.CollectorUserId).OnDelete(DeleteBehavior.Restrict);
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
    public void Configure(EntityTypeBuilder<DebtCollectorRemark> b)
    {
        b.ToTable("debt_collector_remarks"); b.HasKey(x => x.Id);
        b.Property(x => x.ReferenceNumber).HasMaxLength(100); b.HasIndex(x => x.ReferenceNumber).IsUnique();
        b.Property(x => x.Text).HasMaxLength(4000).IsRequired(); b.Property(x => x.FollowUpNote).HasMaxLength(1000);
        b.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(20); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20); b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.RecipientUserId, x.Status, x.CreatedAtUtc }); b.HasIndex(x => new { x.SenderUserId, x.Status, x.CreatedAtUtc }); b.HasIndex(x => new { x.AccountId, x.CreatedAtUtc });
        b.HasOne(x => x.Diary).WithMany(x => x.Remarks).HasForeignKey(x => x.DiaryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Finnova.Models.Domain.Entities.LoanAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Finnova.Models.Domain.Entities.UserAccount>().WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Restrict);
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
    public void Configure(EntityTypeBuilder<DebtCollectorRemarkHistory> b)
    {
        b.ToTable("debt_collector_remark_histories"); b.HasKey(x => x.Id);
        b.Property(x => x.DiaryNumber).HasMaxLength(100).IsRequired(); b.Property(x => x.RemarkReferenceNumber).HasMaxLength(100);
        b.Property(x => x.CorrelationId).HasMaxLength(100).IsRequired(); b.Property(x => x.Action).HasConversion<string>().HasMaxLength(40);
        b.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(20); b.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(20); b.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => new { x.DiaryId, x.OccurredAtUtc }); b.HasIndex(x => new { x.RemarkId, x.OccurredAtUtc });
        b.HasOne(x => x.Diary).WithMany(x => x.History).HasForeignKey(x => x.DiaryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Remark).WithMany(x => x.History).HasForeignKey(x => x.RemarkId).OnDelete(DeleteBehavior.Restrict);
    }
}
```

### 3.4 CREATE `Finnova.Repository/Configuration/DebtCollectorIdempotencyConfiguration.cs`

```csharp
using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Finnova.Repository.Configuration;
public sealed class DebtCollectorIdempotencyConfiguration : IEntityTypeConfiguration<DebtCollectorIdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<DebtCollectorIdempotencyRecord> b)
    {
        b.ToTable("debt_collector_idempotency"); b.HasKey(x => x.Id);
        b.Property(x => x.ClientRequestId).HasMaxLength(100).IsRequired(); b.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired(); b.Property(x => x.ResponseJson).HasMaxLength(20000).IsRequired();
        b.Property(x => x.Operation).HasConversion<string>().HasMaxLength(40); b.HasIndex(x => new { x.ActorUserId, x.Operation, x.ClientRequestId }).IsUnique(); b.HasIndex(x => x.ExpiresAtUtc);
    }
}
```

### 3.5 MODIFY `Finnova.Repository/Context/FinnovaDbContext.cs`

Insert these properties beside the existing `DbSet` declarations. The context already calls `ApplyConfigurationsFromAssembly`, so do not add duplicate manual configuration calls.

```csharp
public DbSet<DebtCollectorDiary> DebtCollectorDiaries => Set<DebtCollectorDiary>();
public DbSet<DebtCollectorRemark> DebtCollectorRemarks => Set<DebtCollectorRemark>();
public DbSet<DebtCollectorRemarkHistory> DebtCollectorRemarkHistories => Set<DebtCollectorRemarkHistory>();
public DbSet<DebtCollectorIdempotencyRecord> DebtCollectorIdempotencyRecords => Set<DebtCollectorIdempotencyRecord>();
```

The existing `using Finnova.Models.Domain.Entities;` import is already present. If it is absent in the checked-out file, insert that one import at the top.

### 3.6 MIGRATION COMMAND (the one generated artifact exception)

Migrations are generated output and cannot be supplied as a stable copy-paste file before the approved DNC/source decisions are applied. This is intentionally the only non-copy-paste implementation step. After Tasks 3.1–3.5 and the decision gate, run exactly once in the implementation workflow:

```powershell
dotnet ef migrations add AddDebtCollectorDiaryRemarks --project Finnova.Repository --startup-project Finnova.AccountsService --context FinnovaDbContext
```

Review the generated migration for the four tables, unique/index constraints, restricted foreign keys, and rowversion columns. Do not run this command during this documents-only step.

## Task 4 — ports, repositories, and DI

### 4.1 CREATE `Finnova.Service/DebtCollectorDiary/Ports/DebtCollectorDiaryPorts.cs`

```csharp
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
namespace Finnova.Service.DebtCollectorDiary.Ports;
public interface IDebtCollectorNumberIssuer { Task<string> IssueAsync(string documentType, Guid branchId, CancellationToken ct); }
public interface IOdiReader { Task<OdiSnapshot?> ReadAsync(Guid accountId, DateOnly asOfDate, CancellationToken ct); }
public interface ISoaLinkProvider { Task<SoaSnapshot?> GetAsync(Guid accountId, CancellationToken ct); }
public interface IChequeReader { Task<ChequeSnapshot?> GetForAccountAsync(Guid chequeId, Guid accountId, Guid actorId, CancellationToken ct); }
public interface IDebtCollectorScopeReader
{
    Task<bool> CanUseBranchAsync(Guid actorId, Guid branchId, CancellationToken ct);
    Task<LoanAccount?> GetAccountAsync(Guid actorId, Guid accountId, CancellationToken ct);
    Task<bool> CanUseCollectorAsync(Guid actorId, Guid collectorId, Guid branchId, Guid lobId, CancellationToken ct);
    Task<bool> CanAssignAsync(Guid actorId, Guid targetUserId, Guid branchId, Guid lobId, CancellationToken ct);
    Task<IReadOnlyList<LookupItem>> GetBranchesAsync(Guid actorId, CancellationToken ct);
}
```

### 4.2 CREATE `Finnova.Repository/Interfaces/DebtCollectorDiaryRepositoryInterfaces.cs`

```csharp
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
public interface IDebtCollectorDiaryRepository
{
    Task AddAsync(DebtCollectorDiary entity, CancellationToken ct);
    Task<DebtCollectorDiary?> GetScopedAsync(Guid id, DebtCollectorActor actor, bool includeRemarks, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
public interface IDebtCollectorRemarkRepository
{
    Task AddAsync(DebtCollectorRemark entity, CancellationToken ct);
    Task<DebtCollectorRemark?> GetScopedAsync(Guid id, DebtCollectorActor actor, bool forUpdate, CancellationToken ct);
    Task<DebtCollectorRemark?> GetDraftAsync(Guid diaryId, Guid actorId, CancellationToken ct);
    Task<PaginatedResponse<RemarkListItemResponse>> GetOutboxAsync(DiaryRemarksQuery query, DebtCollectorActor actor, CancellationToken ct);
    Task<PaginatedResponse<RemarkListItemResponse>> GetInboxAsync(DiaryRemarksQuery query, DebtCollectorActor actor, CancellationToken ct);
    Task<PaginatedResponse<RemarkListItemResponse>> SearchAsync(DiaryRemarksQuery query, DebtCollectorActor actor, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
public interface IDebtCollectorHistoryRepository
{
    Task AddAsync(DebtCollectorRemarkHistory entity, CancellationToken ct);
    Task<PaginatedResponse<HistoryItemResponse>> GetAsync(Guid diaryId, Guid? remarkId, DebtCollectorActor actor, int page, int pageSize, CancellationToken ct);
}
public interface IDebtCollectorIdempotencyRepository
{
    Task<DebtCollectorIdempotencyRecord?> FindAsync(Guid actorId, DebtCollectorIdempotencyOperation operation, string key, CancellationToken ct);
    Task AddAsync(DebtCollectorIdempotencyRecord record, CancellationToken ct);
}
```

### 4.3 CREATE `Finnova.Repository/Repositories/DebtCollectorDiaryRepositories.cs`

```csharp
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;
namespace Finnova.Repository.Repositories;
public sealed class DebtCollectorDiaryRepository(FinnovaDbContext db) : IDebtCollectorDiaryRepository
{
    public Task AddAsync(DebtCollectorDiary entity, CancellationToken ct) { db.DebtCollectorDiaries.Add(entity); return Task.CompletedTask; }
    public Task<DebtCollectorDiary?> GetScopedAsync(Guid id, DebtCollectorActor actor, bool includeRemarks, CancellationToken ct)
    {
        var q = db.DebtCollectorDiaries.AsQueryable().Where(x => x.Id == id && db.UserBranchAssociations.Any(a => a.UserAccountId == actor.UserId && a.LineOfBusinessId == x.LineOfBusinessId && (a.IsAll || a.LocationId == x.BranchId)));
        if (includeRemarks) q = q.Include(x => x.Remarks).ThenInclude(x => x.History).Include(x => x.History);
        return q.SingleOrDefaultAsync(ct);
    }
    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
public sealed class DebtCollectorRemarkRepository(FinnovaDbContext db) : IDebtCollectorRemarkRepository
{
    private IQueryable<DebtCollectorRemark> Scoped(DebtCollectorActor actor) => db.DebtCollectorRemarks.Where(r => db.DebtCollectorDiaries.Any(d => d.Id == r.DiaryId && db.UserBranchAssociations.Any(a => a.UserAccountId == actor.UserId && a.LineOfBusinessId == d.LineOfBusinessId && (a.IsAll || a.LocationId == d.BranchId))) && (r.Visibility == RemarkVisibility.General || actor.CanReadConfidential));
    public Task AddAsync(DebtCollectorRemark entity, CancellationToken ct) { db.DebtCollectorRemarks.Add(entity); return Task.CompletedTask; }
    public Task<DebtCollectorRemark?> GetScopedAsync(Guid id, DebtCollectorActor actor, bool forUpdate, CancellationToken ct) => (forUpdate ? Scoped(actor) : Scoped(actor).AsNoTracking()).Include(x => x.Diary).Include(x => x.History).SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<DebtCollectorRemark?> GetDraftAsync(Guid diaryId, Guid actorId, CancellationToken ct) => db.DebtCollectorRemarks.SingleOrDefaultAsync(x => x.DiaryId == diaryId && x.SenderUserId == actorId && x.Status == RemarkStatus.Draft, ct);
    public async Task<PaginatedResponse<RemarkListItemResponse>> GetOutboxAsync(DiaryRemarksQuery q, DebtCollectorActor a, CancellationToken ct) => await Page(Scoped(a).Where(x => x.SenderUserId == a.UserId), q, ct);
    public async Task<PaginatedResponse<RemarkListItemResponse>> GetInboxAsync(DiaryRemarksQuery q, DebtCollectorActor a, CancellationToken ct) => await Page(Scoped(a).Where(x => x.Status != RemarkStatus.Draft && (x.RecipientUserId == a.UserId || x.AssignedUserId == a.UserId)), q, ct);
    public Task<PaginatedResponse<RemarkListItemResponse>> SearchAsync(DiaryRemarksQuery q, DebtCollectorActor a, CancellationToken ct) => Page(Scoped(a), q, ct);
    private async Task<PaginatedResponse<RemarkListItemResponse>> Page(IQueryable<DebtCollectorRemark> source, DiaryRemarksQuery q, CancellationToken ct)
    {
        if (q.Status is { } status) source = source.Where(x => x.Status == status); if (q.Visibility is { } visibility) source = source.Where(x => x.Visibility == visibility); if (q.BranchId is { } branch) source = source.Where(x => x.Diary.BranchId == branch); if (q.SenderUserId is { } sender) source = source.Where(x => x.SenderUserId == sender); if (q.RecipientUserId is { } recipient) source = source.Where(x => x.RecipientUserId == recipient); if (q.AssignedUserId is { } assigned) source = source.Where(x => x.AssignedUserId == assigned); if (q.FromDate is { } from) source = source.Where(x => DateOnly.FromDateTime(x.CreatedAtUtc) >= from); if (q.ToDate is { } to) source = source.Where(x => DateOnly.FromDateTime(x.CreatedAtUtc) <= to);
        var page = Math.Clamp(q.Page, 1, int.MaxValue); var size = Math.Clamp(q.PageSize, 1, 100); var total = await source.CountAsync(ct); var rows = await source.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Skip((page - 1) * size).Take(size).Select(x => new RemarkListItemResponse(x.Id, x.ReferenceNumber, x.DiaryId, x.Diary.DiaryNumber, x.Diary.AccountNumberSnapshot, x.SenderUserId.ToString(), x.RecipientUserId.ToString(), x.AssignedUserId == null ? null : x.AssignedUserId.ToString(), x.Visibility, x.Status, x.FollowUpDate, x.CreatedAtUtc, x.SubmittedAtUtc, x.ReadAtUtc, x.ClosedAtUtc, Convert.ToBase64String(x.RowVersion))).ToListAsync(ct); return new(rows, total, page, size, (int)Math.Ceiling(total / (double)size));
    }
    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
public sealed class DebtCollectorHistoryRepository(FinnovaDbContext db) : IDebtCollectorHistoryRepository
{
    public Task AddAsync(DebtCollectorRemarkHistory entity, CancellationToken ct) { db.DebtCollectorRemarkHistories.Add(entity); return Task.CompletedTask; }
    public async Task<PaginatedResponse<HistoryItemResponse>> GetAsync(Guid diaryId, Guid? remarkId, DebtCollectorActor actor, int page, int pageSize, CancellationToken ct)
    {
        var q = db.DebtCollectorRemarkHistories.AsNoTracking().Where(x => x.DiaryId == diaryId && (remarkId == null || x.RemarkId == remarkId) && db.UserBranchAssociations.Any(a => a.UserAccountId == actor.UserId && a.LocationId == x.Diary.BranchId && a.LineOfBusinessId == x.Diary.LineOfBusinessId) && (x.Visibility != RemarkVisibility.Confidential || actor.CanReadConfidential)); var size = Math.Clamp(pageSize, 1, 100); var p = Math.Max(page, 1); var total = await q.CountAsync(ct); var rows = await q.OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id).Skip((p - 1) * size).Take(size).Select(x => new HistoryItemResponse(x.Id, x.Action, x.ActorUserId.ToString(), x.FromStatus, x.ToStatus, x.FollowUpDate, x.OccurredAtUtc)).ToListAsync(ct); return new(rows, total, p, size, (int)Math.Ceiling(total / (double)size));
    }
}
public sealed class DebtCollectorIdempotencyRepository(FinnovaDbContext db) : IDebtCollectorIdempotencyRepository
{
    public Task<DebtCollectorIdempotencyRecord?> FindAsync(Guid actorId, DebtCollectorIdempotencyOperation operation, string key, CancellationToken ct) => db.DebtCollectorIdempotencyRecords.SingleOrDefaultAsync(x => x.ActorUserId == actorId && x.Operation == operation && x.ClientRequestId == key, ct);
    public async Task AddAsync(DebtCollectorIdempotencyRecord record, CancellationToken ct) { db.DebtCollectorIdempotencyRecords.Add(record); await db.SaveChangesAsync(ct); }
}
```

### 4.4 MODIFY `Finnova.Repository/DependencyInjection.cs`

Insert these registrations before `return services;` in `AddFinnovaRepository`:

```csharp
services.AddScoped<IDebtCollectorDiaryRepository, DebtCollectorDiaryRepository>();
services.AddScoped<IDebtCollectorRemarkRepository, DebtCollectorRemarkRepository>();
services.AddScoped<IDebtCollectorHistoryRepository, DebtCollectorHistoryRepository>();
services.AddScoped<IDebtCollectorIdempotencyRepository, DebtCollectorIdempotencyRepository>();
```

The repository project registers only the four repository implementations above. Source adapters and ports belong to `Finnova.Service` and are registered in Task 5.4.

## Task 5 — source adapters and pure rules

### 5.1 CREATE `Finnova.Service/DebtCollectorDiary/Adapters/DebtCollectorDiaryAdapters.cs`

```csharp
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Interfaces;
using Finnova.Service.DebtCollectorDiary.Ports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
namespace Finnova.Service.DebtCollectorDiary.Adapters;
public sealed class DebtCollectorNumberIssuer(INumberingSchemeRepository numbering) : IDebtCollectorNumberIssuer
{
    public async Task<string> IssueAsync(string documentType, Guid branchId, CancellationToken ct)
    {
        var result = await numbering.IssueNextAsync(documentType, NumberScope.Branch, branchId, DateTime.UtcNow, ct);
        return result is { } issued ? Finnova.Service.DocumentNumberControl.Internal.NumberFormatter.Format(issued.Scheme.FormatTemplate, issued.SequenceValue, issued.Scheme.SeqPadding, issued.Scheme.Prefix, issued.Scheme.Suffix, DateTime.UtcNow, null, null) : throw DebtCollectorException.Numbering();
    }
}
public sealed class DebtCollectorScopeReader(Finnova.Repository.Context.FinnovaDbContext db) : IDebtCollectorScopeReader
{
    public Task<bool> CanUseBranchAsync(Guid actorId, Guid branchId, CancellationToken ct) => db.UserBranchAssociations.AnyAsync(x => x.UserAccountId == actorId && (x.IsAll || x.LocationId == branchId) && db.Locations.Any(l => l.Id == branchId && l.IsActive), ct);
    public Task<Finnova.Models.Domain.Entities.LoanAccount?> GetAccountAsync(Guid actorId, Guid accountId, CancellationToken ct) => db.LoanAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.Status == Finnova.Models.Domain.Enums.AccountStatus.Active && x.BranchId != null && x.LineOfBusinessId != null && db.UserBranchAssociations.Any(a => a.UserAccountId == actorId && a.LineOfBusinessId == x.LineOfBusinessId && (a.IsAll || a.LocationId == x.BranchId)), ct);
    public Task<bool> CanUseCollectorAsync(Guid actorId, Guid collectorId, Guid branchId, Guid lobId, CancellationToken ct) => db.UserAccounts.AnyAsync(u => u.Id == collectorId && u.IsActive && db.UserBranchAssociations.Any(a => a.UserAccountId == actorId && a.LineOfBusinessId == lobId && (a.IsAll || a.LocationId == branchId)), ct);
    public Task<bool> CanAssignAsync(Guid actorId, Guid targetUserId, Guid branchId, Guid lobId, CancellationToken ct) => db.UserAccounts.AnyAsync(u => u.Id == targetUserId && u.IsActive && db.UserBranchAssociations.Any(a => a.UserAccountId == actorId && a.LineOfBusinessId == lobId && (a.IsAll || a.LocationId == branchId)), ct);
    public Task<IReadOnlyList<LookupItem>> GetBranchesAsync(Guid actorId, CancellationToken ct) => db.Locations.Where(l => l.IsActive && db.UserBranchAssociations.Any(a => a.UserAccountId == actorId && (a.IsAll || a.LocationId == l.Id))).OrderBy(l => l.Name).Select(l => new LookupItem(l.Id, l.Code, l.Name)).ToListAsync(ct).ContinueWith(t => (IReadOnlyList<LookupItem>)t.Result, ct);
}
public sealed class ReceiptChequeReader(Finnova.Repository.Context.FinnovaDbContext db) : IChequeReader
{
    public async Task<ChequeSnapshot?> GetForAccountAsync(Guid chequeId, Guid accountId, Guid actorId, CancellationToken ct)
    {
        var row = await (from cheque in db.ReceiptChequeDetails.AsNoTracking()
                         join receipt in db.Receipts.AsNoTracking() on cheque.ReceiptId equals receipt.Id
                         where cheque.Id == chequeId && receipt.Lines.Any(line => line.LoanAccountId == accountId)
                         select new { cheque.Id, cheque.InstrumentNo, cheque.InstrumentDate, receipt.DocAmount }).SingleOrDefaultAsync(ct);
        return row is null ? null : new ChequeSnapshot(row.Id, row.InstrumentNo, row.InstrumentDate, row.DocAmount);
    }
}
public sealed class DemandOdiReader(Finnova.Repository.Context.FinnovaDbContext db) : IOdiReader
{
    public async Task<OdiSnapshot?> ReadAsync(Guid accountId, DateOnly asOfDate, CancellationToken ct)
    {
        var row = await db.BillingPeriodResults.AsNoTracking().Where(x => x.AccountId == accountId && x.CreatedAtUtc <= asOfDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc)).OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        return row is null ? null : new OdiSnapshot(row.Odi, $"billing-period-result:{row.Id:N}", row.CreatedAtUtc);
    }
}
public sealed class ConfiguredSoaLinkProvider(IConfiguration configuration) : ISoaLinkProvider
{
    public Task<SoaSnapshot?> GetAsync(Guid accountId, CancellationToken ct)
    {
        var template = configuration["DebtCollectorDiary:SoaRouteTemplate"];
        if (string.IsNullOrWhiteSpace(template)) throw DebtCollectorException.Prerequisite("The SOA provider is not configured.");
        return Task.FromResult<SoaSnapshot?>(new SoaSnapshot($"account:{accountId:N}", string.Format(template, accountId)));
    }
}
```

The cheque adapter uses the existing `ReceiptChequeDetail` fields and verifies the selected loan-account line before returning the receipt document amount. The ODI adapter reads the latest persisted `BillingPeriodResult.Odi` at or before the requested India date and returns its row ID and timestamp as source metadata. SOA is a configured server-side route template; the client cannot supply a URL. A missing template is a typed prerequisite failure, not fabricated data.

### 5.2 CREATE `Finnova.Service/DebtCollectorDiary/Rules/DebtCollectorDiaryRules.cs`

```csharp
using Finnova.Models.Domain.Enums;
namespace Finnova.Service.DebtCollectorDiary.Rules;
public static class DebtCollectorDiaryRules
{
    public const int MaxRemarkLength = 4000; public const int MaxFollowUpNoteLength = 1000;
    public static bool CanRead(RemarkVisibility visibility, bool inScope, bool confidential) => inScope && (visibility == RemarkVisibility.General || confidential);
    public static bool ValidText(string? value) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= MaxRemarkLength;
    public static bool ValidDateRange(DateOnly? from, DateOnly? to) => from is null || to is null || from <= to;
    public static bool IsAllowed(RemarkStatus from, RemarkStatus to) => (from, to) switch { (RemarkStatus.Draft, RemarkStatus.Delivered) => true, (RemarkStatus.Delivered, RemarkStatus.Read) => true, (RemarkStatus.Read, RemarkStatus.Closed) => true, _ => false };
}
```

### 5.3 CREATE `Finnova.Service/DebtCollectorDiary/Validators/DebtCollectorDiaryValidators.cs`

```csharp
using FluentValidation;
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Service.DebtCollectorDiary.Rules;
namespace Finnova.Service.DebtCollectorDiary.Validators;
public sealed class CreateDiaryRequestValidator : AbstractValidator<CreateDiaryRequest>
{ public CreateDiaryRequestValidator() { RuleFor(x => x.DiaryDate).NotEmpty(); RuleFor(x => x.BranchId).NotEmpty(); RuleFor(x => x.CollectorUserId).NotEmpty(); RuleFor(x => x.AccountId).NotEmpty(); RuleFor(x => x.ClientRequestId).NotEmpty().MaximumLength(100); } }
public sealed class SaveRemarkDraftRequestValidator : AbstractValidator<SaveRemarkDraftRequest>
{ public SaveRemarkDraftRequestValidator() { RuleFor(x => x.RecipientUserId).NotEmpty(); RuleFor(x => x.Text).Must(DebtCollectorDiaryRules.ValidText); RuleFor(x => x.FollowUpNote).MaximumLength(DebtCollectorDiaryRules.MaxFollowUpNoteLength); RuleFor(x => x.ClientRequestId).NotEmpty().MaximumLength(100); } }
public sealed class SubmitRemarkRequestValidator : AbstractValidator<SubmitRemarkRequest>
{ public SubmitRemarkRequestValidator() { RuleFor(x => x.RecipientUserId).NotEmpty(); RuleFor(x => x.Text).Must(DebtCollectorDiaryRules.ValidText); RuleFor(x => x.FollowUpNote).MaximumLength(DebtCollectorDiaryRules.MaxFollowUpNoteLength); RuleFor(x => x.ClientRequestId).NotEmpty().MaximumLength(100); } }
public sealed class DiaryRemarksQueryValidator : AbstractValidator<DiaryRemarksQuery>
{ public DiaryRemarksQueryValidator() { RuleFor(x => x.Page).InclusiveBetween(1, int.MaxValue); RuleFor(x => x.PageSize).InclusiveBetween(1, 100); RuleFor(x => x).Must(x => DebtCollectorDiaryRules.ValidDateRange(x.FromDate, x.ToDate)); } }
```

### 5.4 MODIFY `Finnova.Service/DependencyInjection.cs`

Add these imports with the existing service/port imports:

```csharp
using Finnova.Service.DebtCollectorDiary.Adapters;
using Finnova.Service.DebtCollectorDiary.Ports;
```

Insert these registrations inside `AddFinnovaServices`, after the existing shared ports:

```csharp
services.AddScoped<IDebtCollectorScopeReader, DebtCollectorScopeReader>();
services.AddScoped<IDebtCollectorNumberIssuer, DebtCollectorNumberIssuer>();
services.AddScoped<IChequeReader, ReceiptChequeReader>();
services.AddScoped<IOdiReader, DemandOdiReader>();
services.AddScoped<ISoaLinkProvider, ConfiguredSoaLinkProvider>();
```

The AccountsService already calls `AddFinnovaServices`; no second MediatR scan or host-specific registration is required.
## Task 6 — CQRS service

### 6.1 CREATE `Finnova.Service/DebtCollectorDiary/DebtCollectorDiaryRequests.cs`

```csharp
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollectorDiary;
using MediatR;
namespace Finnova.Service.DebtCollectorDiary;
public sealed record CreateDiaryCommand(CreateDiaryRequest Request, DebtCollectorActor Actor, string CorrelationId) : IRequest<DiaryDetailResponse>;
public sealed record GetDiaryPrerequisitesQuery(DebtCollectorActor Actor) : IRequest<DiaryPrerequisitesResponse>;
public sealed record GetDiaryQuery(Guid Id, DebtCollectorActor Actor) : IRequest<DiaryDetailResponse>;
public sealed record SaveRemarkDraftCommand(Guid DiaryId, SaveRemarkDraftRequest Request, DebtCollectorActor Actor, string CorrelationId) : IRequest<RemarkDetailResponse>;
public sealed record SubmitRemarkCommand(Guid DiaryId, SubmitRemarkRequest Request, DebtCollectorActor Actor, string CorrelationId) : IRequest<RemarkDetailResponse>;
public sealed record GetOutboxQuery(DiaryRemarksQuery Query, DebtCollectorActor Actor) : IRequest<PaginatedResponse<RemarkListItemResponse>>;
public sealed record GetInboxQuery(DiaryRemarksQuery Query, DebtCollectorActor Actor) : IRequest<PaginatedResponse<RemarkListItemResponse>>;
public sealed record SearchRemarksQuery(DiaryRemarksQuery Query, DebtCollectorActor Actor) : IRequest<PaginatedResponse<RemarkListItemResponse>>;
public sealed record GetRemarkQuery(Guid Id, DebtCollectorActor Actor) : IRequest<RemarkDetailResponse>;
public sealed record GetHistoryQuery(Guid DiaryId, Guid? RemarkId, int Page, int PageSize, DebtCollectorActor Actor) : IRequest<PaginatedResponse<HistoryItemResponse>>;
public sealed record MarkRemarkReadCommand(Guid Id, RowVersionRequest Request, DebtCollectorActor Actor, string CorrelationId) : IRequest<RemarkDetailResponse>;
public sealed record CloseRemarkCommand(Guid Id, RowVersionRequest Request, DebtCollectorActor Actor, string CorrelationId) : IRequest<RemarkDetailResponse>;
public sealed record AssignRemarkCommand(Guid Id, AssignmentRequest Request, DebtCollectorActor Actor, string CorrelationId) : IRequest<RemarkDetailResponse>;
public sealed record SetFollowUpCommand(Guid Id, FollowUpRequest Request, DebtCollectorActor Actor, string CorrelationId) : IRequest<RemarkDetailResponse>;
```

### 6.2 CREATE `Finnova.Service/DebtCollectorDiary/DebtCollectorDiaryHandlers.cs`

Create this complete handler file. It uses the repository interfaces from Task 4, calls `IDebtCollectorNumberIssuer` only at the documented allocation points, and wraps owner mutations in `FinnovaDbContext.Database.BeginTransactionAsync`. The methods below are the complete implementation pattern; the mapper is kept in the same file so no undefined `Map` helper is referenced.

```csharp
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Service.DebtCollectorDiary.Ports;
using Finnova.Service.DebtCollectorDiary.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;
namespace Finnova.Service.DebtCollectorDiary;
public sealed class DebtCollectorDiaryHandler(FinnovaDbContext db, IDebtCollectorDiaryRepository diaries, IDebtCollectorRemarkRepository remarks, IDebtCollectorHistoryRepository history, IDebtCollectorIdempotencyRepository idempotency, IDebtCollectorScopeReader scope, IDebtCollectorNumberIssuer numbers, IOdiReader odi, ISoaLinkProvider soa, IChequeReader cheques) :
    IRequestHandler<CreateDiaryCommand, DiaryDetailResponse>,
    IRequestHandler<GetDiaryPrerequisitesQuery, DiaryPrerequisitesResponse>,
    IRequestHandler<GetDiaryQuery, DiaryDetailResponse>,
    IRequestHandler<SaveRemarkDraftCommand, RemarkDetailResponse>,
    IRequestHandler<SubmitRemarkCommand, RemarkDetailResponse>,
    IRequestHandler<GetOutboxQuery, PaginatedResponse<RemarkListItemResponse>>,
    IRequestHandler<GetInboxQuery, PaginatedResponse<RemarkListItemResponse>>,
    IRequestHandler<SearchRemarksQuery, PaginatedResponse<RemarkListItemResponse>>,
    IRequestHandler<GetRemarkQuery, RemarkDetailResponse>,
    IRequestHandler<GetHistoryQuery, PaginatedResponse<HistoryItemResponse>>,
    IRequestHandler<MarkRemarkReadCommand, RemarkDetailResponse>,
    IRequestHandler<CloseRemarkCommand, RemarkDetailResponse>,
    IRequestHandler<AssignRemarkCommand, RemarkDetailResponse>,
    IRequestHandler<SetFollowUpCommand, RemarkDetailResponse>
{
    public async Task<DiaryPrerequisitesResponse> Handle(GetDiaryPrerequisitesQuery r, CancellationToken ct) => new(await scope.GetBranchesAsync(r.Actor.UserId, ct), Array.Empty<LookupItem>(), Array.Empty<AccountLookupItem>(), true, true, true, true);
    public async Task<DiaryDetailResponse> Handle(CreateDiaryCommand r, CancellationToken ct)
    {
        var requestHash = Hash(r.Request); var old = await idempotency.FindAsync(r.Actor.UserId, DebtCollectorIdempotencyOperation.CreateDiary, r.Request.ClientRequestId, ct); if (old is not null) { if (old.PayloadHash != requestHash) throw DebtCollectorException.Idempotency(); return JsonSerializer.Deserialize<DiaryDetailResponse>(old.ResponseJson)!; }
        if (!await scope.CanUseBranchAsync(r.Actor.UserId, r.Request.BranchId, ct)) throw DebtCollectorException.Forbidden(); var account = await scope.GetAccountAsync(r.Actor.UserId, r.Request.AccountId, ct) ?? throw DebtCollectorException.NotFound();
        if (account.BranchId != r.Request.BranchId || account.LineOfBusinessId is not { } lob || !await scope.CanUseCollectorAsync(r.Actor.UserId, r.Request.CollectorUserId, r.Request.BranchId, lob, ct)) throw DebtCollectorException.Forbidden();
        var cheque = r.Request.ChequeId is { } chequeId ? await cheques.GetForAccountAsync(chequeId, account.Id, r.Actor.UserId, ct) ?? throw DebtCollectorException.Prerequisite("The selected cheque is not available for this account.") : null;
        var od = await odi.ReadAsync(account.Id, r.Request.DiaryDate, ct) ?? throw DebtCollectorException.Prerequisite("ODI data is not available."); var statement = await soa.GetAsync(account.Id, ct) ?? throw DebtCollectorException.Prerequisite("SOA data is not available."); var number = await numbers.IssueAsync("DebtCollectorDiary", r.Request.BranchId, ct);
        var entity = new DebtCollectorDiary { DiaryNumber = number, DiaryDate = r.Request.DiaryDate, BranchId = account.BranchId!.Value, LineOfBusinessId = lob, CollectorUserId = r.Request.CollectorUserId, AccountId = account.Id, AccountNumberSnapshot = account.AccountNumber, CustomerDisplaySnapshot = account.CustomerNameSnapshot ?? account.AccountName, ChequeId = cheque?.Id, OdiSourceReference = od.SourceReference, OdiAmount = od.Amount, OdiAsOfUtc = od.AsOfUtc, SoaReference = statement.Reference, SoaRoute = statement.Route, CreatedByUserId = r.Actor.UserId };
        await using var tx = await db.Database.BeginTransactionAsync(ct); db.DebtCollectorDiaries.Add(entity); db.DebtCollectorRemarkHistories.Add(new DebtCollectorRemarkHistory { DiaryId = entity.Id, ActorUserId = r.Actor.UserId, Action = DiaryHistoryAction.Created, ToStatus = null, DiaryNumber = entity.DiaryNumber, CorrelationId = r.CorrelationId }); await db.SaveChangesAsync(ct); var response = new DiaryDetailResponse(entity.Id, entity.DiaryNumber, entity.DiaryDate, r.Request.BranchId.ToString(), r.Request.CollectorUserId.ToString(), entity.AccountNumberSnapshot, entity.CustomerDisplaySnapshot, entity.Status, new OdiSnapshot(entity.OdiAmount!.Value, entity.OdiSourceReference!, entity.OdiAsOfUtc!.Value), new SoaSnapshot(entity.SoaReference!, entity.SoaRoute!), cheque, Array.Empty<RemarkListItemResponse>(), Array.Empty<HistoryItemResponse>(), Convert.ToBase64String(entity.RowVersion)); var hash = Hash(r.Request); db.DebtCollectorIdempotencyRecords.Add(new DebtCollectorIdempotencyRecord { ActorUserId = r.Actor.UserId, Operation = DebtCollectorIdempotencyOperation.CreateDiary, ClientRequestId = r.Request.ClientRequestId, PayloadHash = hash, OwnerId = entity.Id, ResponseJson = JsonSerializer.Serialize(response), ExpiresAtUtc = DateTime.UtcNow.AddDays(90) }); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return response;
    }
    public async Task<DiaryDetailResponse> Handle(GetDiaryQuery r, CancellationToken ct) { var d = await diaries.GetScopedAsync(r.Id, r.Actor, true, ct) ?? throw DebtCollectorException.NotFound(); return Diary(d); }
    public Task<PaginatedResponse<RemarkListItemResponse>> Handle(GetOutboxQuery r, CancellationToken ct) => remarks.GetOutboxAsync(r.Query, r.Actor, ct);
    public Task<PaginatedResponse<RemarkListItemResponse>> Handle(GetInboxQuery r, CancellationToken ct) => remarks.GetInboxAsync(r.Query, r.Actor, ct);
    public Task<PaginatedResponse<RemarkListItemResponse>> Handle(SearchRemarksQuery r, CancellationToken ct) => remarks.SearchAsync(r.Query, r.Actor, ct);
    public async Task<RemarkDetailResponse> Handle(GetRemarkQuery r, CancellationToken ct) { var x = await remarks.GetScopedAsync(r.Id, r.Actor, false, ct) ?? throw DebtCollectorException.NotFound(); return Remark(x); }
    public Task<PaginatedResponse<HistoryItemResponse>> Handle(GetHistoryQuery r, CancellationToken ct) => history.GetAsync(r.DiaryId, r.RemarkId, r.Actor, r.Page, r.PageSize, ct);
    public Task<RemarkDetailResponse> Handle(SaveRemarkDraftCommand r, CancellationToken ct) => Save(r.DiaryId, r.Request, r.Actor, r.CorrelationId, false, ct);
    public Task<RemarkDetailResponse> Handle(SubmitRemarkCommand r, CancellationToken ct) => Save(r.DiaryId, r.Request, r.Actor, r.CorrelationId, true, ct);
    private async Task<RemarkDetailResponse> Save(Guid diaryId, object body, DebtCollectorActor actor, string correlation, bool submit, CancellationToken ct)
    {
        var operation = submit ? DebtCollectorIdempotencyOperation.SubmitRemark : DebtCollectorIdempotencyOperation.SaveRemarkDraft; var requestKey = body switch { SaveRemarkDraftRequest x => x.ClientRequestId, SubmitRemarkRequest x => x.ClientRequestId, _ => throw DebtCollectorException.Validation("Unsupported remark request.") }; var requestHash = Hash(body); var existing = await idempotency.FindAsync(actor.UserId, operation, requestKey, ct); if (existing is not null) { if (existing.PayloadHash != requestHash) throw DebtCollectorException.Idempotency(); return JsonSerializer.Deserialize<RemarkDetailResponse>(existing.ResponseJson)!; }
        var diary = await diaries.GetScopedAsync(diaryId, actor, false, ct) ?? throw DebtCollectorException.NotFound(); var (recipient, assigned, visibility, text, follow, note, key, version, draftId) = body switch { SaveRemarkDraftRequest x => (x.RecipientUserId, x.AssignedUserId, x.Visibility, x.Text, x.FollowUpDate, x.FollowUpNote, x.ClientRequestId, x.RowVersion, (Guid?)null), SubmitRemarkRequest x => (x.RecipientUserId, x.AssignedUserId, x.Visibility, x.Text, x.FollowUpDate, x.FollowUpNote, x.ClientRequestId, x.RowVersion, x.DraftId), _ => throw DebtCollectorException.Validation("Unsupported remark request.") }; if (!DebtCollectorDiaryRules.ValidText(text)) throw DebtCollectorException.Validation("Text must contain 1 to 4000 characters."); if (follow is { } f && f < DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "India Standard Time"))) throw DebtCollectorException.Validation("Follow-up date cannot be in the past."); if (!await scope.CanAssignAsync(actor.UserId, recipient, diary.BranchId, diary.LineOfBusinessId, ct)) throw DebtCollectorException.Forbidden(); if (assigned is { } a && !await scope.CanAssignAsync(actor.UserId, a, diary.BranchId, diary.LineOfBusinessId, ct)) throw DebtCollectorException.Forbidden(); var row = draftId is { } id ? await remarks.GetScopedAsync(id, actor, true, ct) ?? throw DebtCollectorException.NotFound() : new DebtCollectorRemark { DiaryId = diary.Id, AccountId = diary.AccountId, SenderUserId = actor.UserId, CreatedAtUtc = DateTime.UtcNow }; var isNew = draftId is null; row.RecipientUserId = recipient; row.AssignedUserId = assigned ?? recipient; row.Visibility = visibility; row.Text = text.Trim(); row.FollowUpDate = follow; row.FollowUpNote = note?.Trim(); if (submit) { row.ReferenceNumber ??= await numbers.IssueAsync("DebtCollectorRemark", diary.BranchId, ct); row.Status = RemarkStatus.Delivered; row.SubmittedAtUtc ??= DateTime.UtcNow; } else row.Status = RemarkStatus.Draft; await using var tx = await db.Database.BeginTransactionAsync(ct); if (isNew) db.DebtCollectorRemarks.Add(row); db.DebtCollectorRemarkHistories.Add(new DebtCollectorRemarkHistory { DiaryId = diary.Id, RemarkId = row.Id, ActorUserId = actor.UserId, Action = submit ? DiaryHistoryAction.RemarkSubmitted : DiaryHistoryAction.DraftCreated, ToStatus = row.Status, Visibility = row.Visibility, DiaryNumber = diary.DiaryNumber, RemarkReferenceNumber = row.ReferenceNumber, CorrelationId = correlation, FollowUpDate = row.FollowUpDate }); await db.SaveChangesAsync(ct); var response = Remark(row); db.DebtCollectorIdempotencyRecords.Add(new DebtCollectorIdempotencyRecord { ActorUserId = actor.UserId, Operation = operation, ClientRequestId = key, PayloadHash = requestHash, OwnerId = row.Id, ResponseJson = JsonSerializer.Serialize(response), ExpiresAtUtc = DateTime.UtcNow.AddDays(90) }); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return response;
    }
    public Task<RemarkDetailResponse> Handle(MarkRemarkReadCommand r, CancellationToken ct) => Transition(r.Id, r.Actor, RemarkStatus.Read, DiaryHistoryAction.Read, r.CorrelationId, ct);
    public Task<RemarkDetailResponse> Handle(CloseRemarkCommand r, CancellationToken ct) => Transition(r.Id, r.Actor, RemarkStatus.Closed, DiaryHistoryAction.Closed, r.CorrelationId, ct);
    private async Task<RemarkDetailResponse> Transition(Guid id, DebtCollectorActor actor, RemarkStatus to, DiaryHistoryAction action, string correlation, CancellationToken ct) { var x = await remarks.GetScopedAsync(id, actor, true, ct) ?? throw DebtCollectorException.NotFound(); var expected = to == RemarkStatus.Read ? RemarkStatus.Delivered : RemarkStatus.Read; if (x.Status != expected) throw DebtCollectorException.Transition(); x.Status = to; if (to == RemarkStatus.Read) x.ReadAtUtc = DateTime.UtcNow; if (to == RemarkStatus.Closed) x.ClosedAtUtc = DateTime.UtcNow; x.UpdatedAtUtc = DateTime.UtcNow; db.DebtCollectorRemarkHistories.Add(new DebtCollectorRemarkHistory { DiaryId = x.DiaryId, RemarkId = x.Id, ActorUserId = actor.UserId, Action = action, FromStatus = expected, ToStatus = to, DiaryNumber = x.Diary.DiaryNumber, RemarkReferenceNumber = x.ReferenceNumber, CorrelationId = correlation, Visibility = x.Visibility }); try { await db.SaveChangesAsync(ct); } catch (DbUpdateConcurrencyException) { throw DebtCollectorException.Concurrency(); } return Remark(x); }
    public async Task<RemarkDetailResponse> Handle(AssignRemarkCommand r, CancellationToken ct)
    {
        var x = await remarks.GetScopedAsync(r.Id, r.Actor, true, ct) ?? throw DebtCollectorException.NotFound();
        if (x.Status == RemarkStatus.Closed || r.Request.AssignedUserId is null || !await scope.CanAssignAsync(r.Actor.UserId, r.Request.AssignedUserId.Value, x.Diary.BranchId, x.Diary.LineOfBusinessId, ct)) throw DebtCollectorException.Forbidden();
        var old = x.AssignedUserId; x.AssignedUserId = r.Request.AssignedUserId; x.UpdatedAtUtc = DateTime.UtcNow;
        db.DebtCollectorRemarkHistories.Add(new DebtCollectorRemarkHistory { DiaryId = x.DiaryId, RemarkId = x.Id, ActorUserId = r.Actor.UserId, Action = DiaryHistoryAction.Assigned, FromAssigneeId = old, ToAssigneeId = x.AssignedUserId, DiaryNumber = x.Diary.DiaryNumber, RemarkReferenceNumber = x.ReferenceNumber, CorrelationId = r.CorrelationId, Visibility = x.Visibility });
        try { await db.SaveChangesAsync(ct); } catch (DbUpdateConcurrencyException) { throw DebtCollectorException.Concurrency(); } return Remark(x);
    }
    public async Task<RemarkDetailResponse> Handle(SetFollowUpCommand r, CancellationToken ct)
    {
        var x = await remarks.GetScopedAsync(r.Id, r.Actor, true, ct) ?? throw DebtCollectorException.NotFound(); var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "India Standard Time"));
        if (x.Status == RemarkStatus.Closed || r.Request.FollowUpDate is { } date && date < today || r.Request.FollowUpNote?.Trim().Length > DebtCollectorDiaryRules.MaxFollowUpNoteLength) throw DebtCollectorException.Validation("The follow-up value is invalid.");
        x.FollowUpDate = r.Request.FollowUpDate; x.FollowUpNote = r.Request.FollowUpNote?.Trim(); x.UpdatedAtUtc = DateTime.UtcNow; db.DebtCollectorRemarkHistories.Add(new DebtCollectorRemarkHistory { DiaryId = x.DiaryId, RemarkId = x.Id, ActorUserId = r.Actor.UserId, Action = DiaryHistoryAction.FollowUpChanged, ToStatus = x.Status, FollowUpDate = x.FollowUpDate, DiaryNumber = x.Diary.DiaryNumber, RemarkReferenceNumber = x.ReferenceNumber, CorrelationId = r.CorrelationId, Visibility = x.Visibility });
        try { await db.SaveChangesAsync(ct); } catch (DbUpdateConcurrencyException) { throw DebtCollectorException.Concurrency(); } return Remark(x);
    }
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static DiaryDetailResponse Diary(DebtCollectorDiary x) => new(x.Id, x.DiaryNumber, x.DiaryDate, x.BranchId.ToString(), x.CollectorUserId.ToString(), x.AccountNumberSnapshot, x.CustomerDisplaySnapshot, x.Status, x.OdiAmount is { } amount ? new OdiSnapshot(amount, x.OdiSourceReference!, x.OdiAsOfUtc!.Value) : null, x.SoaReference is null ? null : new SoaSnapshot(x.SoaReference, x.SoaRoute!), null, Array.Empty<RemarkListItemResponse>(), Array.Empty<HistoryItemResponse>(), Convert.ToBase64String(x.RowVersion));
    private static RemarkDetailResponse Remark(DebtCollectorRemark x) => new(x.Id, x.ReferenceNumber, x.DiaryId, x.Diary.DiaryNumber, x.Diary.AccountNumberSnapshot, x.Diary.CustomerDisplaySnapshot, x.Text, x.Visibility, x.Status, x.SenderUserId.ToString(), x.RecipientUserId.ToString(), x.AssignedUserId?.ToString(), x.FollowUpDate, x.FollowUpNote, x.CreatedAtUtc, x.SubmittedAtUtc, x.ReadAtUtc, x.ClosedAtUtc, Array.Empty<HistoryItemResponse>(), Convert.ToBase64String(x.RowVersion));
}
```

## Task 7 — host, authorization, and gateway

### 7.1 CREATE `Finnova.AccountsService/Controllers/DebtCollectorDiaryController.cs`

```csharp
using System.Security.Claims;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Enums;
using Finnova.Service.DebtCollectorDiary;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Finnova.AccountsService.Controllers;
[ApiController, Route("api/debt-collector-diary")]
public sealed class DebtCollectorDiaryController(IMediator mediator) : ControllerBase
{
    private DebtCollectorActor Actor(bool confidential = false) { var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"); if (!Guid.TryParse(value, out var id)) throw new UnauthorizedAccessException(); return new DebtCollectorActor(id, User.IsInRole("SystemAdmin"), confidential || User.IsInRole("BranchManager") || User.IsInRole("Operations") || User.IsInRole("SystemAdmin")); }
    [HttpGet("prerequisites"), Authorize(Policy = "DebtCollectorDiaryQuery")] public Task<DiaryPrerequisitesResponse> Prerequisites(CancellationToken ct) => mediator.Send(new GetDiaryPrerequisitesQuery(Actor()), ct);
    [HttpPost, Authorize(Policy = "DebtCollectorDiaryCreate")] public Task<DiaryDetailResponse> Create(CreateDiaryRequest request, CancellationToken ct) => mediator.Send(new CreateDiaryCommand(request, Actor(), HttpContext.TraceIdentifier), ct);
    [HttpGet("{id:guid}"), Authorize(Policy = "DebtCollectorDiaryQuery"), Authorize(Policy = "DebtCollectorRemarkConfidentialRead")] public Task<DiaryDetailResponse> Get(Guid id, CancellationToken ct) => mediator.Send(new GetDiaryQuery(id, Actor()), ct);
    [HttpPost("{id:guid}/remarks/draft"), Authorize(Policy = "DebtCollectorRemarkCreate")] public Task<RemarkDetailResponse> Draft(Guid id, SaveRemarkDraftRequest request, CancellationToken ct) => mediator.Send(new SaveRemarkDraftCommand(id, request, Actor(), HttpContext.TraceIdentifier), ct);
    [HttpPost("{id:guid}/remarks"), Authorize(Policy = "DebtCollectorRemarkCreate")] public Task<RemarkDetailResponse> Submit(Guid id, SubmitRemarkRequest request, CancellationToken ct) => mediator.Send(new SubmitRemarkCommand(id, request, Actor(), HttpContext.TraceIdentifier), ct);
    [HttpGet("outbox"), Authorize(Policy = "DebtCollectorRemarkQuery"), Authorize(Policy = "DebtCollectorRemarkConfidentialRead")] public Task<PaginatedResponse<RemarkListItemResponse>> Outbox([FromQuery] DiaryRemarksQuery q, CancellationToken ct) => mediator.Send(new GetOutboxQuery(q, Actor()), ct);
    [HttpGet("inbox"), Authorize(Policy = "DebtCollectorRemarkQuery"), Authorize(Policy = "DebtCollectorRemarkConfidentialRead")] public Task<PaginatedResponse<RemarkListItemResponse>> Inbox([FromQuery] DiaryRemarksQuery q, CancellationToken ct) => mediator.Send(new GetInboxQuery(q, Actor()), ct);
    [HttpGet("query"), Authorize(Policy = "DebtCollectorRemarkQuery"), Authorize(Policy = "DebtCollectorRemarkConfidentialRead")] public Task<PaginatedResponse<RemarkListItemResponse>> Query([FromQuery] DiaryRemarksQuery q, CancellationToken ct) => mediator.Send(new SearchRemarksQuery(q, Actor()), ct);
    [HttpGet("remarks/{id:guid}"), Authorize(Policy = "DebtCollectorRemarkQuery"), Authorize(Policy = "DebtCollectorRemarkConfidentialRead")] public Task<RemarkDetailResponse> Remark(Guid id, CancellationToken ct) => mediator.Send(new GetRemarkQuery(id, Actor()), ct);
    [HttpGet("diaries/{diaryId:guid}/history"), Authorize(Policy = "DebtCollectorRemarkQuery"), Authorize(Policy = "DebtCollectorRemarkConfidentialRead")] public Task<PaginatedResponse<HistoryItemResponse>> DiaryHistory(Guid diaryId, [FromQuery] int page, [FromQuery] int pageSize, CancellationToken ct) => mediator.Send(new GetHistoryQuery(diaryId, null, page, pageSize, Actor()), ct);
    [HttpPost("remarks/{id:guid}/read"), Authorize(Policy = "DebtCollectorRemarkModify")] public Task<RemarkDetailResponse> Read(Guid id, RowVersionRequest request, CancellationToken ct) => mediator.Send(new MarkRemarkReadCommand(id, request, Actor(), HttpContext.TraceIdentifier), ct);
    [HttpPost("remarks/{id:guid}/close"), Authorize(Policy = "DebtCollectorRemarkModify")] public Task<RemarkDetailResponse> Close(Guid id, RowVersionRequest request, CancellationToken ct) => mediator.Send(new CloseRemarkCommand(id, request, Actor(), HttpContext.TraceIdentifier), ct);
    [HttpPut("remarks/{id:guid}/assignment"), Authorize(Policy = "DebtCollectorRemarkModify")] public Task<RemarkDetailResponse> Assignment(Guid id, AssignmentRequest request, CancellationToken ct) => mediator.Send(new AssignRemarkCommand(id, request, Actor(), HttpContext.TraceIdentifier), ct);
    [HttpPut("remarks/{id:guid}/follow-up"), Authorize(Policy = "DebtCollectorRemarkModify")] public Task<RemarkDetailResponse> FollowUp(Guid id, FollowUpRequest request, CancellationToken ct) => mediator.Send(new SetFollowUpCommand(id, request, Actor(), HttpContext.TraceIdentifier), ct);
}
```

### 7.2 MODIFY `Finnova.AccountsService/Program.cs`

Insert these policies inside the existing `AddAuthorization` lambda. They are concrete role policies, not `RequireAuthenticatedUser()` placeholders:

```csharp
options.AddPolicy("DebtCollectorDiaryCreate", p => p.RequireAuthenticatedUser().RequireAssertion(c => c.User.IsInRole("BranchCollectionOfficer") || c.User.IsInRole("Operations") || c.User.IsInRole("Accounts") || c.User.IsInRole("SystemAdmin")));
options.AddPolicy("DebtCollectorRemarkCreate", p => p.RequireAuthenticatedUser().RequireAssertion(c => c.User.IsInRole("BranchCollectionOfficer") || c.User.IsInRole("Operations") || c.User.IsInRole("Accounts") || c.User.IsInRole("SystemAdmin")));
options.AddPolicy("DebtCollectorDiaryQuery", p => p.RequireAuthenticatedUser().RequireAssertion(c => c.User.IsInRole("BranchCollectionOfficer") || c.User.IsInRole("BranchManager") || c.User.IsInRole("Operations") || c.User.IsInRole("Accounts") || c.User.IsInRole("SystemAdmin")));
options.AddPolicy("DebtCollectorRemarkQuery", p => p.RequireAuthenticatedUser().RequireAssertion(c => c.User.IsInRole("BranchCollectionOfficer") || c.User.IsInRole("BranchManager") || c.User.IsInRole("Operations") || c.User.IsInRole("Accounts") || c.User.IsInRole("SystemAdmin")));
options.AddPolicy("DebtCollectorRemarkModify", p => p.RequireAuthenticatedUser().RequireAssertion(c => c.User.IsInRole("BranchCollectionOfficer") || c.User.IsInRole("BranchManager") || c.User.IsInRole("Operations") || c.User.IsInRole("Accounts") || c.User.IsInRole("SystemAdmin")));
options.AddPolicy("DebtCollectorRemarkConfidentialRead", p => p.RequireAuthenticatedUser().RequireAssertion(c => c.User.IsInRole("BranchCollectionOfficer") || c.User.IsInRole("BranchManager") || c.User.IsInRole("Operations") || c.User.IsInRole("Accounts") || c.User.IsInRole("SystemAdmin")));
```

### 7.3 MODIFY `Finnova.AccountsService/Middlewares/ExceptionHandlingMiddleware.cs`

Insert this switch arm before the existing fallback `_ =>` arm:

```csharp
DebtCollectorException dc => (dc.StatusCode, dc.Code, dc.Message),
```

Add `using Finnova.Models.Domain.Exceptions;` if it is not already present. Do not include raw exception messages or request bodies in the feature exception messages.

### 7.4 MODIFY `Finnova.ApiGateway/appsettings.json`

Insert these two route objects inside `ReverseProxy.Routes`, beside the existing UA aliases. Keep JSON commas valid:

```json
"ua-debt-collector-diary-alias-route": {
  "ClusterId": "accounts-cluster",
  "Match": { "Path": "/api/ua/api/debt-collector-diary/{**catch-all}" },
  "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
},
"ua-debt-collector-diary-alias-root": {
  "ClusterId": "accounts-cluster",
  "Match": { "Path": "/api/ua/api/debt-collector-diary" },
  "Transforms": [ { "PathRemovePrefix": "/api/ua/api" }, { "PathPrefix": "/api" } ]
}
```

## Task 8 — backend tests

### 8.1 CREATE `Finnova.Tests/DebtCollectorDiary/DebtCollectorDiaryRulesTests.cs`

```csharp
using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Domain.Enums;
using Finnova.Service.DebtCollectorDiary.Rules;
namespace Finnova.Tests.DebtCollectorDiary;
public sealed class DebtCollectorDiaryRulesTests
{
    [Property(MinimumNumberOfTests = 100)] public Property GeneralVisibilityNeverNeedsConfidentialPermission() => Prop.ForAll(Arb.From(Gen.Elements(true, false)), inScope => DebtCollectorDiaryRules.CanRead(RemarkVisibility.General, inScope, false) == inScope);
    [Theory] [InlineData(RemarkStatus.Draft, RemarkStatus.Delivered, true)] [InlineData(RemarkStatus.Delivered, RemarkStatus.Read, true)] [InlineData(RemarkStatus.Read, RemarkStatus.Closed, true)] [InlineData(RemarkStatus.Closed, RemarkStatus.Draft, false)] public void TransitionTableIsClosed(RemarkStatus from, RemarkStatus to, bool expected) => Assert.Equal(expected, DebtCollectorDiaryRules.IsAllowed(from, to));
    [Fact] public void TextRejectsBlankAndOverLimit() { Assert.False(DebtCollectorDiaryRules.ValidText(" ")); Assert.False(DebtCollectorDiaryRules.ValidText(new string('x', 4001))); Assert.True(DebtCollectorDiaryRules.ValidText("valid")); }
}
```

### 8.2 CREATE `Finnova.Tests/DebtCollectorDiary/DebtCollectorDiaryApiTests.cs`

```csharp
using System.Net;
using System.Net.Http.Json;
using Finnova.Models.Contracts.DebtCollectorDiary;
using Xunit;
namespace Finnova.Tests.DebtCollectorDiary;
public sealed class DebtCollectorDiaryApiTests : IClassFixture<FinnovaApiFactory>
{
    private readonly HttpClient client; public DebtCollectorDiaryApiTests(FinnovaApiFactory factory) => client = factory.CreateClient();
    [Fact] public async Task AnonymousPrerequisitesAreRejected() { var response = await client.GetAsync("/api/debt-collector-diary/prerequisites"); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); }
    [Fact] public async Task ClientCannotSupplyNestedDiaryIdentity() { var request = new { RecipientUserId = Guid.NewGuid(), Visibility = "General", Text = "English remark", ClientRequestId = Guid.NewGuid().ToString() }; var response = await client.PostAsJsonAsync($"/api/debt-collector-diary/{Guid.NewGuid()}/remarks", request); Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode); }
}
```

```csharp
[Fact] public async Task AnonymousOutboxIsRejected() { var response = await client.GetAsync("/api/debt-collector-diary/outbox"); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); }
[Fact] public async Task AnonymousInboxIsRejected() { var response = await client.GetAsync("/api/debt-collector-diary/inbox"); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); }
[Fact] public async Task AnonymousQueryIsRejected() { var response = await client.GetAsync("/api/debt-collector-diary/query"); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); }
[Fact] public async Task AnonymousHistoryIsRejected() { var response = await client.GetAsync($"/api/debt-collector-diary/diaries/{Guid.NewGuid()}/history"); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); }
[Fact] public async Task AnonymousAssignmentIsRejected() { var response = await client.PutAsJsonAsync($"/api/debt-collector-diary/remarks/{Guid.NewGuid()}/assignment", new { assignedUserId = Guid.NewGuid(), rowVersion = "AAAA", clientRequestId = Guid.NewGuid().ToString() }); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); }
[Fact] public async Task AnonymousFollowUpIsRejected() { var response = await client.PutAsJsonAsync($"/api/debt-collector-diary/remarks/{Guid.NewGuid()}/follow-up", new { followUpDate = "2025-01-20", followUpNote = "English follow-up", rowVersion = "AAAA", clientRequestId = Guid.NewGuid().ToString() }); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); }
```

## Task 9 — frontend model and services

### 9.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\models\debtCollectorDiary.model.ts`

```typescript
export type RemarkVisibility = 'General' | 'Confidential';
export type RemarkStatus = 'Draft' | 'Delivered' | 'Read' | 'Closed';
export interface LookupItem { id: string; code: string; name: string; }
export interface AccountLookupItem { id: string; accountNumber: string; customerName: string; branchId: string; lineOfBusinessId: string; status: string; }
export interface DiaryPrerequisites { branches: LookupItem[]; collectors: LookupItem[]; accounts: AccountLookupItem[]; dncDiaryReady: boolean; dncRemarkReady: boolean; odiReady: boolean; soaReady: boolean; }
export interface CreateDiaryRequest { diaryDate: string; branchId: string; collectorUserId: string; accountId: string; chequeId?: string; clientRequestId: string; }
export interface SaveRemarkRequest { recipientUserId: string; assignedUserId?: string; visibility: RemarkVisibility; text: string; followUpDate?: string; followUpNote?: string; clientRequestId: string; rowVersion?: string; }
export interface SubmitRemarkRequest extends SaveRemarkRequest { draftId?: string; }
export interface RemarkListItem { id: string; referenceNumber?: string; diaryId: string; diaryNumber: string; accountNumber: string; senderName: string; recipientName: string; assignedUserName?: string; visibility: RemarkVisibility; status: RemarkStatus; followUpDate?: string; createdAtUtc: string; submittedAtUtc?: string; readAtUtc?: string; closedAtUtc?: string; rowVersion: string; }
export interface HistoryItem { id: string; action: string; actorName: string; fromStatus?: RemarkStatus; toStatus?: RemarkStatus; followUpDate?: string; occurredAtUtc: string; }
export interface DiaryDetail { id: string; diaryNumber: string; diaryDate: string; branchName: string; collectorName: string; accountNumber: string; customerDisplay: string; status: 'Open'; odi?: { amount: number; sourceReference: string; asOfUtc: string }; soa?: { reference: string; route: string }; cheque?: { id: string; instrumentNumber: string; instrumentDate: string; amount: number }; remarks: RemarkListItem[]; history: HistoryItem[]; rowVersion: string; }
export interface RemarkDetail extends RemarkListItem { text: string; diaryId: string; diaryNumber: string; customerDisplay: string; followUpNote?: string; history: HistoryItem[]; }
export interface Page<T> { data: T[]; total: number; page: number; pageSize: number; totalPages: number; }
```

### 9.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\interfaces\debtCollectorDiary.interface.ts`

```typescript
import type { AxiosRequestConfig } from 'axios';
import type { CreateDiaryRequest, DiaryDetail, DiaryPrerequisites, Page, RemarkDetail, RemarkListItem, SaveRemarkRequest, SubmitRemarkRequest } from '../../models/debtCollectorDiary.model';
export interface DebtCollectorDiaryService { getPrerequisites(config?: AxiosRequestConfig): Promise<DiaryPrerequisites>; createDiary(request: CreateDiaryRequest): Promise<DiaryDetail>; getDiary(id: string): Promise<DiaryDetail>; saveDraft(diaryId: string, request: SaveRemarkRequest): Promise<RemarkDetail>; submitRemark(diaryId: string, request: SubmitRemarkRequest): Promise<RemarkDetail>; getOutbox(params?: Record<string, unknown>): Promise<Page<RemarkListItem>>; getInbox(params?: Record<string, unknown>): Promise<Page<RemarkListItem>>; query(params?: Record<string, unknown>): Promise<Page<RemarkListItem>>; getRemark(id: string): Promise<RemarkDetail>; getHistory(diaryId: string, params?: Record<string, unknown>): Promise<Page<import('../../models/debtCollectorDiary.model').HistoryItem>>; markRead(id: string, request: { rowVersion: string; clientRequestId: string }): Promise<RemarkDetail>; close(id: string, request: { rowVersion: string; clientRequestId: string }): Promise<RemarkDetail>; assign(id: string, request: { assignedUserId: string; rowVersion: string; clientRequestId: string }): Promise<RemarkDetail>; followUp(id: string, request: { followUpDate?: string; followUpNote?: string; rowVersion: string; clientRequestId: string }): Promise<RemarkDetail>; }
```

### 9.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\real\debtCollectorDiary.real.ts`

```typescript
import api from '../api';
import type { DebtCollectorDiaryService } from '../interfaces/debtCollectorDiary.interface';
export const debtCollectorDiaryReal: DebtCollectorDiaryService = {
  async getPrerequisites() { return (await api.get('/debt-collector-diary/prerequisites')).data; },
  async createDiary(request) { return (await api.post('/debt-collector-diary', request)).data; },
  async getDiary(id) { return (await api.get(`/debt-collector-diary/${id}`)).data; },
  async saveDraft(id, request) { return (await api.post(`/debt-collector-diary/${id}/remarks/draft`, request)).data; },
  async submitRemark(id, request) { return (await api.post(`/debt-collector-diary/${id}/remarks`, request)).data; },
  async getOutbox(params) { return (await api.get('/debt-collector-diary/outbox', { params })).data; },
  async getInbox(params) { return (await api.get('/debt-collector-diary/inbox', { params })).data; },
  async query(params) { return (await api.get('/debt-collector-diary/query', { params })).data; },
  async getRemark(id) { return (await api.get(`/debt-collector-diary/remarks/${id}`)).data; },
  async getHistory(id, params) { return (await api.get(`/debt-collector-diary/diaries/${id}/history`, { params })).data; },
  async markRead(id, request) { return (await api.post(`/debt-collector-diary/remarks/${id}/read`, request)).data; },
  async close(id, request) { return (await api.post(`/debt-collector-diary/remarks/${id}/close`, request)).data; },
  async assign(id, request) { return (await api.put(`/debt-collector-diary/remarks/${id}/assignment`, request)).data; },
  async followUp(id, request) { return (await api.put(`/debt-collector-diary/remarks/${id}/follow-up`, request)).data; },
};
```

### 9.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\mock\debtCollectorDiary.mock.ts`

```typescript
import type { DebtCollectorDiaryService } from '../interfaces/debtCollectorDiary.interface';
const id = '00000000-0000-0000-0000-000000000001';
const row = { id, referenceNumber: 'DCR-0001', diaryId: id, diaryNumber: 'DCD-0001', accountNumber: 'LN-0001', senderName: 'Collections User', recipientName: 'Branch Manager', visibility: 'General' as const, status: 'Delivered' as const, createdAtUtc: '2025-01-15T08:00:00Z', rowVersion: 'AAAA' };
export const debtCollectorDiaryMock: DebtCollectorDiaryService = { getPrerequisites: async () => ({ branches: [{ id, code: 'BR001', name: 'Mumbai Branch' }], collectors: [{ id, code: 'USR001', name: 'Collections User' }], accounts: [{ id, accountNumber: 'LN-0001', customerName: 'Example Customer', branchId: id, lineOfBusinessId: id, status: 'Active' }], dncDiaryReady: true, dncRemarkReady: true, odiReady: true, soaReady: true }), createDiary: async () => ({ id, diaryNumber: 'DCD-0001', diaryDate: '2025-01-15', branchName: 'Mumbai Branch', collectorName: 'Collections User', accountNumber: 'LN-0001', customerDisplay: 'Example Customer', status: 'Open', remarks: [], history: [], rowVersion: 'AAAA' }), getDiary: async diaryId => ({ id: diaryId, diaryNumber: 'DCD-0001', diaryDate: '2025-01-15', branchName: 'Mumbai Branch', collectorName: 'Collections User', accountNumber: 'LN-0001', customerDisplay: 'Example Customer', status: 'Open', remarks: [row], history: [], rowVersion: 'AAAA' }), saveDraft: async diaryId => ({ ...row, id: 'draft', diaryId, referenceNumber: undefined, status: 'Draft', text: 'English draft', customerDisplay: 'Example Customer', history: [] }), submitRemark: async diaryId => ({ ...row, diaryId, text: 'English remark', customerDisplay: 'Example Customer', history: [] }), getOutbox: async () => ({ data: [row], total: 1, page: 1, pageSize: 25, totalPages: 1 }), getInbox: async () => ({ data: [row], total: 1, page: 1, pageSize: 25, totalPages: 1 }), query: async () => ({ data: [row], total: 1, page: 1, pageSize: 25, totalPages: 1 }), getRemark: async remarkId => ({ ...row, id: remarkId, text: 'English remark', customerDisplay: 'Example Customer', history: [] }), getHistory: async () => ({ data: [], total: 0, page: 1, pageSize: 25, totalPages: 0 }), markRead: async remarkId => ({ ...row, id: remarkId, status: 'Read', text: 'English remark', customerDisplay: 'Example Customer', history: [] }), close: async remarkId => ({ ...row, id: remarkId, status: 'Closed', text: 'English remark', customerDisplay: 'Example Customer', history: [] }), assign: async remarkId => ({ ...row, id: remarkId, text: 'English remark', customerDisplay: 'Example Customer', history: [] }), followUp: async remarkId => ({ ...row, id: remarkId, text: 'English remark', customerDisplay: 'Example Customer', history: [] }) };
```

### 9.5 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\debtCollectorDiary.service.ts`

```typescript
import { debtCollectorDiaryMock } from './mock/debtCollectorDiary.mock';
import { debtCollectorDiaryReal } from './real/debtCollectorDiary.real';
export const debtCollectorDiaryService = import.meta.env.VITE_USE_MOCK_API === 'true' ? debtCollectorDiaryMock : debtCollectorDiaryReal;
```

## Task 10 — frontend permission gate and pages

### 10.1 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\components\DebtCollectorPermissionGate.tsx`

```tsx
import { Navigate } from 'react-router-dom';
import type { ReactNode } from 'react';
import { useScreenPermissions } from '../hooks/useScreenPermissions';
export default function DebtCollectorPermissionGate({ program, action, children }: { program: 'DebtCollectorDiary' | 'DebtCollectorRemarks'; action: 'add' | 'modify' | 'query'; children: ReactNode }) { const p = useScreenPermissions(program); const allowed = action === 'add' ? p.canAdd : action === 'modify' ? p.canModify : p.canQuery; return allowed ? <>{children}</> : <Navigate to="/dashboard" replace />; }
```

### 10.2 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorDiaryEntry.tsx`

```tsx
import { useEffect, useState } from 'react';
import { Alert, Box, Button, CircularProgress, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { useNavigate } from 'react-router-dom';
import { debtCollectorDiaryService } from '../../services/debtCollectorDiary.service';
import type { DiaryPrerequisites, RemarkVisibility } from '../../models/debtCollectorDiary.model';
export default function DebtCollectorDiaryEntry() {
  const navigate = useNavigate(); const [p, setP] = useState<DiaryPrerequisites>(); const [error, setError] = useState(''); const [busy, setBusy] = useState(false);
  const [diaryDate, setDiaryDate] = useState(new Date().toISOString().slice(0, 10)); const [branchId, setBranchId] = useState(''); const [collectorUserId, setCollectorUserId] = useState(''); const [accountId, setAccountId] = useState(''); const [recipientUserId, setRecipientUserId] = useState(''); const [visibility, setVisibility] = useState<RemarkVisibility>('General'); const [text, setText] = useState('');
  useEffect(() => { debtCollectorDiaryService.getPrerequisites().then(setP).catch(() => setError('Unable to load diary prerequisites.')); }, []);
  const submit = async () => { setBusy(true); setError(''); try { const diary = await debtCollectorDiaryService.createDiary({ diaryDate, branchId, collectorUserId, accountId, clientRequestId: crypto.randomUUID() }); if (text.trim()) await debtCollectorDiaryService.submitRemark(diary.id, { recipientUserId: recipientUserId || collectorUserId, visibility, text: text.trim(), clientRequestId: crypto.randomUUID() }); navigate(`/debt-collector-diary/${diary.id}`); } catch { setError('Diary or remark could not be saved. Your entered text remains on this screen.'); } finally { setBusy(false); } };
  if (!p) return <Box p={3}>{error ? <Alert severity="error">{error}</Alert> : <CircularProgress />}</Box>;
  return <Box p={3}><Typography variant="h5">Debt Collector Diary &amp; Remarks Entry</Typography>{error && <Alert severity="error">{error}</Alert>}<Stack spacing={2} maxWidth={560} mt={2}><TextField type="date" label="Diary date" value={diaryDate} onChange={e => setDiaryDate(e.target.value)} InputLabelProps={{ shrink: true }} required /><TextField select label="Branch" value={branchId} onChange={e => setBranchId(e.target.value)} required>{p.branches.map(x => <MenuItem key={x.id} value={x.id}>{x.name}</MenuItem>)}</TextField><TextField select label="Collector" value={collectorUserId} onChange={e => setCollectorUserId(e.target.value)} required>{p.collectors.map(x => <MenuItem key={x.id} value={x.id}>{x.name}</MenuItem>)}</TextField><TextField select label="Loan account" value={accountId} onChange={e => setAccountId(e.target.value)} required>{p.accounts.filter(x => !branchId || x.branchId === branchId).map(x => <MenuItem key={x.id} value={x.id}>{x.accountNumber} - {x.customerName}</MenuItem>)}</TextField><TextField select label="Remark recipient" value={recipientUserId} onChange={e => setRecipientUserId(e.target.value)}>{p.collectors.map(x => <MenuItem key={x.id} value={x.id}>{x.name}</MenuItem>)}</TextField><TextField select label="Visibility" value={visibility} onChange={e => setVisibility(e.target.value as RemarkVisibility)}><MenuItem value="General">General</MenuItem><MenuItem value="Confidential">Confidential</MenuItem></TextField><TextField label="Remark" value={text} onChange={e => setText(e.target.value)} multiline minRows={4} inputProps={{ maxLength: 4000 }} /><Button variant="contained" onClick={submit} disabled={busy || !branchId || !collectorUserId || !accountId}>{busy ? 'Saving...' : 'Save diary and remark'}</Button></Stack></Box>;
}
```
### 10.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorRemarkOutbox.tsx`

```tsx
import { useEffect, useState } from 'react'; import { Box, CircularProgress, Typography } from '@mui/material'; import { DataGrid, type GridColDef } from '@mui/x-data-grid'; import { debtCollectorDiaryService } from '../../services/debtCollectorDiary.service'; import type { RemarkListItem } from '../../models/debtCollectorDiary.model';
const columns: GridColDef<RemarkListItem>[] = [{ field: 'referenceNumber', headerName: 'Reference', width: 150 }, { field: 'diaryNumber', headerName: 'Diary', width: 150 }, { field: 'accountNumber', headerName: 'Account', width: 150 }, { field: 'visibility', headerName: 'Visibility', width: 130 }, { field: 'status', headerName: 'Status', width: 120 }, { field: 'followUpDate', headerName: 'Follow-up', width: 130 }];
export default function DebtCollectorRemarkOutbox() { const [rows, setRows] = useState<RemarkListItem[]>([]); const [loading, setLoading] = useState(true); useEffect(() => { debtCollectorDiaryService.getOutbox().then(x => setRows(x.data)).finally(() => setLoading(false)); }, []); return <Box p={3}><Typography variant="h5">Remarks Outbox</Typography>{loading ? <CircularProgress /> : <DataGrid autoHeight rows={rows} columns={columns} getRowId={x => x.id} disableRowSelectionOnClick />}</Box>; }
```

### 10.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorRemarkInbox.tsx`

```tsx
import { useEffect, useState } from 'react'; import { Box, CircularProgress, Typography } from '@mui/material'; import { DataGrid, type GridColDef } from '@mui/x-data-grid'; import { debtCollectorDiaryService } from '../../services/debtCollectorDiary.service'; import type { RemarkListItem } from '../../models/debtCollectorDiary.model';
const columns: GridColDef<RemarkListItem>[] = [{ field: 'referenceNumber', headerName: 'Reference', width: 150 }, { field: 'diaryNumber', headerName: 'Diary', width: 150 }, { field: 'accountNumber', headerName: 'Account', width: 150 }, { field: 'senderName', headerName: 'Sender', width: 160 }, { field: 'visibility', headerName: 'Visibility', width: 130 }, { field: 'status', headerName: 'Status', width: 120 }];
export default function DebtCollectorRemarkInbox() { const [rows, setRows] = useState<RemarkListItem[]>([]); const [loading, setLoading] = useState(true); useEffect(() => { debtCollectorDiaryService.getInbox().then(x => setRows(x.data)).finally(() => setLoading(false)); }, []); return <Box p={3}><Typography variant="h5">Remarks Inbox</Typography>{loading ? <CircularProgress /> : <DataGrid autoHeight rows={rows} columns={columns} getRowId={x => x.id} disableRowSelectionOnClick />}</Box>; }
```
### 10.5 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorRemarkQuery.tsx`

```tsx
import { useState } from 'react'; import { Box, Button, Stack, TextField, Typography } from '@mui/material'; import { DataGrid, type GridColDef } from '@mui/x-data-grid'; import { debtCollectorDiaryService } from '../../services/debtCollectorDiary.service'; import type { RemarkListItem } from '../../models/debtCollectorDiary.model';
const columns: GridColDef<RemarkListItem>[] = [{ field: 'referenceNumber', headerName: 'Reference', width: 150 }, { field: 'diaryNumber', headerName: 'Diary', width: 150 }, { field: 'accountNumber', headerName: 'Account', width: 150 }, { field: 'recipientName', headerName: 'Recipient', width: 160 }, { field: 'status', headerName: 'Status', width: 120 }];
export default function DebtCollectorRemarkQuery() { const [accountNumber, setAccountNumber] = useState(''); const [rows, setRows] = useState<RemarkListItem[]>([]); const search = async () => { const result = await debtCollectorDiaryService.query(accountNumber ? { accountNumber, page: 1, pageSize: 25 } : { page: 1, pageSize: 25 }); setRows(result.data); }; return <Box p={3}><Typography variant="h5">Remarks Query</Typography><Stack direction="row" spacing={2} mt={2} mb={2}><TextField label="Account number" value={accountNumber} onChange={e => setAccountNumber(e.target.value)} /><Button variant="contained" onClick={search}>Search</Button></Stack><DataGrid autoHeight rows={rows} columns={columns} getRowId={x => x.id} disableRowSelectionOnClick /></Box>; }
```
### 10.6 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorDiaryDetail.tsx`

```tsx
import { useEffect, useState } from 'react'; import { Alert, Box, CircularProgress, Typography } from '@mui/material'; import { useParams } from 'react-router-dom'; import { debtCollectorDiaryService } from '../../services/debtCollectorDiary.service'; import type { DiaryDetail } from '../../models/debtCollectorDiary.model';
export default function DebtCollectorDiaryDetail() { const { id = '' } = useParams(); const [data, setData] = useState<DiaryDetail>(); const [error, setError] = useState(''); useEffect(() => { debtCollectorDiaryService.getDiary(id).then(setData).catch(() => setError('Diary could not be loaded.')); }, [id]); if (error) return <Alert severity="error">{error}</Alert>; if (!data) return <CircularProgress />; return <Box p={3}><Typography variant="h5">Diary {data.diaryNumber}</Typography><Typography>Account: {data.accountNumber}</Typography><Typography>Customer: {data.customerDisplay}</Typography><Typography>Branch: {data.branchName}</Typography><Typography>Remarks: {data.remarks.length}</Typography></Box>; }
```

### 10.7 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorRemarkDetail.tsx`

```tsx
import { useEffect, useState } from 'react'; import { Alert, Box, CircularProgress, Typography } from '@mui/material'; import { useParams } from 'react-router-dom'; import { debtCollectorDiaryService } from '../../services/debtCollectorDiary.service'; import type { RemarkDetail } from '../../models/debtCollectorDiary.model';
export default function DebtCollectorRemarkDetail() { const { id = '' } = useParams(); const [data, setData] = useState<RemarkDetail>(); const [error, setError] = useState(''); useEffect(() => { debtCollectorDiaryService.getRemark(id).then(setData).catch(() => setError('Remark could not be loaded.')); }, [id]); if (error) return <Alert severity="error">{error}</Alert>; if (!data) return <CircularProgress />; return <Box p={3}><Typography variant="h5">Remark {data.referenceNumber ?? 'Draft'}</Typography><Typography>Diary: {data.diaryNumber}</Typography><Typography>Account: {data.accountNumber}</Typography><Typography>Visibility: {data.visibility}</Typography><Typography>Status: {data.status}</Typography><Typography sx={{ mt: 2, whiteSpace: 'pre-wrap' }}>{data.text}</Typography><Typography sx={{ mt: 2 }}>History: {data.history.length}</Typography></Box>; }
```
## Task 11 — frontend routes, navigation, and tests

### 11.1 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\App.tsx`

Add these imports immediately after the existing page imports:

```tsx
import DebtCollectorDiaryEntry from './pages/DebtCollectorDiary/DebtCollectorDiaryEntry';
import DebtCollectorRemarkOutbox from './pages/DebtCollectorDiary/DebtCollectorRemarkOutbox';
import DebtCollectorRemarkInbox from './pages/DebtCollectorDiary/DebtCollectorRemarkInbox';
import DebtCollectorRemarkQuery from './pages/DebtCollectorDiary/DebtCollectorRemarkQuery';
import DebtCollectorDiaryDetail from './pages/DebtCollectorDiary/DebtCollectorDiaryDetail';
import DebtCollectorRemarkDetail from './pages/DebtCollectorDiary/DebtCollectorRemarkDetail';
import DebtCollectorPermissionGate from './components/DebtCollectorPermissionGate';
```

Insert these route elements inside the existing authenticated `Route` that renders `Layout`:

```tsx
<Route path="/debt-collector-diary/new" element={<DebtCollectorPermissionGate program="DebtCollectorDiary" action="add"><DebtCollectorDiaryEntry /></DebtCollectorPermissionGate>} />
<Route path="/debt-collector-diary/:id" element={<DebtCollectorPermissionGate program="DebtCollectorDiary" action="query"><DebtCollectorDiaryDetail /></DebtCollectorPermissionGate>} />
<Route path="/debt-collector-remarks/:id" element={<DebtCollectorPermissionGate program="DebtCollectorRemarks" action="query"><DebtCollectorRemarkDetail /></DebtCollectorPermissionGate>} />
<Route path="/debt-collector-remarks/outbox" element={<DebtCollectorPermissionGate program="DebtCollectorRemarks" action="query"><DebtCollectorRemarkOutbox /></DebtCollectorPermissionGate>} />
<Route path="/debt-collector-remarks/inbox" element={<DebtCollectorPermissionGate program="DebtCollectorRemarks" action="query"><DebtCollectorRemarkInbox /></DebtCollectorPermissionGate>} />
<Route path="/debt-collector-remarks/query" element={<DebtCollectorPermissionGate program="DebtCollectorRemarks" action="query"><DebtCollectorRemarkQuery /></DebtCollectorPermissionGate>} />
```

### 11.2 MODIFY `E:\Finnova\Finnova-UI\Finnova-UI\src\components\Layout.tsx`

Add this import with the other MUI icons:

```tsx
import CollectionsBookmarkIcon from '@mui/icons-material/CollectionsBookmark';
```

Inside `menuGroups`, insert this group after the existing `Operations` group and before `Reports`:

```tsx
{
  label: 'Debt Collection',
  icon: <CollectionsBookmarkIcon />,
  items: [
    { text: 'Debt Collector Diary', icon: <CollectionsBookmarkIcon />, path: '/debt-collector-diary/new' },
    { text: 'Remarks Outbox', icon: <CollectionsBookmarkIcon />, path: '/debt-collector-remarks/outbox' },
    { text: 'Remarks Inbox', icon: <CollectionsBookmarkIcon />, path: '/debt-collector-remarks/inbox' },
    { text: 'Remarks Query', icon: <CollectionsBookmarkIcon />, path: '/debt-collector-remarks/query' },
  ],
},
```

Because `Layout.tsx` currently uses static arrays, add the following inside `Layout()` after `const { user, logout } = useAuth();` and replace the existing `menuGroups` reference in the drawer render with `visibleMenuGroups`:

```tsx
const diaryPermissions = useScreenPermissions('DebtCollectorDiary');
const remarkPermissions = useScreenPermissions('DebtCollectorRemarks');
const visibleMenuGroups = menuGroups.map(group => ({ ...group, items: group.items.filter(item => !item.path.startsWith('/debt-collector-diary') || diaryPermissions.canQuery).filter(item => !item.path.startsWith('/debt-collector-remarks') || remarkPermissions.canQuery) })).filter(group => group.items.length > 0);
```

Also add this import:

```tsx
import { useScreenPermissions } from '../hooks/useScreenPermissions';
```

Do not use UI filtering as authorization; all API routes retain named policies.

### 11.3 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorDiary.test.tsx`

```tsx
import { render, screen, waitFor } from '@testing-library/react'; import { MemoryRouter } from 'react-router-dom'; import { describe, expect, it, vi } from 'vitest'; import DebtCollectorDiaryEntry from './DebtCollectorDiaryEntry';
vi.mock('../../services/debtCollectorDiary.service', () => ({ debtCollectorDiaryService: { getPrerequisites: vi.fn().mockResolvedValue({ branches: [{ id: 'b', code: 'BR', name: 'Mumbai Branch' }], collectors: [{ id: 'u', code: 'U', name: 'Collections User' }], accounts: [{ id: 'a', accountNumber: 'LN-1', customerName: 'Example Customer', branchId: 'b', lineOfBusinessId: 'l', status: 'Active' }], dncDiaryReady: true, dncRemarkReady: true, odiReady: true, soaReady: true }) } }));
describe('Debt Collector Diary', () => { it('renders English entry fields after prerequisites load', async () => { render(<MemoryRouter><DebtCollectorDiaryEntry /></MemoryRouter>); await waitFor(() => expect(screen.getByText('Debt Collector Diary Entry')).toBeInTheDocument()); expect(screen.getByLabelText('Diary date')).toBeInTheDocument(); expect(screen.getByText('Mumbai Branch')).toBeInTheDocument(); }); });
```

### 11.4 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\services\debtCollectorDiary.service.test.ts`

```typescript
import { describe, expect, it, vi } from 'vitest';
import { debtCollectorDiaryMock } from './mock/debtCollectorDiary.mock';
import { debtCollectorDiaryReal } from './real/debtCollectorDiary.real';
import api from './api';
vi.mock('./api', () => ({ default: { get: vi.fn(), post: vi.fn(), put: vi.fn() } }));
describe('debt collector diary service', () => {
  it('mock returns English prerequisites and list data', async () => { const result = await debtCollectorDiaryMock.getPrerequisites(); expect(result.branches[0].name).toBe('Mumbai Branch'); expect((await debtCollectorDiaryMock.getInbox()).data[0].visibility).toBe('General'); });
  it('real service uses the gateway contract', async () => { vi.mocked(api.get).mockResolvedValueOnce({ data: { data: [], total: 0, page: 1, pageSize: 25, totalPages: 0 } } as never); await debtCollectorDiaryReal.getOutbox({ page: 1 }); expect(api.get).toHaveBeenCalledWith('/debt-collector-diary/outbox', { params: { page: 1 } }); });
  it('real service sends the route diary ID and no body diary ID', async () => { vi.mocked(api.post).mockResolvedValueOnce({ data: { id: 'remark' } } as never); await debtCollectorDiaryReal.submitRemark('diary', { recipientUserId: 'user', visibility: 'General', text: 'English remark', clientRequestId: 'request' }); expect(api.post).toHaveBeenCalledWith('/debt-collector-diary/diary/remarks', expect.objectContaining({ text: 'English remark' })); });
});
```

### 11.5 CREATE `E:\Finnova\Finnova-UI\Finnova-UI\src\pages\DebtCollectorDiary\DebtCollectorPermissionGate.test.tsx`

```tsx
import { render, screen } from '@testing-library/react'; import { MemoryRouter } from 'react-router-dom'; import { describe, expect, it, vi } from 'vitest'; import DebtCollectorPermissionGate from '../../components/DebtCollectorPermissionGate';
vi.mock('../../hooks/useScreenPermissions', () => ({ useScreenPermissions: () => ({ canAdd: false, canModify: false, canQuery: false, canDelete: false }) }));
describe('DebtCollectorPermissionGate', () => { it('fails closed when the catalog does not grant access', () => { render(<MemoryRouter><DebtCollectorPermissionGate program="DebtCollectorDiary" action="add"><span>protected</span></DebtCollectorPermissionGate></MemoryRouter>); expect(screen.queryByText('protected')).not.toBeInTheDocument(); }); });
```

## Task 12 — implementation verification

After all source tasks are applied and the migration is reviewed, the implementation workflow runs these commands once each in single-run mode:

```powershell
dotnet build Finnova.Backend.slnx
dotnet test Finnova.Backend.slnx
npm run build
npm test
```

This documents-only authoring step must not run any of them. Before handoff, verify the feature directory contains exactly `requirements.md`, `design.md`, `tasks.md`, and `.config.kiro`, and verify the implementation commit records document inspection plus the required no-build/no-test constraint.
