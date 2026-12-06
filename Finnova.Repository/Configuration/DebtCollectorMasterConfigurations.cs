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
        b.HasIndex(x => new { x.CollectorId, x.LineOfBusinessId, x.Period }).IsUnique().HasFilter(null);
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
