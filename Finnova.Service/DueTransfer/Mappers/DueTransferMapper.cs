using Finnova.Models.Contracts.DueTransfer;
using Finnova.Models.Domain.Entities;

namespace Finnova.Service.DueTransfer.Mappers;

public static class DueTransferMapper
{
    private static string? CodeOf(IReadOnlyDictionary<Guid, DebtCollectorMaster> map, Guid? id) =>
        id is { } g && map.TryGetValue(g, out var c) ? c.Code : null;

    public static TransferResponse ToResponse(
        this DebtCollectorDueTransfer t, IReadOnlyDictionary<Guid, DebtCollectorMaster> collectors) => new(
        t.Id, t.IdempotencyKey, t.LineOfBusinessId, t.BranchId, t.FromDebtCollectorId, CodeOf(collectors, t.FromDebtCollectorId),
        t.ToDebtCollectorId, CodeOf(collectors, t.ToDebtCollectorId), t.ToCategory, t.DemandPeriodYear, t.DemandPeriodMonth,
        t.EffectiveDate, t.Remarks, t.AccountCount, t.TotalAmount, t.ActorId, t.CreatedAtUtc);
}
