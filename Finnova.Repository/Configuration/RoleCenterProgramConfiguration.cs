using Finnova.Models.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finnova.Repository.Configuration;

public class RoleCenterProgramConfiguration : IEntityTypeConfiguration<RoleCenterProgram>
{
    public void Configure(EntityTypeBuilder<RoleCenterProgram> builder)
    {
        builder.ToTable("role_center_programs");
        builder.HasKey(x => new { x.RoleCenterId, x.ProgramId });
        builder.HasOne(x => x.RoleCenter).WithMany().HasForeignKey(x => x.RoleCenterId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Program).WithMany().HasForeignKey(x => x.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(
            Map(1, 9), Map(1, 10), Map(1, 2), Map(1, 3), Map(1, 4),
            Map(1, 5), Map(1, 6), Map(1, 7), Map(1, 11), Map(1, 12),
            Map(1, 13), Map(1, 14), Map(1, 15), Map(1, 16), Map(1, 1),
            Map(2, 17), Map(2, 18),
            Map(3, 19), Map(3, 20), Map(3, 21), Map(3, 22),
            Map(3, 23), Map(3, 24), Map(3, 25));
    }

    private static RoleCenterProgram Map(int roleCenter, int program)
        => new()
        {
            RoleCenterId = new Guid($"00000000-0000-0000-0003-0000000000{roleCenter:D2}"),
            ProgramId = new Guid($"00000000-0000-0000-0001-0000000000{program:D2}")
        };
}
