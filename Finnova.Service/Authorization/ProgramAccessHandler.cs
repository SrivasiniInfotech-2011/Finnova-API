using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Finnova.Service.Authorization;

public sealed class ProgramAccessHandler(
    IProgramAccessService accessService,
    IHttpContextAccessor httpContextAccessor)
    : AuthorizationHandler<ProgramAccessRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ProgramAccessRequirement requirement)
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null)
            return;

        if (context.User.IsInRole("Admin") || context.User.IsInRole("SystemAdmin"))
        {
            context.Succeed(requirement);
            return;
        }

        if (!TryReadGuid(httpContext, "lobId", "lineOfBusinessId", out var requestedLobId) ||
            !TryReadGuid(httpContext, "locationId", "branchId", out var requestedLocationId))
            return;

        if (await accessService.HasAccessAsync(
                context.User,
                requirement,
                requestedLobId,
                requestedLocationId,
                httpContext.RequestAborted))
        {
            context.Succeed(requirement);
        }
    }

    private static bool TryReadGuid(HttpContext context, string firstKey, string secondKey, out Guid? value)
    {
        var raw = context.Request.RouteValues[firstKey]?.ToString()
            ?? context.Request.Query[firstKey].FirstOrDefault()
            ?? context.Request.RouteValues[secondKey]?.ToString()
            ?? context.Request.Query[secondKey].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(raw))
        {
            value = null;
            return true;
        }

        if (Guid.TryParse(raw, out var parsed))
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }
}
