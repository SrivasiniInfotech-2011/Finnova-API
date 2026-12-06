using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.ValueObjects;

/// <summary>Pure rules of the Debt Collector Diary (FINNOVA-70). No I/O.</summary>
public static class DiaryRules
{
    public const int MaxComments = 500;
    public const string FutureDateMessage = "Next Action Date must be a future date";

    /// <summary>"15557" + 2 -> "15557-002".</summary>
    public static string FormatReference(string diaryNumber, int sequence) => $"{diaryNumber}-{sequence:000}";

    /// <summary>Remark types and sub-types (assumption A3: fixed catalogue, no Lookup Master dependency).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> RemarkTypes = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["CRS"] = new[] { "Query", "Complaint", "Request", "Other" },
        ["Collections"] = new[] { "PTP", "Call", "Visit", "Notice", "Dispute", "Other" },
        ["Delinquency"] = new[] { "Skip", "Repossession", "Legal", "Other" },
        ["General"] = new[] { "Information", "Other" },
    };

    public static bool IsValidType(string? type, string? subType)
        => type is not null && subType is not null
           && RemarkTypes.TryGetValue(type, out var subs) && subs.Contains(subType, StringComparer.Ordinal);

    /// <summary>Confidential remarks are visible only to the sender and the named assignee.</summary>
    public static bool CanView(RemarkVisibility visibility, Guid senderUserId, Guid? assignedUserId, Guid actor)
        => visibility == RemarkVisibility.General || senderUserId == actor || assignedUserId == actor;

    /// <summary>
    /// Next Action Date rules. Required and strictly after today for Assign Call and Self Follow-Up; optional but, when
    /// given, also strictly after today for Remarks Only. Returns the first error or null.
    /// </summary>
    public static string? ValidateNextActionDate(RemarkActionType action, DateOnly? nextActionDate, DateOnly today)
    {
        if (nextActionDate is null)
            return action == RemarkActionType.RemarksOnly ? null : "Next Action Date is required for a follow-up action";
        return nextActionDate.Value > today ? null : FutureDateMessage;
    }

    public static string? ValidateStartEnd(DateOnly? start, DateOnly? end, DateOnly today)
    {
        if (start is { } s && s <= today) return "Next Action Start Date must be a future date";
        if (end is { } e && e <= today) return "Next Action End Date must be a future date";
        if (start is { } s2 && end is { } e2 && e2 < s2) return "Next Action End Date must not be before the Start Date";
        return null;
    }
}
