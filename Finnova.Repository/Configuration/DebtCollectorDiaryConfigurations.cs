using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public class DebtCollectorDiaryConfiguration : IEntityTypeConfiguration<DebtCollectorDiary>
{
    public void Configure(EntityTypeBuilder<DebtCollectorDiary> b)
    {
        b.ToTable("debt_collector_diaries");
        b.HasKey(x => x.Id);
        b.Property(x => x.DiaryNumber).IsRequired().HasMaxLength(100);
        b.Property(x => x.AccountNumber).IsRequired().HasMaxLength(100);
        b.Property(x => x.CustomerName).IsRequired().HasMaxLength(300);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.DiaryNumber).IsUnique();
        b.HasIndex(x => x.AccountId).IsUnique();
        b.HasIndex(x => x.AccountNumber);
    }
}

public class DebtCollectorRemarkConfiguration : IEntityTypeConfiguration<DebtCollectorRemark>
{
    public void Configure(EntityTypeBuilder<DebtCollectorRemark> b)
    {
        b.ToTable("debt_collector_remarks");
        b.HasKey(x => x.Id);
        b.Property(x => x.ReferenceNumber).IsRequired().HasMaxLength(110);
        b.Property(x => x.RemarkType).IsRequired().HasMaxLength(30);
        b.Property(x => x.RemarkSubType).IsRequired().HasMaxLength(30);
        b.Property(x => x.Comments).IsRequired().HasMaxLength(500);
        b.Property(x => x.ActionType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.TaskStatus).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ChequeNumber).HasMaxLength(20);
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        b.HasOne(x => x.Diary).WithMany(d => d.Remarks).HasForeignKey(x => x.DiaryId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.ReferenceNumber).IsUnique();
        b.HasIndex(x => new { x.DiaryId, x.Sequence }).IsUnique();
        // Idempotency keys are optional: filter explicitly so many NULL keys can coexist.
        b.HasIndex(x => new { x.SenderUserId, x.IdempotencyKey }).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL");
        b.HasIndex(x => new { x.AssignedUserId, x.TaskStatus, x.NextActionDate });
        b.HasIndex(x => new { x.SenderUserId, x.CreatedAtUtc });
        b.HasIndex(x => x.AccountId);
    }
}

public class DebtCollectorRemarkEventConfiguration : IEntityTypeConfiguration<DebtCollectorRemarkEvent>
{
    public void Configure(EntityTypeBuilder<DebtCollectorRemarkEvent> b)
    {
        b.ToTable("debt_collector_remark_events");
        b.HasKey(x => x.Id);
        b.Property(x => x.EventType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasIndex(x => new { x.RemarkId, x.OccurredAtUtc });
        b.HasIndex(x => x.DiaryId);
    }
}
