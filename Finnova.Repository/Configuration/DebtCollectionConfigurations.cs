using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public class DebtCollectorAllocationRuleConfiguration : IEntityTypeConfiguration<DebtCollectorAllocationRule>
{
    public void Configure(EntityTypeBuilder<DebtCollectorAllocationRule> b)
    {
        b.ToTable("debt_collector_allocation_rules");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).IsRequired().HasMaxLength(30);
        b.Property(x => x.DaySlabCode).IsRequired().HasMaxLength(20);
        b.Property(x => x.CreatedBy).IsRequired().HasMaxLength(100);
        b.Property(x => x.UpdatedBy).IsRequired().HasMaxLength(100);
        b.HasIndex(x => x.Code).IsUnique();
        // Same collector + same criteria is a duplicate. SQL Server treats NULLs as equal in a unique index.
        b.HasIndex(x => new { x.DebtCollectorId, x.DaySlabCode, x.Severity, x.LineOfBusinessId, x.BranchId, x.RegionId }).IsUnique().HasFilter(null);   // NULL = any, so NULLs must compare equal
        b.HasIndex(x => new { x.DaySlabCode, x.IsActive });
    }
}

public class DebtCollectorRuleAuditEntryConfiguration : IEntityTypeConfiguration<DebtCollectorRuleAuditEntry>
{
    public void Configure(EntityTypeBuilder<DebtCollectorRuleAuditEntry> b)
    {
        b.ToTable("debt_collector_rule_audit");
        b.HasKey(x => x.Id);
        b.Property(x => x.OldValues).HasMaxLength(2000);
        b.Property(x => x.NewValues).HasMaxLength(2000);
        b.Property(x => x.Summary).IsRequired().HasMaxLength(300);
        b.Property(x => x.ChangedBy).IsRequired().HasMaxLength(100);
        b.HasIndex(x => new { x.RuleId, x.ChangedAtUtc });
    }
}

public class DebtCollectorAssignmentConfiguration : IEntityTypeConfiguration<DebtCollectorAssignment>
{
    public void Configure(EntityTypeBuilder<DebtCollectorAssignment> b)
    {
        b.ToTable("debt_collector_assignments");
        b.HasKey(x => x.Id);
        b.Property(x => x.DaySlabCode).IsRequired().HasMaxLength(20);
        b.Property(x => x.OverdueAmount).HasColumnType("decimal(19,2)");
        b.Property(x => x.AssignedBy).IsRequired().HasMaxLength(100);
        // At most one Active assignment per account (Status 0 = Active).
        b.HasIndex(x => x.AccountId).IsUnique().HasFilter("[Status] = 0");
        b.HasIndex(x => new { x.DebtCollectorId, x.Status });
        b.HasIndex(x => new { x.LineOfBusinessId, x.BranchId, x.Status });
    }
}

public class DebtCollectorAssignmentHistoryConfiguration : IEntityTypeConfiguration<DebtCollectorAssignmentHistory>
{
    public void Configure(EntityTypeBuilder<DebtCollectorAssignmentHistory> b)
    {
        b.ToTable("debt_collector_assignment_history");
        b.HasKey(x => x.Id);
        b.Property(x => x.ReasonCode).IsRequired().HasMaxLength(40);
        b.Property(x => x.Remarks).HasMaxLength(500);
        b.Property(x => x.ActorId).IsRequired().HasMaxLength(100);
        b.Property(x => x.DaySlabCode).HasMaxLength(20);
        b.HasIndex(x => new { x.AccountId, x.OccurredAtUtc });
        b.HasIndex(x => new { x.RunId, x.Action });
        b.Property(x => x.OverdueAmount).HasColumnType("decimal(19,2)");
        b.HasIndex(x => x.TransferId);
    }
}

public class DebtCollectorAssignmentRunConfiguration : IEntityTypeConfiguration<DebtCollectorAssignmentRun>
{
    public void Configure(EntityTypeBuilder<DebtCollectorAssignmentRun> b)
    {
        b.ToTable("debt_collector_assignment_runs");
        b.HasKey(x => x.Id);
        b.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(200);
        b.Property(x => x.DemandSourceKey).IsRequired().HasMaxLength(64);
        b.Property(x => x.ActorId).IsRequired().HasMaxLength(100);
        b.Property(x => x.CorrelationId).IsRequired().HasMaxLength(100);
        b.Property(x => x.FailureReason).HasMaxLength(300);
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.LineOfBusinessId, x.StartedAtUtc });
    }
}
