using Microsoft.AspNetCore.Authorization;

namespace Finnova.Service.Authorization;

public static class ProgramAccessCatalog
{
    public const string SystemAdminRoleCenter = "System Admin";

    public static readonly ProgramAccessRequirement LookupQuery = Create("LookupMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement LookupAdd = Create("LookupMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement LookupModify = Create("LookupMaster", ProgramAccessAction.Modify);
    public static readonly ProgramAccessRequirement LookupDelete = Create("LookupMaster", ProgramAccessAction.Delete);

    public static readonly ProgramAccessRequirement NationalityQuery = Create("NationalityMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement NationalityAdd = Create("NationalityMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement NationalityModify = Create("NationalityMaster", ProgramAccessAction.Modify);

    public static readonly ProgramAccessRequirement OrganizationHierarchyQuery = Create("OrganizationHierarchy", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement OrganizationHierarchyAdd = Create("OrganizationHierarchy", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement OrganizationHierarchyModify = Create("OrganizationHierarchy", ProgramAccessAction.Modify);
    public static readonly ProgramAccessRequirement OrganizationHierarchyDelete = Create("OrganizationHierarchy", ProgramAccessAction.Delete);

    public static readonly ProgramAccessRequirement CourtQuery = Create("CourtMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement CourtAdd = Create("CourtMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement CourtModify = Create("CourtMaster", ProgramAccessAction.Modify);

    // ---- Debt collection (FINNOVA-29) ----
    public static readonly ProgramAccessRequirement AgingBucketQuery = Create("AgingBucketMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement AgingBucketModify = Create("AgingBucketMaster", ProgramAccessAction.Modify);
    public static readonly ProgramAccessRequirement DebtCollectorRuleQuery = Create("DebtCollectorAllocationRule", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement DebtCollectorRuleAdd = Create("DebtCollectorAllocationRule", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement DebtCollectorRuleModify = Create("DebtCollectorAllocationRule", ProgramAccessAction.Modify);
    public static readonly ProgramAccessRequirement DebtCollectorAssignmentQuery = Create("DebtCollectorAssignment", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement DebtCollectorAssignmentAdd = Create("DebtCollectorAssignment", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement DebtCollectorMasterQuery = Create("DebtCollectorMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement DebtCollectorMasterAdd = Create("DebtCollectorMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement DebtCollectorMasterModify = Create("DebtCollectorMaster", ProgramAccessAction.Modify);
    public static readonly ProgramAccessRequirement DebtCollectorTransferQuery = Create("DebtCollectorTransfer", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement DebtCollectorTransferAdd = Create("DebtCollectorTransfer", ProgramAccessAction.Add);
    // ---- Collections reports (FINNOVA-73) ----
    public static readonly ProgramAccessRequirement CollectionsReportQuery = Create("CollectionsReport", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement ChequeReturnEntryAdd = Create("ChequeReturnEntry", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement ReportScheduleQuery = Create("CollectionsReportSchedule", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement ReportScheduleAdd = Create("CollectionsReportSchedule", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement ReportScheduleModify = Create("CollectionsReportSchedule", ProgramAccessAction.Modify);
    public static readonly ProgramAccessRequirement DebtCollectorDiaryQuery = Create("DebtCollectorDiary", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement DebtCollectorDiaryAdd = Create("DebtCollectorDiary", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement DebtCollectorDiaryModify = Create("DebtCollectorDiary", ProgramAccessAction.Modify);

    public static readonly ProgramAccessRequirement EntityMenu = Create("EntityMaster", ProgramAccessAction.Menu);

    public static readonly ProgramAccessRequirement LocationQuery = Create("LocationMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement LocationAdd = Create("LocationMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement LocationDelete = Create("LocationMaster", ProgramAccessAction.Delete);

    public static readonly ProgramAccessRequirement DocumentNumberControlQuery =
        Create("DocumentNumbering", ProgramAccessAction.Query);

    public static IEnumerable<(string Name, ProgramAccessRequirement Requirement)> Policies()
    {
        yield return (ProgramAccessPolicyNames.LookupQuery, LookupQuery);
        yield return (ProgramAccessPolicyNames.LookupAdd, LookupAdd);
        yield return (ProgramAccessPolicyNames.LookupModify, LookupModify);
        yield return (ProgramAccessPolicyNames.LookupDelete, LookupDelete);
        yield return (ProgramAccessPolicyNames.NationalityQuery, NationalityQuery);
        yield return (ProgramAccessPolicyNames.NationalityAdd, NationalityAdd);
        yield return (ProgramAccessPolicyNames.NationalityModify, NationalityModify);
        yield return (ProgramAccessPolicyNames.OrganizationHierarchyQuery, OrganizationHierarchyQuery);
        yield return (ProgramAccessPolicyNames.OrganizationHierarchyAdd, OrganizationHierarchyAdd);
        yield return (ProgramAccessPolicyNames.OrganizationHierarchyModify, OrganizationHierarchyModify);
        yield return (ProgramAccessPolicyNames.OrganizationHierarchyDelete, OrganizationHierarchyDelete);
        yield return (ProgramAccessPolicyNames.CourtQuery, CourtQuery);
        yield return (ProgramAccessPolicyNames.CourtAdd, CourtAdd);
        yield return (ProgramAccessPolicyNames.CourtModify, CourtModify);
        yield return (ProgramAccessPolicyNames.AgingBucketQuery, AgingBucketQuery);
        yield return (ProgramAccessPolicyNames.AgingBucketModify, AgingBucketModify);
        yield return (ProgramAccessPolicyNames.DebtCollectorRuleQuery, DebtCollectorRuleQuery);
        yield return (ProgramAccessPolicyNames.DebtCollectorRuleAdd, DebtCollectorRuleAdd);
        yield return (ProgramAccessPolicyNames.DebtCollectorRuleModify, DebtCollectorRuleModify);
        yield return (ProgramAccessPolicyNames.DebtCollectorAssignmentQuery, DebtCollectorAssignmentQuery);
        yield return (ProgramAccessPolicyNames.DebtCollectorAssignmentAdd, DebtCollectorAssignmentAdd);
        yield return (ProgramAccessPolicyNames.DebtCollectorMasterQuery, DebtCollectorMasterQuery);
        yield return (ProgramAccessPolicyNames.DebtCollectorMasterAdd, DebtCollectorMasterAdd);
        yield return (ProgramAccessPolicyNames.DebtCollectorMasterModify, DebtCollectorMasterModify);
        yield return (ProgramAccessPolicyNames.DebtCollectorTransferQuery, DebtCollectorTransferQuery);
        yield return (ProgramAccessPolicyNames.DebtCollectorTransferAdd, DebtCollectorTransferAdd);
        yield return (ProgramAccessPolicyNames.CollectionsReportQuery, CollectionsReportQuery);
        yield return (ProgramAccessPolicyNames.ChequeReturnEntryAdd, ChequeReturnEntryAdd);
        yield return (ProgramAccessPolicyNames.ReportScheduleQuery, ReportScheduleQuery);
        yield return (ProgramAccessPolicyNames.ReportScheduleAdd, ReportScheduleAdd);
        yield return (ProgramAccessPolicyNames.ReportScheduleModify, ReportScheduleModify);
        yield return (ProgramAccessPolicyNames.DebtCollectorDiaryQuery, DebtCollectorDiaryQuery);
        yield return (ProgramAccessPolicyNames.DebtCollectorDiaryAdd, DebtCollectorDiaryAdd);
        yield return (ProgramAccessPolicyNames.DebtCollectorDiaryModify, DebtCollectorDiaryModify);
        yield return (ProgramAccessPolicyNames.EntityMenu, EntityMenu);
        yield return (ProgramAccessPolicyNames.LocationQuery, LocationQuery);
        yield return (ProgramAccessPolicyNames.LocationAdd, LocationAdd);
        yield return (ProgramAccessPolicyNames.LocationDelete, LocationDelete);
        yield return (ProgramAccessPolicyNames.DocumentNumberControlQuery, DocumentNumberControlQuery);
    }

    public static void AddPolicies(AuthorizationOptions options)
    {
        foreach (var (name, requirement) in Policies())
        {
            options.AddPolicy(name, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(requirement));
        }
    }

    private static ProgramAccessRequirement Create(string programName, ProgramAccessAction action)
        => new(programName, SystemAdminRoleCenter, action);
}
