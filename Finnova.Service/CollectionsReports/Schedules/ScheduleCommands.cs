using FluentValidation;
using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Contracts.Common;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectionsReports.Reports;
using Finnova.Service.DemandProcessing.Ports;
using MediatR;

namespace Finnova.Service.CollectionsReports.Schedules;

/// <summary>Shared by create and update (R11.2).</summary>
public class ReportScheduleRequestValidator : AbstractValidator<ReportScheduleRequest>
{
    public ReportScheduleRequestValidator()
    {
        RuleFor(x => x.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Name is required.")
            .Must(n => (n ?? string.Empty).Trim().Length <= 100).WithMessage("Name must not exceed 100 characters.");
        RuleFor(x => x.ReportKey).Must(k => ReportKeys.All.Contains(k)).WithMessage("Report is not valid.");
        RuleFor(x => x.Filters).NotNull().WithMessage("Filters are required.");
        RuleFor(x => x.Filters.GroupBy).Must(g => string.IsNullOrWhiteSpace(g)
                || ReportRules.GroupByOptions.Contains(g.Trim(), StringComparer.OrdinalIgnoreCase))
            .When(x => x.Filters is not null).WithMessage("Group by is not valid.");
        RuleFor(x => x.StartDate).NotEqual(default(DateOnly)).WithMessage("Start date is required.");
        RuleFor(x => x.TimeOfDay).Must(t => TimeOnly.TryParseExact(t, ScheduleMapper.TimeFormat, out _))
            .WithMessage("Time must be in HH:mm format.");
        RuleFor(x => x.Formats).Must(f => f is { Count: > 0 }
                && f.All(n => Enum.TryParse<Finnova.Models.Domain.Enums.ReportFormats>(n, true, out var v)
                              && v != Finnova.Models.Domain.Enums.ReportFormats.None && !n.Contains(',')))
            .WithMessage("Choose at least one format (Excel, Pdf, Csv).");
    }
}

public sealed record CreateReportScheduleCommand(ReportScheduleRequest Body, string Actor) : IRequest<ReportScheduleResponse>;

public class CreateReportScheduleCommandValidator : AbstractValidator<CreateReportScheduleCommand>
{
    public CreateReportScheduleCommandValidator() =>
        RuleFor(x => x.Body).NotNull().SetValidator(new ReportScheduleRequestValidator());
}

public class CreateReportScheduleCommandHandler(IReportScheduleRepository repository, IClock clock)
    : IRequestHandler<CreateReportScheduleCommand, ReportScheduleResponse>
{
    public async Task<ReportScheduleResponse> Handle(CreateReportScheduleCommand request, CancellationToken ct)
    {
        var b = request.Body;
        if (await repository.NameExistsAsync(b.Name, null, ct))
            throw new CollectionsReportConflictException("A schedule with this name already exists.");
        var now = clock.UtcNow;
        var s = new ReportSchedule { CreatedAtUtc = now, CreatedBy = request.Actor };
        Apply(s, b, request.Actor, now);
        repository.Add(s);
        await repository.SaveChangesAsync(ct);
        return ScheduleMapper.ToResponse(s);
    }

    internal static void Apply(ReportSchedule s, ReportScheduleRequest b, string actor, DateTime now)
    {
        s.Name = b.Name.Trim();
        s.ReportKey = b.ReportKey;
        s.FiltersJson = ScheduleMapper.WriteFilters(b.Filters);
        s.DatePreset = b.DatePreset;
        s.Frequency = b.Frequency;
        s.StartDate = b.StartDate;
        s.TimeOfDay = TimeOnly.ParseExact(b.TimeOfDay, ScheduleMapper.TimeFormat);
        s.Formats = ScheduleMapper.ParseFormats(b.Formats);
        s.IsActive = b.IsActive;
        s.UpdatedBy = actor;
        s.UpdatedAtUtc = now;
        s.NextRunUtc = b.IsActive
            ? ReportScheduleCalculator.NextRunUtc(s.Frequency, s.StartDate, s.TimeOfDay, now)
            : null;
    }
}

public sealed record UpdateReportScheduleCommand(Guid Id, ReportScheduleRequest Body, string Actor) : IRequest<ReportScheduleResponse>;

public class UpdateReportScheduleCommandValidator : AbstractValidator<UpdateReportScheduleCommand>
{
    public UpdateReportScheduleCommandValidator() =>
        RuleFor(x => x.Body).NotNull().SetValidator(new ReportScheduleRequestValidator());
}

public class UpdateReportScheduleCommandHandler(IReportScheduleRepository repository, IClock clock)
    : IRequestHandler<UpdateReportScheduleCommand, ReportScheduleResponse>
{
    public async Task<ReportScheduleResponse> Handle(UpdateReportScheduleCommand request, CancellationToken ct)
    {
        var s = await repository.GetAsync(request.Id, ct) ?? throw new CollectionsReportNotFoundException("Schedule was not found.");
        if (await repository.NameExistsAsync(request.Body.Name, s.Id, ct))
            throw new CollectionsReportConflictException("A schedule with this name already exists.");
        CreateReportScheduleCommandHandler.Apply(s, request.Body, request.Actor, clock.UtcNow);
        await repository.SaveChangesAsync(ct);
        return ScheduleMapper.ToResponse(s);
    }
}

public sealed record SetReportScheduleActiveCommand(Guid Id, bool Active, string Actor) : IRequest<ReportScheduleResponse>;

public class SetReportScheduleActiveCommandHandler(IReportScheduleRepository repository, IClock clock)
    : IRequestHandler<SetReportScheduleActiveCommand, ReportScheduleResponse>
{
    public async Task<ReportScheduleResponse> Handle(SetReportScheduleActiveCommand request, CancellationToken ct)
    {
        var s = await repository.GetAsync(request.Id, ct) ?? throw new CollectionsReportNotFoundException("Schedule was not found.");
        var now = clock.UtcNow;
        s.IsActive = request.Active;
        s.NextRunUtc = request.Active ? ReportScheduleCalculator.NextRunUtc(s.Frequency, s.StartDate, s.TimeOfDay, now) : null;
        s.UpdatedBy = request.Actor;
        s.UpdatedAtUtc = now;
        await repository.SaveChangesAsync(ct);
        return ScheduleMapper.ToResponse(s);
    }
}

public sealed record RunReportScheduleNowCommand(Guid Id, string Actor) : IRequest<ReportScheduleRunResponse>;

public class RunReportScheduleNowCommandHandler(IReportScheduleRepository repository, ReportScheduleRunner runner, IClock clock)
    : IRequestHandler<RunReportScheduleNowCommand, ReportScheduleRunResponse>
{
    public async Task<ReportScheduleRunResponse> Handle(RunReportScheduleNowCommand request, CancellationToken ct)
    {
        var s = await repository.GetAsync(request.Id, ct) ?? throw new CollectionsReportNotFoundException("Schedule was not found.");
        var run = await runner.ExecuteAsync(s, clock.UtcNow, Finnova.Models.Domain.Enums.ReportRunTrigger.Manual, request.Actor, ct)
                  ?? throw new CollectionsReportConflictException("The schedule is already running. Try again in a moment.");
        var files = await repository.GetRunFileInfosAsync(new[] { run.Id }, ct);
        return ScheduleMapper.ToResponse(run, files.GetValueOrDefault(run.Id));
    }
}

public sealed record GetReportSchedulesQuery(int Page, int PageSize) : IRequest<PaginatedResponse<ReportScheduleResponse>>;

public class GetReportSchedulesQueryValidator : AbstractValidator<GetReportSchedulesQuery>
{
    public GetReportSchedulesQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetReportSchedulesQueryHandler(IReportScheduleRepository repository)
    : IRequestHandler<GetReportSchedulesQuery, PaginatedResponse<ReportScheduleResponse>>
{
    public async Task<PaginatedResponse<ReportScheduleResponse>> Handle(GetReportSchedulesQuery request, CancellationToken ct)
    {
        var (items, total) = await repository.SearchAsync(request.Page, request.PageSize, ct);
        return new PaginatedResponse<ReportScheduleResponse>(
            items.Select(ScheduleMapper.ToResponse).ToList(), total, request.Page, request.PageSize,
            (int)Math.Ceiling(total / (double)request.PageSize));
    }
}

public sealed record GetReportScheduleQuery(Guid Id) : IRequest<ReportScheduleResponse>;

public class GetReportScheduleQueryHandler(IReportScheduleRepository repository)
    : IRequestHandler<GetReportScheduleQuery, ReportScheduleResponse>
{
    public async Task<ReportScheduleResponse> Handle(GetReportScheduleQuery request, CancellationToken ct) =>
        ScheduleMapper.ToResponse(await repository.GetAsync(request.Id, ct)
                                  ?? throw new CollectionsReportNotFoundException("Schedule was not found."));
}

public sealed record GetReportScheduleRunsQuery(Guid Id, int Page, int PageSize) : IRequest<PaginatedResponse<ReportScheduleRunResponse>>;

public class GetReportScheduleRunsQueryValidator : AbstractValidator<GetReportScheduleRunsQuery>
{
    public GetReportScheduleRunsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetReportScheduleRunsQueryHandler(IReportScheduleRepository repository)
    : IRequestHandler<GetReportScheduleRunsQuery, PaginatedResponse<ReportScheduleRunResponse>>
{
    public async Task<PaginatedResponse<ReportScheduleRunResponse>> Handle(GetReportScheduleRunsQuery request, CancellationToken ct)
    {
        if (await repository.GetAsync(request.Id, ct) is null) throw new CollectionsReportNotFoundException("Schedule was not found.");
        var (items, total) = await repository.SearchRunsAsync(request.Id, request.Page, request.PageSize, ct);
        var files = await repository.GetRunFileInfosAsync(items.Select(r => r.Id).ToList(), ct);
        return new PaginatedResponse<ReportScheduleRunResponse>(
            items.Select(r => ScheduleMapper.ToResponse(r, files.GetValueOrDefault(r.Id))).ToList(), total, request.Page, request.PageSize,
            (int)Math.Ceiling(total / (double)request.PageSize));
    }
}

public sealed record GetReportRunFileQuery(Guid ScheduleId, Guid RunId, string Format) : IRequest<ReportFileResult>;

public class GetReportRunFileQueryHandler(IReportScheduleRepository repository)
    : IRequestHandler<GetReportRunFileQuery, ReportFileResult>
{
    public async Task<ReportFileResult> Handle(GetReportRunFileQuery request, CancellationToken ct)
    {
        if (!Enum.TryParse<Finnova.Models.Domain.Enums.ReportFormats>(request.Format, true, out var format)
            || format == Finnova.Models.Domain.Enums.ReportFormats.None)
            throw new CollectionsReportValidationException("Format is not valid.");
        var f = await repository.GetRunFileAsync(request.ScheduleId, request.RunId, format, ct)
                ?? throw new CollectionsReportNotFoundException("The file was not found.");
        return new ReportFileResult(f.Content, f.ContentType, f.FileName);
    }
}
