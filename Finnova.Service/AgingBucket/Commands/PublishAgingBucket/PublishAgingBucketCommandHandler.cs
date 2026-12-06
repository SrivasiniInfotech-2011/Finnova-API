using Finnova.Models.Contracts.AgingBucket;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.AgingBucket.Rules;
using Finnova.Service.Mappers;
using MediatR;
using Microsoft.Extensions.Options;

namespace Finnova.Service.AgingBucket.Commands.PublishAgingBucket;

public class PublishAgingBucketCommandHandler(
    IAgingBucketRepository repository,
    ILineOfBusinessReferencePort lobPort,
    IBranchReferencePort branchPort,
    IOptions<AgingBucketOptions> options)
    : IRequestHandler<PublishAgingBucketCommand, AgingBucketConfigResponse>
{
    public async Task<AgingBucketConfigResponse> Handle(PublishAgingBucketCommand request, CancellationToken ct)
    {
        var errors = new List<string>();
        var scopeError = AgingBucketRules.ValidateScope(options.Value.ScopeMode, request.LineOfBusinessId, request.BranchId);
        if (scopeError is not null) errors.Add(scopeError);
        if (request.LineOfBusinessId is { } lob && !await lobPort.ExistsActiveAsync(lob, ct))
            errors.Add("Line of Business was not found or is inactive.");
        if (request.BranchId is { } branch && !await branchPort.ExistsActiveAsync(branch, ct))
            errors.Add("Branch was not found or is inactive.");

        // A day slab code keeps one Category across scopes, so rules and reports read it the same everywhere.
        var otherScopes = (await repository.GetAllCurrentAsync(ct))
            .Where(c => c.LineOfBusinessId != request.LineOfBusinessId || c.BranchId != request.BranchId);
        var known = new Dictionary<string, Models.Domain.Enums.BucketCategory>(StringComparer.Ordinal);
        foreach (var slab in otherScopes.SelectMany(c => c.DaySlabs))
            known.TryAdd(slab.Code, slab.Category);
        foreach (var d in request.DaySlabs)
        {
            var code = d.Code.Trim();
            if (known.TryGetValue(code, out var category) && category != d.Category)
                errors.Add($"Day slab code '{code}' is used with Category {category} in another scope; use the same Category or another code.");
        }

        if (errors.Count > 0) throw new FluentValidation.ValidationException(string.Join(" ", errors));

        var next = new AgingBucketConfig
        {
            LineOfBusinessId = request.LineOfBusinessId,
            BranchId = request.BranchId,
            Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
            CreatedBy = request.ActingAdmin,
            CreatedAtUtc = DateTime.UtcNow,
        };

        var order = 0;
        foreach (var d in request.DaySlabs.OrderBy(d => d.FromDay))
            next.DaySlabs.Add(new AgingDaySlab
            {
                Code = d.Code.Trim(), Description = d.Description!.Trim(), FromDay = d.FromDay, ToDay = d.ToDay,
                Category = d.Category, SortOrder = order++,
            });

        order = 0;
        foreach (var v in request.ValueSlabs)
            next.ValueSlabs.Add(new AgingValueSlab
            {
                Severity = v.Severity, FromValue = v.FromValue, ToValue = v.ToValue, SortOrder = order++,
            });

        await repository.PublishAsync(next, request.ExpectedVersion, ct);
        return next.ToResponse();
    }
}
