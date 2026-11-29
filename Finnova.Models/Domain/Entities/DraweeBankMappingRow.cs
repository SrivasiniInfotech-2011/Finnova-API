namespace Finnova.Models.Domain.Entities;

public sealed class DraweeBankMappingRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChallanRuleSetId { get; set; }
    public string DraweeBankKey { get; set; } = string.Empty;
    public bool IsOthers { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
