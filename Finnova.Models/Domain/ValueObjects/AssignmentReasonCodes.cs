namespace Finnova.Models.Domain.ValueObjects;

public static class AssignmentReasonCodes
{
    public const string RuleMatch = "RULE_MATCH";
    public const string Sticky = "STICKY";
    public const string SameCollector = "SAME_COLLECTOR";
    public const string ManualLock = "MANUAL_LOCK";
    public const string BucketChanged = "BUCKET_CHANGED";
    public const string CollectorNotInPool = "COLLECTOR_NOT_IN_POOL";
    public const string CollectorInactive = "COLLECTOR_INACTIVE";
    public const string NoMatchingRule = "NO_MATCHING_RULE";
    public const string CapacityExhausted = "CAPACITY_EXHAUSTED";
    public const string NotClassifiable = "NOT_CLASSIFIABLE";
    public const string NoLongerOverdue = "NO_LONGER_OVERDUE";
    public const string ManualTransfer = "MANUAL_TRANSFER";
    public const string ManualCategory = "MANUAL_CATEGORY";
}
