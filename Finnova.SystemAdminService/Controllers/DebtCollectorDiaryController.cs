using System.Security.Claims;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.Authorization;
using Finnova.Service.CollectorDiary.Commands;
using Finnova.Service.CollectorDiary.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.SystemAdminService.Controllers;

/// <summary>Debt Collector Diary, Remarks Inbox/Outbox and follow-up scheduling (FINNOVA-70).</summary>
[ApiController]
[Route("api/debt-collector-diary")]
public class DebtCollectorDiaryController(IMediator mediator) : ControllerBase
{
    private const long ImageRequestLimit = 27L * 1024 * 1024;   // 5 images of 5 MB plus form overhead

    [HttpGet("references")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<DiaryReferencesResponse>> GetReferences()
        => Ok(await mediator.Send(new GetDiaryReferencesQuery(ActorId())));

    [HttpGet("accounts")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<List<DiaryAccountOption>>> SearchAccounts([FromQuery] string? search, [FromQuery] Guid? branchId)
        => Ok(await mediator.Send(new SearchDiaryAccountsQuery(ActorId(), search, branchId)));

    [HttpGet("accounts/{accountId:guid}/context")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<DiaryAccountContext>> GetContext(Guid accountId)
        => Ok(await mediator.Send(new GetDiaryAccountContextQuery(accountId)));

    [HttpGet("accounts/{accountId:guid}/odi")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<OdiResponse>> GetOdi(Guid accountId) => Ok(await mediator.Send(new GetOdiQuery(accountId)));

    [HttpGet("accounts/{accountId:guid}/soa")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<SoaResponse>> GetSoa(Guid accountId) => Ok(await mediator.Send(new GetSoaQuery(accountId)));

    [HttpGet("accounts/{accountId:guid}/history")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<PaginatedResponse<RemarkResponse>>> GetAccountHistory(
        Guid accountId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
        => Ok(await mediator.Send(new SearchRemarksQuery(
            ActorId(), RemarkListMode.Query, null, null, null, null, null, false, accountId, page, pageSize)));

    [HttpGet("users")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<List<DiaryUserOption>>> GetUsers([FromQuery] Guid branchId)
        => Ok(await mediator.Send(new GetDiaryUsersQuery(branchId)));

    [HttpPost("remarks")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryAdd)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RemarkResponse>> CreateRemark(
        [FromBody] CreateRemarkRequest r, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
    {
        var result = await mediator.Send(new CreateRemarkCommand(r, ActorId(), idempotencyKey));
        return CreatedAtAction(nameof(GetRemark), new { id = result.Id }, result);
    }

    /// <summary>The author edits own remark while its task is open. 409 when the row version is stale.</summary>
    [HttpPut("remarks/{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryModify)]
    public async Task<ActionResult<RemarkResponse>> EditRemark(Guid id, [FromBody] EditRemarkRequest r)
        => Ok(await mediator.Send(new EditRemarkCommand(id, r, ActorId())));

    /// <summary>Attach jpg or png images (multipart field "files", max 5 MB each, max 5 per remark).</summary>
    [HttpPost("remarks/{id:guid}/images")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryAdd)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageRequestLimit)]
    public async Task<ActionResult<List<RemarkImageResponse>>> AddImages(Guid id, [FromForm] List<IFormFile> files)
    {
        var uploads = new List<DiaryImageUpload>();
        foreach (var f in files)
        {
            if (f.Length > DiaryRules.MaxImageBytes)
                throw new DebtCollectorDiaryValidationException($"{DiaryRules.SanitizeFileName(f.FileName)} is larger than 5 MB.");
            await using var s = f.OpenReadStream();
            using var ms = new MemoryStream((int)f.Length);
            await s.CopyToAsync(ms);
            uploads.Add(new DiaryImageUpload(f.FileName, f.ContentType, ms.ToArray()));
        }
        return StatusCode(StatusCodes.Status201Created, await mediator.Send(new AddRemarkImagesCommand(id, uploads, ActorId())));
    }

    /// <summary>Image bytes, visible to whoever may see the remark.</summary>
    [HttpGet("remarks/{id:guid}/images/{imageId:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<IActionResult> GetImage(Guid id, Guid imageId)
    {
        var image = await mediator.Send(new GetRemarkImageQuery(id, imageId, ActorId()));
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";
        return File(image.Content, image.ContentType);
    }

    /// <summary>Soft delete by the author while the task is open.</summary>
    [HttpDelete("remarks/{id:guid}/images/{imageId:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryModify)]
    public async Task<IActionResult> DeleteImage(Guid id, Guid imageId)
    {
        await mediator.Send(new DeleteRemarkImageCommand(id, imageId, ActorId()));
        return NoContent();
    }

    [HttpPost("remarks/{id:guid}/close")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryModify)]
    public async Task<ActionResult<RemarkResponse>> Close(Guid id, [FromBody] CloseRemarkRequest? r)
        => Ok(await mediator.Send(new CloseRemarkCommand(id, r?.Comments, ActorId())));

    [HttpGet("remarks/{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<RemarkDetailResponse>> GetRemark(Guid id)
        => Ok(await mediator.Send(new GetRemarkDetailQuery(id, ActorId())));

    [HttpGet("diaries/{id:guid}")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<DiaryDetailResponse>> GetDiary(Guid id)
        => Ok(await mediator.Send(new GetDiaryDetailQuery(id, ActorId())));

    /// <summary>Remarks assigned to the caller (Remarks Inbox).</summary>
    [HttpGet("inbox")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<PaginatedResponse<RemarkResponse>>> GetInbox(
        [FromQuery] bool pendingOnly = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new SearchRemarksQuery(
            ActorId(), RemarkListMode.Inbox, null, null, null, null, null, pendingOnly, null, page, pageSize)));

    /// <summary>Remarks entered by the caller (Remarks Outbox).</summary>
    [HttpGet("outbox")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<PaginatedResponse<RemarkResponse>>> GetOutbox(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new SearchRemarksQuery(
            ActorId(), RemarkListMode.Outbox, null, null, null, null, null, false, null, page, pageSize)));

    /// <summary>The caller's pending follow-up tasks, soonest due first (dashboard panel).</summary>
    [HttpGet("pending")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<PaginatedResponse<RemarkResponse>>> GetPending(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new SearchRemarksQuery(
            ActorId(), RemarkListMode.Inbox, null, null, null, null, null, true, null, page, pageSize)));

    /// <summary>Remarks Query: by account number, diary number or customer name, with an optional action date range.</summary>
    [HttpGet("query")]
    [Authorize(Policy = ProgramAccessPolicyNames.DebtCollectorDiaryQuery)]
    public async Task<ActionResult<PaginatedResponse<RemarkResponse>>> Query(
        [FromQuery] string? accountNumber, [FromQuery] string? diaryNumber, [FromQuery] string? customerName,
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, [FromQuery] bool pendingOnly = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await mediator.Send(new SearchRemarksQuery(
            ActorId(), RemarkListMode.Query, accountNumber, diaryNumber, customerName, fromDate, toDate, pendingOnly, null, page, pageSize)));

    private Guid ActorId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new DebtCollectorDiaryForbiddenException("The signed-in user could not be identified.");
    }
}
