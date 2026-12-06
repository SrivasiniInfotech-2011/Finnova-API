namespace Finnova.Service.Authorization;

public static class ProgramAccessPolicyNames
{
    public const string GlobalAdministrative = "GlobalAdministrative";

    public const string LookupQuery = "ProgramAccess.LookupMaster.Query";
    public const string LookupAdd = "ProgramAccess.LookupMaster.Add";
    public const string LookupModify = "ProgramAccess.LookupMaster.Modify";
    public const string LookupDelete = "ProgramAccess.LookupMaster.Delete";

    public const string NationalityQuery = "ProgramAccess.NationalityMaster.Query";
    public const string NationalityAdd = "ProgramAccess.NationalityMaster.Add";
    public const string NationalityModify = "ProgramAccess.NationalityMaster.Modify";

    public const string OrganizationHierarchyQuery = "ProgramAccess.OrganizationHierarchy.Query";
    public const string OrganizationHierarchyAdd = "ProgramAccess.OrganizationHierarchy.Add";
    public const string OrganizationHierarchyModify = "ProgramAccess.OrganizationHierarchy.Modify";
    public const string OrganizationHierarchyDelete = "ProgramAccess.OrganizationHierarchy.Delete";

    public const string CourtQuery = "ProgramAccess.CourtMaster.Query";
    public const string CourtAdd = "ProgramAccess.CourtMaster.Add";
    public const string CourtModify = "ProgramAccess.CourtMaster.Modify";

    // ---- Debt collection (FINNOVA-29) ----
    public const string AgingBucketQuery = "ProgramAccess.AgingBucketMaster.Query";
    public const string AgingBucketModify = "ProgramAccess.AgingBucketMaster.Modify";
    public const string DebtCollectorRuleQuery = "ProgramAccess.DebtCollectorAllocationRule.Query";
    public const string DebtCollectorRuleAdd = "ProgramAccess.DebtCollectorAllocationRule.Add";
    public const string DebtCollectorRuleModify = "ProgramAccess.DebtCollectorAllocationRule.Modify";
    public const string DebtCollectorAssignmentQuery = "ProgramAccess.DebtCollectorAssignment.Query";
    public const string DebtCollectorAssignmentAdd = "ProgramAccess.DebtCollectorAssignment.Add";
    public const string DebtCollectorMasterQuery = "ProgramAccess.DebtCollectorMaster.Query";
    public const string DebtCollectorMasterAdd = "ProgramAccess.DebtCollectorMaster.Add";
    public const string DebtCollectorMasterModify = "ProgramAccess.DebtCollectorMaster.Modify";
    public const string DebtCollectorTransferQuery = "ProgramAccess.DebtCollectorTransfer.Query";
    public const string DebtCollectorTransferAdd = "ProgramAccess.DebtCollectorTransfer.Add";
    // ---- Collections reports (FINNOVA-73) ----
    public const string CollectionsReportQuery = "ProgramAccess.CollectionsReport.Query";
    public const string ChequeReturnEntryAdd = "ProgramAccess.ChequeReturnEntry.Add";
    public const string ReportScheduleQuery = "ProgramAccess.CollectionsReportSchedule.Query";
    public const string ReportScheduleAdd = "ProgramAccess.CollectionsReportSchedule.Add";
    public const string ReportScheduleModify = "ProgramAccess.CollectionsReportSchedule.Modify";
    public const string DebtCollectorDiaryQuery = "ProgramAccess.DebtCollectorDiary.Query";
    public const string DebtCollectorDiaryAdd = "ProgramAccess.DebtCollectorDiary.Add";
    public const string DebtCollectorDiaryModify = "ProgramAccess.DebtCollectorDiary.Modify";

    public const string EntityMenu = "ProgramAccess.EntityMaster.Menu";

    public const string LocationQuery = "ProgramAccess.LocationMaster.Query";
    public const string LocationAdd = "ProgramAccess.LocationMaster.Add";
    public const string LocationDelete = "ProgramAccess.LocationMaster.Delete";

    public const string DocumentNumberControlQuery = "ProgramAccess.DocumentNumberControl.Query";
}
