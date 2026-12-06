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
        // Version numbers are unique within a scope. SQL Server treats NULLs as equal in a unique index.
        builder.HasIndex(x => new { x.LineOfBusinessId, x.BranchId, x.VersionNumber }).IsUnique().HasFilter(null);   // no NULL filter: SQL Server treats NULLs as equal
        // At most one Current version per scope (R5.2).
        builder.HasIndex(x => new { x.LineOfBusinessId, x.BranchId })
            .IsUnique()
            .HasFilter("[IsCurrent] = 1")
            .HasDatabaseName("IX_aging_bucket_configs_current_scope");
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
        builder.Property(x => x.Description).IsRequired().HasMaxLength(50);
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
