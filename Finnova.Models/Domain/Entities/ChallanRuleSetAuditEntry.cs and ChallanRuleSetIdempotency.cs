namespace Finnova.Models.Domain.Entities;

public sealed class ChallanRuleSetAuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChallanRuleSetId { get; set; }
    public Guid? MappingRowId { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string? BeforeSnapshot { get; set; }
    public string? AfterSnapshot { get; set; }
    public string ChangedBy { get; set; } = string.Empty;
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
    public long RuleVersion { get; set; }
}

public sealed class ChallanRuleSetIdempotency
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Operation { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public string ResultJson { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}