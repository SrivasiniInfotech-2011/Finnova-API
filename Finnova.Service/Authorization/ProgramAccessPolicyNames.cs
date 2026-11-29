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

    public const string EntityQuery = "ProgramAccess.EntityMaster.Query";
    public const string EntityAdd = "ProgramAccess.EntityMaster.Add";
    public const string EntityModify = "ProgramAccess.EntityMaster.Modify";

    public const string LocationQuery = "ProgramAccess.LocationMaster.Query";
    public const string LocationAdd = "ProgramAccess.LocationMaster.Add";
    public const string LocationDelete = "ProgramAccess.LocationMaster.Delete";

    public const string DocumentNumberControlQuery = "ProgramAccess.DocumentNumberControl.Query";
}
