namespace Finnova.Models.Domain.Entities;

public class RoleCenterProgram
{
    public Guid RoleCenterId { get; set; }
    public Guid ProgramId { get; set; }

    public RoleCenter RoleCenter { get; set; } = null!;
    public ScreenProgram Program { get; set; } = null!;
}
