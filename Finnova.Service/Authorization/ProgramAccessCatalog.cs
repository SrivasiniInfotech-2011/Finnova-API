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

    public static readonly ProgramAccessRequirement EntityQuery = Create("EntityMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement EntityAdd = Create("EntityMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement EntityModify = Create("EntityMaster", ProgramAccessAction.Modify);

    public static readonly ProgramAccessRequirement LocationQuery = Create("LocationMaster", ProgramAccessAction.Query);
    public static readonly ProgramAccessRequirement LocationAdd = Create("LocationMaster", ProgramAccessAction.Add);
    public static readonly ProgramAccessRequirement LocationDelete = Create("LocationMaster", ProgramAccessAction.Delete);

    public static readonly ProgramAccessRequirement DocumentNumberControlQuery =
        Create("DocumentNumberControl", ProgramAccessAction.Query);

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
        yield return (ProgramAccessPolicyNames.EntityQuery, EntityQuery);
        yield return (ProgramAccessPolicyNames.EntityAdd, EntityAdd);
        yield return (ProgramAccessPolicyNames.EntityModify, EntityModify);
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
