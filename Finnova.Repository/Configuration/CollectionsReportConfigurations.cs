using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public class OdSnapshotConfiguration : IEntityTypeConfiguration<OdSnapshot>
{
    public void Configure(EntityTypeBuilder<OdSnapshot> b)
    {
        b.ToTable("collections_od_snapshots");
        b.HasKey(x => x.Id);
        b.Property(x => x.DemandSourceKey).IsRequired().HasMaxLength(64);
        b.Property(x => x.TotalOverdue).HasColumnType("decimal(19,2)");
        b.Property(x => x.BuiltBy).IsRequired().HasMaxLength(100);
        b.HasIndex(x => new { x.LineOfBusinessId, x.PeriodYear, x.PeriodMonth }).IsUnique();
        b.HasIndex(x => new { x.LineOfBusinessId, x.AsOfDate });
    }
}

public class OdSnapshotRowConfiguration : IEntityTypeConfiguration<OdSnapshotRow>
{
    public void Configure(EntityTypeBuilder<OdSnapshotRow> b)
    {
        b.ToTable("collections_od_snapshot_rows");
        b.HasKey(x => x.Id);
        b.Property(x => x.AccountNumber).IsRequired().HasMaxLength(200);
        b.Property(x => x.CustomerName).IsRequired().HasMaxLength(200);
        foreach (var p in new[] { nameof(OdSnapshotRow.CurrentDue), nameof(OdSnapshotRow.OverdueAmount), nameof(OdSnapshotRow.Odi), nameof(OdSnapshotRow.OtherCharges) })
            b.Property<decimal>(p).HasColumnType("decimal(19,2)");
        b.HasIndex(x => new { x.SnapshotId, x.BranchId });
        b.HasIndex(x => x.AccountId);
        b.HasOne<OdSnapshot>().WithMany().HasForeignKey(x => x.SnapshotId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ChequeReturnEventConfiguration : IEntityTypeConfiguration<ChequeReturnEvent>
{
    public void Configure(EntityTypeBuilder<ChequeReturnEvent> b)
    {
        b.ToTable("cheque_return_events");
        b.HasKey(x => x.Id);
        b.Property(x => x.ReceiptDocNo).IsRequired().HasMaxLength(100);
        b.Property(x => x.AccountNumber).IsRequired().HasMaxLength(100);
        b.Property(x => x.CustomerCode).IsRequired().HasMaxLength(20);
        b.Property(x => x.CustomerName).IsRequired().HasMaxLength(300);
        b.Property(x => x.InstrumentNo).IsRequired().HasMaxLength(20);
        b.Property(x => x.DraweeBankName).IsRequired().HasMaxLength(200);
        b.Property(x => x.Amount).HasColumnType("decimal(19,2)");
        b.Property(x => x.ReasonCode).IsRequired().HasMaxLength(30);
        b.Property(x => x.Remarks).HasMaxLength(300);
        b.Property(x => x.RecordedBy).IsRequired().HasMaxLength(100);
        b.HasIndex(x => new { x.ReceiptId, x.ReturnDate }).IsUnique();
        b.HasIndex(x => new { x.ReturnDate, x.LineOfBusinessId, x.BranchId });
        b.HasIndex(x => new { x.AccountId, x.InstrumentNo, x.DraweeBankId });
        b.HasOne<Receipt>().WithMany().HasForeignKey(x => x.ReceiptId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ReportScheduleConfiguration : IEntityTypeConfiguration<ReportSchedule>
{
    public void Configure(EntityTypeBuilder<ReportSchedule> b)
    {
        b.ToTable("report_schedules");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(100);
        b.Property(x => x.ReportKey).IsRequired().HasMaxLength(40);
        b.Property(x => x.FiltersJson).IsRequired().HasMaxLength(1000);
        b.Property(x => x.DatePreset).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.LastStatus).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CreatedBy).IsRequired().HasMaxLength(100);
        b.Property(x => x.UpdatedBy).IsRequired().HasMaxLength(100);
        b.HasIndex(x => x.Name).IsUnique();
        b.HasIndex(x => new { x.IsActive, x.NextRunUtc });
    }
}

public class ReportScheduleRunConfiguration : IEntityTypeConfiguration<ReportScheduleRun>
{
    public void Configure(EntityTypeBuilder<ReportScheduleRun> b)
    {
        b.ToTable("report_schedule_runs");
        b.HasKey(x => x.Id);
        b.Property(x => x.Trigger).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.Formats).IsRequired().HasMaxLength(40);
        b.Property(x => x.FailureReason).HasMaxLength(300);
        b.Property(x => x.Actor).IsRequired().HasMaxLength(100);
        b.HasIndex(x => new { x.ScheduleId, x.ScheduledForUtc }).IsUnique();
        b.HasIndex(x => new { x.ScheduleId, x.StartedAtUtc });
        b.HasOne<ReportSchedule>().WithMany().HasForeignKey(x => x.ScheduleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ReportScheduleRunFileConfiguration : IEntityTypeConfiguration<ReportScheduleRunFile>
{
    public void Configure(EntityTypeBuilder<ReportScheduleRunFile> b)
    {
        b.ToTable("report_schedule_run_files");
        b.HasKey(x => x.Id);
        b.Property(x => x.Format).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.FileName).IsRequired().HasMaxLength(200);
        b.Property(x => x.ContentType).IsRequired().HasMaxLength(100);
        b.Property(x => x.Content).IsRequired();
        b.HasIndex(x => new { x.RunId, x.Format }).IsUnique();
        b.HasOne<ReportScheduleRun>().WithMany().HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Cascade);
    }
}
