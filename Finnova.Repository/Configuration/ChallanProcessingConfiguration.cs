using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public sealed class ChallanConfiguration : IEntityTypeConfiguration<Challan>
{
    public void Configure(EntityTypeBuilder<Challan> builder)
    {
        builder.ToTable("challans");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ChallanNumber).IsRequired().HasMaxLength(80);
        builder.Property(x => x.DepositBankNameSnapshot).IsRequired().HasMaxLength(200);
        builder.Property(x => x.TotalAmountInr).HasPrecision(18, 2);
        builder.Property(x => x.CreatedByUserId).IsRequired().HasMaxLength(200);
        builder.Property(x => x.JveSubmissionClaimId);
        builder.Property(x => x.JveSubmissionClaimExpiresAtUtc);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.ChallanNumber).IsUnique();
        builder.HasMany(x => x.Receipts).WithOne().HasForeignKey(x => x.ChallanId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ChallanReceiptConfiguration : IEntityTypeConfiguration<ChallanReceipt>
{
    public void Configure(EntityTypeBuilder<ChallanReceipt> builder)
    {
        builder.ToTable("challan_receipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AmountInr).HasPrecision(18, 2);
        builder.Property(x => x.ReceiptNumberSnapshot).IsRequired().HasMaxLength(100);
        builder.Property(x => x.EntityCustomerCodeSnapshot).IsRequired().HasMaxLength(100);
        builder.Property(x => x.EntityCustomerNameSnapshot).IsRequired().HasMaxLength(200);
        builder.Property(x => x.LocationSnapshot).IsRequired().HasMaxLength(150);
        builder.HasIndex(x => x.ReceiptId).IsUnique();
        builder.HasOne(x => x.RoutingSnapshot).WithOne().HasForeignKey<RoutingSnapshot>(x => x.ChallanReceiptId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RoutingSnapshotConfiguration : IEntityTypeConfiguration<RoutingSnapshot>
{
    public void Configure(EntityTypeBuilder<RoutingSnapshot> builder)
    {
        builder.ToTable("challan_routing_snapshots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MatchedDraweeBankKey).IsRequired().HasMaxLength(100);
        builder.Property(x => x.DepositBankCode).IsRequired().HasMaxLength(80);
        builder.Property(x => x.DepositBankName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.AccountNumberSnapshot).IsRequired().HasMaxLength(100);
        builder.Property(x => x.DepositBankBranch).HasMaxLength(200);
        builder.Property(x => x.MicrCode).HasMaxLength(50);
        builder.Property(x => x.GlCode).HasMaxLength(100);
        builder.Property(x => x.SlCode).HasMaxLength(100);
        builder.Property(x => x.DraweeBankClearingGlReference).HasMaxLength(100);
        builder.Property(x => x.CorrelationId).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => x.ChallanReceiptId).IsUnique();
    }
}

public sealed class ChallanAuditEntryConfiguration : IEntityTypeConfiguration<ChallanAuditEntry>
{
    public void Configure(EntityTypeBuilder<ChallanAuditEntry> builder)
    {
        builder.ToTable("challan_audit_entries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).IsRequired().HasMaxLength(80);
        builder.Property(x => x.ActorId).IsRequired().HasMaxLength(200);
        builder.Property(x => x.CorrelationId).IsRequired().HasMaxLength(100);
        builder.Property(x => x.SafeDetailsJson).HasColumnType("nvarchar(max)");
        builder.HasIndex(x => new { x.ChallanId, x.OccurredAtUtc, x.Id });
    }
}

public sealed class ChallanGenerationIdempotencyConfiguration : IEntityTypeConfiguration<ChallanGenerationIdempotency>
{
    public void Configure(EntityTypeBuilder<ChallanGenerationIdempotency> builder)
    {
        builder.ToTable("challan_generation_idempotencies");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).IsRequired().HasMaxLength(40);
        builder.Property(x => x.Key).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Fingerprint).IsRequired().HasMaxLength(128);
        builder.HasIndex(x => new { x.Operation, x.Key }).IsUnique();
    }
}