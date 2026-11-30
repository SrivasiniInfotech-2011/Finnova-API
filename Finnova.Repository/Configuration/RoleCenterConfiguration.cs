using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public class RoleCenterConfiguration : IEntityTypeConfiguration<RoleCenter>
{
    public void Configure(EntityTypeBuilder<RoleCenter> builder)
    {
        builder.ToTable("role_centers");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.IsActive).IsRequired();
        builder.HasIndex(x => x.Name).IsUnique();

        var seeded = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        builder.HasData(
            Seed(1, "System Admin", seeded),
            Seed(2, "Origination", seeded),
            Seed(3, "Operations", seeded));
    }

    private static RoleCenter Seed(int n, string name, DateTime at)
        => new()
        {
            Id = new Guid($"00000000-0000-0000-0003-0000000000{n:D2}"),
            Name = name,
            IsActive = true,
            CreatedAt = at,
            UpdatedAt = at
        };
}
