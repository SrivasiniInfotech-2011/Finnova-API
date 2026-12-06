using Finnova.Models.Contracts.AgingBucket;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;

namespace Finnova.Service.Mappers;

public static class AgingBucketMapper
{
    public static string Describe(BucketCategory c) => c switch
    {
        BucketCategory.Dlinq => "Delinquent",
        BucketCategory.Legal => "Legal",
        BucketCategory.Repos => "Repossession",
        BucketCategory.Wrtoff => "Write off",
        _ => "Others"
    };

    public static AgingBucketConfigResponse ToResponse(this AgingBucketConfig x) => new(
        x.Id, x.LineOfBusinessId, x.BranchId, x.VersionNumber, x.IsCurrent, x.Remarks, x.CreatedBy, x.CreatedAtUtc,
        x.DaySlabs.OrderBy(d => d.FromDay)
            .Select(d => new AgingDaySlabResponse(d.Id, d.Code, d.Description, $"{d.FromDay}-{d.ToDay}",
                d.FromDay, d.ToDay, d.Category, Describe(d.Category)))
            .ToList(),
        x.ValueSlabs.OrderBy(v => v.Severity)
            .Select(v => new AgingValueSlabResponse(v.Id, v.Severity, v.FromValue, v.ToValue))
            .ToList());

    public static AgingBucketVersionSummary ToSummary(this AgingBucketConfig x) => new(
        x.Id, x.LineOfBusinessId, x.BranchId, x.VersionNumber, x.IsCurrent, x.Remarks, x.CreatedBy,
        x.CreatedAtUtc, x.DaySlabs.Count);
}
