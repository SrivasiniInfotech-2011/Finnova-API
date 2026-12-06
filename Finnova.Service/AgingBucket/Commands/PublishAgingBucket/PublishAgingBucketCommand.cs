using Finnova.Models.Contracts.AgingBucket;
using MediatR;

namespace Finnova.Service.AgingBucket.Commands.PublishAgingBucket;

public sealed record PublishAgingBucketCommand(
    Guid? LineOfBusinessId,
    Guid? BranchId,
    IReadOnlyList<AgingDaySlabDto> DaySlabs,
    IReadOnlyList<AgingValueSlabDto> ValueSlabs,
    int? ExpectedVersion,
    string? Remarks,
    string ActingAdmin) : IRequest<AgingBucketConfigResponse>;
