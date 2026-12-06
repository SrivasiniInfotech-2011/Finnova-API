using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectionsReports.Export;
using Finnova.Service.CollectionsReports.Reports;
using Finnova.Service.DemandProcessing.Ports;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectionsReports.Schedules;

/// <summary>R12: claims an occurrence, builds the report, exports and stores the files, records the run. E-mail delivery is deferred.</summary>
public sealed class ReportScheduleRunner(
    IReportScheduleRepository schedules, IReportGenerator generator, IReportExportService exporter,
    IClock clock, IOptions<CollectionsReportOptions> options, ILogger<ReportScheduleRunner> logger)
{
    public const string SystemActor = "system:report-scheduler";

    /// <summary>Runs the due schedules. Returns how many occurrences were executed.</summary>
    public async Task<int> RunDueAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var ran = 0;
        foreach (var s in await schedules.GetDueAsync(now, 20, ct))
        {
            var scheduledFor = s.NextRunUtc!.Value;
            var waited = now - scheduledFor;
            if (generator.UsesSnapshots(s.ReportKey)
                && waited < TimeSpan.FromHours(options.Value.MaxSnapshotWaitHours)
                && !await generator.IsSnapshotReadyAsync(ct))
                continue;   // wait for the nightly snapshot (Assumption A23)
            if (await ExecuteAsync(s, scheduledFor, ReportRunTrigger.Scheduler, SystemActor, ct) is not null) ran++;
        }
        return ran;
    }

    /// <summary>Returns the stored run, or null when another instance already holds this occurrence.</summary>
    public async Task<ReportScheduleRun?> ExecuteAsync(
        ReportSchedule s, DateTime scheduledForUtc, ReportRunTrigger trigger, string actor, CancellationToken ct)
    {
        var formats = ScheduleMapper.FormatNames(s.Formats);
        var run = new ReportScheduleRun
        {
            ScheduleId = s.Id, ScheduledForUtc = scheduledForUtc, Trigger = trigger, Status = ReportRunStatus.Running,
            StartedAtUtc = clock.UtcNow, Formats = string.Join(',', formats), Actor = actor
        };
        if (!await schedules.TryAddRunAsync(run, ct)) return null;

        try
        {
            var today = ReportClock.Today(clock);
            var (from, to) = ReportDatePresets.Resolve(s.DatePreset, today);
            var filters = ScheduleMapper.ReadFilters(s.FiltersJson) with { From = from, To = to, AsOn = to };
            var table = await generator.BuildAsync(s.ReportKey, filters, ct);

            var files = new List<ReportScheduleRunFile>();
            foreach (var name in formats)
            {
                var format = Enum.Parse<ReportFormats>(name);
                var file = exporter.Export(table, format, today);
                if (file.Content.Length > options.Value.MaxFileMegabytes * 1024L * 1024L)
                    throw new CollectionsReportValidationException(
                        $"A file is larger than {options.Value.MaxFileMegabytes} MB. Choose fewer formats or narrower filters.");
                files.Add(new ReportScheduleRunFile
                {
                    RunId = run.Id, Format = format, FileName = file.FileName, ContentType = file.ContentType,
                    SizeBytes = file.Content.Length, Content = file.Content
                });
            }
            schedules.AddRunFiles(files);

            run.Status = ReportRunStatus.Succeeded;
            run.RowCount = table.TotalRows;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            run.Status = ReportRunStatus.Failed;
            run.FailureReason = SafeReason(ex);
            logger.LogError(ex, "Report schedule {ScheduleId} failed.", s.Id);
        }

        var now = clock.UtcNow;
        run.CompletedAtUtc = now;
        s.LastRunUtc = now;
        s.LastStatus = run.Status;
        if (trigger == ReportRunTrigger.Scheduler)
            s.NextRunUtc = ReportScheduleCalculator.NextRunUtc(s.Frequency, s.StartDate, s.TimeOfDay, scheduledForUtc > now ? scheduledForUtc : now);
        await schedules.SaveChangesAsync(ct);
        return run;
    }

    private static string SafeReason(Exception ex)
    {
        var text = ex is CollectionsReportValidationException or CollectionsReportConflictException
                       or CollectionsReportNotFoundException
            ? ex.Message
            : "Unexpected error. See the server log.";
        return text.Length > 300 ? text[..300] : text;
    }
}
