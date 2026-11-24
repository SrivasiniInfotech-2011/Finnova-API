using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public sealed class ReceiptAuthorizationRequestConfiguration : IEntityTypeConfiguration<ReceiptAuthorizationRequest>
{
    public void Configure(EntityTypeBuilder<ReceiptAuthorizationRequest> builder)
    {
        builder.ToTable("receipt_authorization_requests");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ClientRequestId).IsUnique();
        builder.HasIndex(x => new { x.ReceiptId, x.Action, x.ExpectedVersion });
        builder.Property(x => x.RequestHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.ResponseSnapshotJson).HasMaxLength(16000).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class ReceiptAuthorizationAuditEntryConfiguration : IEntityTypeConfiguration<ReceiptAuthorizationAuditEntry>
{
    public void Configure(EntityTypeBuilder<ReceiptAuthorizationAuditEntry> builder)
    {
        builder.ToTable("receipt_authorization_audit_entries");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.ReceiptId, x.OccurredAtUtc, x.Id });
        builder.HasIndex(x => x.PostingRequestId);
        builder.Property(x => x.ChangeSummary).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(2000);
        builder.Property(x => x.CorrelationId).HasMaxLength(200).IsRequired();
        builder.Property(x => x.MakerUserId).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CheckerUserId).HasMaxLength(200);
        builder.Property(x => x.ExpectedVersion).HasMaxLength(200).IsRequired();
        builder.Property(x => x.SafeOutcomeCode).HasMaxLength(200);
    }
}