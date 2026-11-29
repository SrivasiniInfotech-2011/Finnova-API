using Finnova.Models.Contracts.ChallanProcessing;
using Finnova.Service.ChallanProcessing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.AccountsService.Controllers;

[ApiController]
[Route("api/challan-processing")]
[Authorize(Policy = "CashierChallan")]
public sealed class ChallanProcessingController(ChallanProcessingService service) : ControllerBase
{
    [HttpGet("lookups/lines-of-business")]
    public Task<IReadOnlyList<LookupOption>> LinesOfBusiness(CancellationToken ct) => service.GetLinesOfBusinessAsync(ct);
    [HttpGet("lookups/branches")]
    public Task<IReadOnlyList<LookupOption>> Branches([FromQuery] Guid lineOfBusinessId, CancellationToken ct) => service.GetBranchesAsync(lineOfBusinessId, ct);
    [HttpGet("lookups/deposit-banks")]
    public Task<IReadOnlyList<LookupOption>> DepositBanks([FromQuery] Guid lineOfBusinessId, [FromQuery] Guid branchId, CancellationToken ct) => service.GetDepositBanksAsync(lineOfBusinessId, branchId, ct);
    [HttpPost("list")]
    public Task<ChallanListingResponse> List(ChallanListingRequest request, CancellationToken ct) => service.ListAsync(request, User, HttpContext.TraceIdentifier, ct);
    [HttpPost("generate")]
    public Task<GenerateChallanResponse> Generate(GenerateChallanRequest request, CancellationToken ct) => service.GenerateAsync(request, User, HttpContext.TraceIdentifier, ct);
    [HttpPost("{challanId:guid}/retry")]
    [Authorize(Policy = "ChallanOperations")]
    public Task<GenerateChallanResponse> Retry(Guid challanId, CancellationToken ct) => service.RetryAsync(challanId, User, HttpContext.TraceIdentifier, ct);
    [HttpGet("{challanId:guid}")]
    public Task<ChallanStatusResponse> Status(Guid challanId, CancellationToken ct) => service.GetStatusAsync(challanId, User, ct);
    [HttpGet("{challanId:guid}/print")]
    public async Task<IActionResult> Print(Guid challanId, CancellationToken ct) { var document = await service.PrintAsync(challanId, User, ct); return File(document.Content, document.ContentType, document.FileName); }
}
