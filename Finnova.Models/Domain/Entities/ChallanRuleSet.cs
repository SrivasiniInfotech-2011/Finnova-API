using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.Entities;

public sealed class ChallanRuleSet
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LineOfBusinessId { get; set; }
    public Guid BranchId { get; set; }
    public string DepositBankCode { get; set; } = string.Empty;
    public Guid DepositBankAccountId { get; set; }
    public string DepositBankNameSnapshot { get; set; } = string.Empty;
    public string AccountNumberSnapshot { get; set; } = string.Empty;
    public string? DepositBankBranchSnapshot { get; set; }
    public string? MicrCodeSnapshot { get; set; }
    public string? GlCodeSnapshot { get; set; }
    public string? SlCodeSnapshot { get; set; }
    public ChallanRuleSetLifecycle Lifecycle { get; set; } = ChallanRuleSetLifecycle.Active;
    public bool IsActive => Lifecycle == ChallanRuleSetLifecycle.Active;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public long RunningRuleVersion { get; set; } = 1;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<DraweeBankMappingRow> DraweeBankRows { get; set; } = new List<DraweeBankMappingRow>();
}