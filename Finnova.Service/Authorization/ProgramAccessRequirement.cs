using Microsoft.AspNetCore.Authorization;

namespace Finnova.Service.Authorization;

public enum ProgramAccessScopeMode
{
    RequirePermittedBranch = 0
}

public sealed record ProgramAccessRequirement(
    string ProgramName,
    string RequiredRoleCenter,
    ProgramAccessAction Action,
    ProgramAccessScopeMode ScopeMode = ProgramAccessScopeMode.RequirePermittedBranch)
    : IAuthorizationRequirement;
