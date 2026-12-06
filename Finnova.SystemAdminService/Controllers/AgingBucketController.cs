using System.Security.Claims;
using Finnova.Models.Contracts.AgingBucket;
using Finnova.Service.AgingBucket.Commands.PublishAgingBucket;
using Finnova.Service.AgingBucket.Queries;
using Finnova.Service.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.SystemAdminService.Controllers;

/// <summary>Aging Bucket Parameter Master (FINNOVA-68). LOB and Branch blank = all.</summary>
[ApiController]
[Route("api/aging-bucket")]
public class AgingBucketController(IMediator mediator) : ControllerBase
{
    /// <summary>Current configuration of one scope. 404 when none exists.</summary>
    [HttpGet]
    [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketQuery)]
    public async Task<ActionResult<AgingBucketConfigResponse>> GetCurrent(
        [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId)
        => Ok(await mediator.Send(new GetCurrentAgingBucketQuery(lineOfBusinessId, branchId)));

    /// <summary>The Current configuration of every scope (query grid).</summary>
    [HttpGet("current")]
    [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketQuery)]
    public async Task<ActionResult<List<AgingBucketVersionSummary>>> ListCurrent()
        => Ok(await mediator.Send(new ListCurrentAgingBucketsQuery()));

    /// <summary>The scope mode in force.</summary>
    [HttpGet("settings")]
    [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketQuery)]
    public async Task<ActionResult<AgingBucketSettingsResponse>> GetSettings()
        => Ok(await mediator.Send(new GetAgingBucketSettingsQuery()));

    /// <summary>Version list of one scope, newest first.</summary>
    [HttpGet("versions")]
    [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketQuery)]
    public async Task<ActionResult<List<AgingBucketVersionSummary>>> ListVersions(
        [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId)
        => Ok(await mediator.Send(new ListAgingBucketVersionsQuery(lineOfBusinessId, branchId)));

    [HttpGet("versions/{versionNumber:int}")]
    [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketQuery)]
    public async Task<ActionResult<AgingBucketConfigResponse>> GetVersion(
        int versionNumber, [FromQuery] Guid? lineOfBusinessId, [FromQuery] Guid? branchId)
        => Ok(await mediator.Send(new GetAgingBucketVersionQuery(lineOfBusinessId, branchId, versionNumber)));

    /// <summary>Publish a new version (create and modify). 409 when ExpectedVersion is stale.</summary>
    [HttpPut]
    [Authorize(Policy = ProgramAccessPolicyNames.AgingBucketModify)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AgingBucketConfigResponse>> Publish([FromBody] PublishAgingBucketRequest r)
        => Ok(await mediator.Send(new PublishAgingBucketCommand(
            r.LineOfBusinessId, r.BranchId, r.DaySlabs ?? new(), r.ValueSlabs ?? new(), r.ExpectedVersion, r.Remarks, GetActor())));

    private string GetActor()
        => User.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? User.FindFirstValue("sub")
           ?? User.FindFirstValue(ClaimTypes.Name)
           ?? User.Identity?.Name
           ?? string.Empty;
}
