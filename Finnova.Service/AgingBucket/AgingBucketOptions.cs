using Finnova.Models.Domain.Enums;

namespace Finnova.Service.AgingBucket;

public sealed class AgingBucketOptions
{
    public const string SectionName = "AgingBucket";

    /// <summary>One scope style for all aging bucket configurations (FRS 5.4.2). Default: company level.</summary>
    public BucketScopeMode ScopeMode { get; set; } = BucketScopeMode.Company;
}
