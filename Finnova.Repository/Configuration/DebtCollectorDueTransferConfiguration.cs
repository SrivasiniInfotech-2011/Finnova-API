using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public class DebtCollectorDueTransferConfiguration : IEntityTypeConfiguration<DebtCollectorDueTransfer>
{
    public void Configure(EntityTypeBuilder<DebtCollectorDueTransfer> b)
    {
        b.ToTable("debt_collector_due_transfers");
        b.HasKey(x => x.Id);
        b.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(200);
        b.Property(x => x.Remarks).IsRequired().HasMaxLength(500);
        b.Property(x => x.TotalAmount).HasColumnType("decimal(19,2)");
        b.Property(x => x.ActorId).IsRequired().HasMaxLength(100);
        b.Property(x => x.CorrelationId).IsRequired().HasMaxLength(100);
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.LineOfBusinessId, x.CreatedAtUtc });
        b.HasIndex(x => x.FromDebtCollectorId);
        b.HasIndex(x => x.ToDebtCollectorId);
    }
}
