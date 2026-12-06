namespace Finnova.Models.Domain.Enums;

public enum AssignmentStatus { Active = 0, Superseded = 1, Released = 2 }

public enum AssignmentSource { Auto = 0, Manual = 1 }

public enum AssignmentAction
{
    Assigned = 0,
    Reassigned = 1,
    Unchanged = 2,
    Released = 3,
    Unassigned = 4,
    ManualReassigned = 5   // written by FINNOVA-69
}

public enum AssignmentRunStatus { Running = 0, Completed = 1, CompletedWithExceptions = 2, Failed = 3 }

public enum AssignmentRunTrigger { Manual = 0, Scheduler = 1 }

public enum AllocationRuleAuditAction { Create = 0, Update = 1, Activate = 2, Deactivate = 3 }
