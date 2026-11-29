using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public sealed class ChallanRuleSetConfiguration : IEntityTypeConfiguration<ChallanRuleSet>
{
    public void Configure(EntityTypeBuilder<ChallanRuleSet> builder)
    {
        builder.ToTable("challan_rule_sets");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DepositBankCode).IsRequired().HasMaxLength(50);
        builder.Property(x => x.DepositBankNameSnapshot).IsRequired().HasMaxLength(200);
        builder.Property(x => x.AccountNumberSnapshot).IsRequired().HasMaxLength(50);
        builder.Property(x => x.DepositBankBranchSnapshot).HasMaxLength(150);
        builder.Property(x => x.Lifecycle).IsRequired();
        builder.Property(x => x.RunningRuleVersion).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.LineOfBusinessId, x.BranchId, x.DepositBankCode })
            .HasFilter("[Lifecycle] = 1").IsUnique();
        builder.HasMany(x => x.DraweeBankRows).WithOne().HasForeignKey(x => x.ChallanRuleSetId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class DraweeBankMappingRowConfiguration : IEntityTypeConfiguration<DraweeBankMappingRow>
{
    public void Configure(EntityTypeBuilder<DraweeBankMappingRow> builder)
    {
        builder.ToTable("challan_rule_set_drawee_bank_rows");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DraweeBankKey).IsRequired().HasMaxLength(50);
        builder.Property(x => x.UpdatedAtUtc).IsRequired();
        builder.HasIndex(x => new { x.ChallanRuleSetId, x.DraweeBankKey, x.IsActive });
    }
}

public sealed class ChallanRuleSetAuditEntryConfiguration : IEntityTypeConfiguration<ChallanRuleSetAuditEntry>
{
    public void Configure(EntityTypeBuilder<ChallanRuleSetAuditEntry> builder)
    {
        builder.ToTable("challan_rule_set_audit_entries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).IsRequired().HasMaxLength(50);
        builder.Property(x => x.ChangedBy).IsRequired().HasMaxLength(200);
        builder.Property(x => x.BeforeSnapshot).HasColumnType("nvarchar(max)");
        builder.Property(x => x.AfterSnapshot).HasColumnType("nvarchar(max)");
        builder.HasIndex(x => new { x.ChallanRuleSetId, x.ChangedAtUtc, x.Id });
    }
}

public sealed class ChallanRuleSetIdempotencyConfiguration : IEntityTypeConfiguration<ChallanRuleSetIdempotency>
{
    public void Configure(EntityTypeBuilder<ChallanRuleSetIdempotency> builder)
    {
        builder.ToTable("challan_rule_set_idempotencies");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).IsRequired().HasMaxLength(80);
        builder.Property(x => x.Key).IsRequired().HasMaxLength(100);
        builder.Property(x => x.RequestFingerprint).IsRequired().HasMaxLength(128);
        builder.Property(x => x.ResultJson).IsRequired().HasColumnType("nvarchar(max)");
        builder.HasIndex(x => new { x.Operation, x.Key }).IsUnique();
    }
}