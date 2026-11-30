using System.Security.Claims;
using Finnova.Models.Domain.Entities;
using Finnova.Repository.Interfaces;

namespace Finnova.Service.Authorization;

public interface IProgramAccessService
{
    Task<bool> HasAccessAsync(
        ClaimsPrincipal principal,
        ProgramAccessRequirement requirement,
        Guid? requestedLobId,
        Guid? requestedLocationId,
        CancellationToken cancellationToken = default);
}

public sealed class ProgramAccessService(IUserManagementRepository userRepository) : IProgramAccessService
{
    public async Task<bool> HasAccessAsync(
        ClaimsPrincipal principal,
        ProgramAccessRequirement requirement,
        Guid? requestedLobId,
        Guid? requestedLocationId,
        CancellationToken cancellationToken = default)
    {
        if (principal.Identity?.IsAuthenticated != true)
            return false;

        if (principal.IsInRole("Admin") || principal.IsInRole("SystemAdmin"))
            return true;

        var subject = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");
        if (!Guid.TryParse(subject, out var userId))
            return false;

        var activePrograms = await userRepository.GetActiveProgramsAsync(cancellationToken);
        var program = activePrograms.SingleOrDefault(x =>
            string.Equals(x.ProgramName, requirement.ProgramName, StringComparison.Ordinal));
        if (program is null)
            return false;

        var (rows, branches) = await userRepository.GetEffectiveAccessAsync(userId, cancellationToken);
        var candidates = rows.Where(row =>
                row.ProgramId == program.Id &&
                (requirement.Action == ProgramAccessAction.Menu ||
                 string.Equals(row.RoleCenterName, requirement.RequiredRoleCenter, StringComparison.Ordinal)) &&
                Allows(row, requirement.Action))
            .ToList();

        foreach (var row in candidates)
        {
            if (requestedLobId.HasValue && row.LineOfBusinessId != requestedLobId.Value)
                continue;

            var lob = await userRepository.GetLineOfBusinessByIdAsync(row.LineOfBusinessId, cancellationToken);
            if (lob is null || !lob.IsActive)
                continue;

            var ownerBranches = branches.Where(branch =>
                branch.LineOfBusinessId == row.LineOfBusinessId &&
                branch.UserAccountId == row.UserAccountId &&
                branch.UserGroupId == row.UserGroupId);

            if (requestedLocationId.HasValue)
            {
                if (ownerBranches.Any(branch =>
                        branch.IsAll || branch.LocationId == requestedLocationId.Value))
                    return true;
            }
            else if (ownerBranches.Any())
            {
                return true;
            }
        }

        return false;
    }

    private static bool Allows(UserAccessAssignment row, ProgramAccessAction action) => action switch
    {
        ProgramAccessAction.Menu => true,
        ProgramAccessAction.Query => row.CanQuery,
        ProgramAccessAction.Add => row.CanAdd,
        ProgramAccessAction.Modify => row.CanModify,
        ProgramAccessAction.Delete => row.CanDelete,
        _ => false
    };
}
