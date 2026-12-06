namespace Finnova.Models.Domain.Enums;

/// <summary>Action taken on a diary remark (FRS 12). Stored as string.</summary>
public enum RemarkActionType
{
    RemarksOnly = 0,
    AssignCall = 1,
    SelfFollowUp = 2,
}

/// <summary>General remarks are visible to every user with access; Confidential only to the creator and the named assignee.</summary>
public enum RemarkVisibility
{
    General = 0,
    Confidential = 1,
}

/// <summary>Task state of a remark. Only remarks with an action other than RemarksOnly start Pending.</summary>
public enum RemarkTaskStatus
{
    None = 0,
    Pending = 1,
    Closed = 2,
    Reassigned = 3,
}

public enum RemarkEventType
{
    Created = 0,
    Reassigned = 1,
    Closed = 2,
    Replied = 3,
}
