namespace Finnova.Models.Domain.Entities;

/// <summary>
/// An available Role Center for user access assignments. Maps to table "role_centers".
/// </summary>
public class RoleCenter
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
