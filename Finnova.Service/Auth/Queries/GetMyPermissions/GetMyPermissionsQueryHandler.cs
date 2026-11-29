using MediatR;
using Finnova.Models.Contracts.Auth;
using Finnova.Repository.Interfaces;

namespace Finnova.Service.Auth.Queries.GetMyPermissions;

public class GetMyPermissionsQueryHandler
    : IRequestHandler<GetMyPermissionsQuery, MyPermissionsResponse>
{
    private readonly IUserManagementRepository _userRepository;

    public GetMyPermissionsQueryHandler(IUserManagementRepository userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<MyPermissionsResponse> Handle(GetMyPermissionsQuery request, CancellationToken cancellationToken)
    {
        var activePrograms = await _userRepository.GetActiveProgramsAsync(cancellationToken);

        // Admins (or any user with admin privileges) bypass per-screen gating: every active
        // program is returned with all four flags set.
        if (request.IsAdmin)
        {
            var all = activePrograms
                .OrderBy(p => p.ProgramName, StringComparer.Ordinal)
                .Select(p => new ScreenPermissionResponse(p.ProgramName, true, true, true, true))
                .ToList();
            return new MyPermissionsResponse(true, all);
        }

        // Program keys that exist in the active registry, resolved by Id -> ProgramName. The emitted
        // ProgramName stays byte-identical to today's gating string the UI resolves against.
        var nameById = activePrograms.ToDictionary(p => p.Id, p => p.ProgramName);

        var (rows, branches) = await _userRepository.GetEffectiveAccessAsync(request.UserId, cancellationToken);
        var activeLobIds = (await _userRepository.GetActiveLinesOfBusinessAsync(cancellationToken))
            .Select(lob => lob.Id)
            .ToHashSet();

        var programs = rows
            .Where(row => nameById.ContainsKey(row.ProgramId)
                && string.Equals(row.RoleCenterName, "System Admin", StringComparison.Ordinal)
                && activeLobIds.Contains(row.LineOfBusinessId)
                && branches.Any(branch =>
                    branch.LineOfBusinessId == row.LineOfBusinessId &&
                    branch.UserAccountId == row.UserAccountId &&
                    branch.UserGroupId == row.UserGroupId))
            .GroupBy(row => row.ProgramId)
            .Select(group => new ScreenPermissionResponse(
                nameById[group.Key],
                group.Any(row => row.CanAdd),
                group.Any(row => row.CanModify),
                group.Any(row => row.CanQuery),
                group.Any(row => row.CanDelete)))
            .OrderBy(p => p.ProgramName, StringComparer.Ordinal)
            .ToList();

        return new MyPermissionsResponse(false, programs);
    }
}
