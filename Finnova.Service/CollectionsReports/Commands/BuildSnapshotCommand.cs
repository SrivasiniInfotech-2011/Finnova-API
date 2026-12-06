using FluentValidation;
using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectionsReports.Snapshots;
using MediatR;

namespace Finnova.Service.CollectionsReports.Commands;

public sealed record BuildSnapshotCommand(Guid LineOfBusinessId, int? Year, int? Month, string Actor) : IRequest<SnapshotBuildResponse>;

public class BuildSnapshotCommandValidator : AbstractValidator<BuildSnapshotCommand>
{
    public BuildSnapshotCommandValidator()
    {
        RuleFor(x => x.LineOfBusinessId).NotEmpty().WithMessage("Line of Business is required.");
        RuleFor(x => x).Must(x => (x.Year is null) == (x.Month is null))
            .WithMessage("Period year and month must be supplied together.");
        RuleFor(x => x.Month).InclusiveBetween(1, 12).When(x => x.Month is not null).WithMessage("Month must be from 1 to 12.");
        RuleFor(x => x.Year).InclusiveBetween(2000, 2100).When(x => x.Year is not null).WithMessage("Year is not valid.");
    }
}

/// <summary>R2.6: manual build and backfill of one period, with the same code as the worker.</summary>
public class BuildSnapshotCommandHandler(
    IOverdueAccountSource source, ILineOfBusinessReferencePort lobPort, OdSnapshotBuilder builder)
    : IRequestHandler<BuildSnapshotCommand, SnapshotBuildResponse>
{
    public async Task<SnapshotBuildResponse> Handle(BuildSnapshotCommand request, CancellationToken ct)
    {
        if (!await lobPort.ExistsActiveAsync(request.LineOfBusinessId, ct))
            throw new CollectionsReportValidationException("Line of Business was not found or is inactive.");
        var period = request.Year is { } y && request.Month is { } m
            ? await source.FindCompletedAsync(request.LineOfBusinessId, y, m, ct)
            : await source.GetLatestCompletedAsync(request.LineOfBusinessId, ct);
        if (period is null)
            throw new CollectionsReportNotFoundException("No completed monthly Demand run exists for this Line of Business and period.");
        var result = await builder.BuildAsync(period, request.Actor, ct);
        return new SnapshotBuildResponse(period.LineOfBusinessId, period.Year, period.Month, result.Outcome,
            result.AccountCount, result.TotalOverdue, result.AsOfDate);
    }
}
