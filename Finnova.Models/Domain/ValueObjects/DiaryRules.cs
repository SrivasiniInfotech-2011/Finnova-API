using Finnova.Models.Domain.Enums;

namespace Finnova.Models.Domain.ValueObjects;

/// <summary>Pure rules of the Debt Collector Diary (FINNOVA-70). No I/O.</summary>
public static class DiaryRules
{
    public const int MaxComments = 500;
    public const string FutureDateMessage = "Next Action Date must be a future date";

    /// <summary>"15557" + 2 -> "15557-002".</summary>
    public static string FormatReference(string diaryNumber, int sequence) => $"{diaryNumber}-{sequence:000}";

    // ---- Remark types and sub-types come from Lookup Master (assumptions A3, A17) ----
    public const string LookupModule = "Collections";
    public const string TypeLookupType = "DIARY_REMARK_TYPE";
    public const string SubTypeLookupType = "DIARY_REMARK_SUBTYPE";
    public const int MaxTypeCodeLength = 30;

    /// <summary>Lookup code of a sub-type: "{TypeCode}.{SubTypeCode}" (A17). Type codes must not contain a dot.</summary>
    public static string SubTypeLookupCode(string type, string subType) => $"{type}.{subType}";

    /// <summary>Splits a sub-type lookup code at the first dot. Returns null when it has no parent part.</summary>
    public static (string Type, string SubType)? SplitSubTypeLookupCode(string code)
    {
        var i = code.IndexOf('.');
        return i <= 0 || i == code.Length - 1 ? null : (code[..i], code[(i + 1)..]);
    }

    /// <summary>The catalogue seeded into Lookup Master on day one (the former fixed list), so behaviour is unchanged.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> DefaultCatalogue = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["CRS"] = new[] { "Query", "Complaint", "Request", "Other" },
        ["Collections"] = new[] { "PTP", "Call", "Visit", "Notice", "Dispute", "Other" },
        ["Delinquency"] = new[] { "Skip", "Repossession", "Legal", "Other" },
        ["General"] = new[] { "Information", "Other" },
    };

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

    // ---- Edit (A18) ----

    /// <summary>A remark may be edited while it is not closed or reassigned. A remark without a task (Remarks Only) stays editable.</summary>
    public static bool IsEditableStatus(RemarkTaskStatus status) => status is RemarkTaskStatus.None or RemarkTaskStatus.Pending;

    public static bool CanEdit(Guid senderUserId, Guid actor, RemarkTaskStatus status) => senderUserId == actor && IsEditableStatus(status);

    public const string FieldType = "remarkType";
    public const string FieldSubType = "remarkSubType";
    public const string FieldComments = "comments";
    public const string FieldVisibility = "visibility";
    public const string FieldNextActionDate = "nextActionDate";

    /// <summary>The editable fields as text, for the edit history.</summary>
    public static Dictionary<string, string?> Snapshot(
        string type, string subType, string comments, RemarkVisibility visibility, DateOnly? nextActionDate)
        => new(StringComparer.Ordinal)
        {
            [FieldType] = type, [FieldSubType] = subType, [FieldComments] = comments, [FieldVisibility] = visibility.ToString(),
            [FieldNextActionDate] = nextActionDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        };

    /// <summary>The fields whose value differs, as (old, new) dictionaries with the same keys. Both are empty when nothing changed.</summary>
    public static (Dictionary<string, string?> Old, Dictionary<string, string?> New) Diff(
        IReadOnlyDictionary<string, string?> before, IReadOnlyDictionary<string, string?> after)
    {
        var o = new Dictionary<string, string?>(StringComparer.Ordinal);
        var n = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (key, value) in after)
        {
            before.TryGetValue(key, out var old);
            if (!string.Equals(old, value, StringComparison.Ordinal)) { o[key] = old; n[key] = value; }
        }
        return (o, n);
    }

    // ---- Images (A19) ----
    public const int MaxImageBytes = 5 * 1024 * 1024;
    public const int MaxImagesPerRemark = 5;
    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";

    /// <summary>The content type the leading bytes prove (JPEG FF D8 FF, PNG 89 50 4E 47 0D 0A 1A 0A), or null.</summary>
    public static string? DetectImageType(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF) return Jpeg;
        ReadOnlySpan<byte> png = stackalloc byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        return head.Length >= 8 && head[..8].SequenceEqual(png) ? Png : null;
    }

    /// <summary>Declared type (image/jpg is accepted as image/jpeg) or null when it is not jpg or png.</summary>
    public static string? NormalizeImageContentType(string? declared)
    {
        var t = declared?.Trim().ToLowerInvariant();
        return t switch { "image/jpeg" or "image/jpg" => Jpeg, "image/png" => Png, _ => null };
    }

    /// <summary>A display name without path parts or control characters, at most 200 characters; "image" when nothing is left.</summary>
    public static string SanitizeFileName(string? name)
    {
        var leaf = (name ?? string.Empty).Replace('\\', '/');
        leaf = leaf[(leaf.LastIndexOf('/') + 1)..];
        var cleaned = new string(leaf.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (cleaned.Length > 200) cleaned = cleaned[..200];
        return cleaned.Length == 0 ? "image" : cleaned;
    }
}
