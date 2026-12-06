using System.Text.Json;
using Finnova.Models.Contracts.DebtCollectorMaster;
using Finnova.Models.Domain.Entities;

namespace Finnova.Service.Mappers;

public static class DebtCollectorMasterMapper
{
    public static DebtCollectorResponse ToResponse(
        this DebtCollectorMaster x, IReadOnlyDictionary<Guid, EntityMaster> entities) => new(
        x.Id, x.Code, x.EntityId,
        entities.TryGetValue(x.EntityId, out var e) ? e.Code : string.Empty,
        e?.Name ?? string.Empty,
        x.CollectorType, x.UserAccountId, x.Name, x.Address, x.LineOfBusinessId, x.BranchId,
        x.NextLevelUserId, x.SuperLevelUserId, x.IsActive, x.CreatedAtUtc, x.UpdatedAtUtc,
        x.Targets.OrderBy(t => t.Period).ThenBy(t => t.LineOfBusinessId)
            .Select(t => new DebtCollectorTargetResponse(
                t.Id, t.Period, t.LineOfBusinessId, t.TargetAmount, t.CommissionPercent, t.SpecialCommissionPercent))
            .ToList());

    public static DebtCollectorAuditResponse ToResponse(this DebtCollectorAuditEntry a) => new(
        a.Id, a.CollectorId, a.Action.ToString(), a.OldValues, a.NewValues, a.Summary, a.ChangedBy, a.ChangedAtUtc);

    /// <summary>Compact JSON of the editable fields for the audit trail.</summary>
    public static string AuditSnapshot(DebtCollectorMaster x) => JsonSerializer.Serialize(new
    {
        x.Code, x.EntityId, Type = x.CollectorType.ToString(), x.UserAccountId, x.Name, x.Address,
        x.LineOfBusinessId, x.BranchId, x.NextLevelUserId, x.SuperLevelUserId, x.IsActive,
        Targets = x.Targets.OrderBy(t => t.Period).Select(t => new
        { t.Period, t.LineOfBusinessId, t.TargetAmount, t.CommissionPercent, t.SpecialCommissionPercent }),
    });
}
