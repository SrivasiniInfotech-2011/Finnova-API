using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectionsReports.Schedules;

/// <summary>Polls for due report schedules and runs them (R12.1). Disable with CollectionsReports:SchedulerEnabled=false.</summary>
public sealed class ReportSchedulerWorker(
    IServiceScopeFactory scopes, IOptions<CollectionsReportOptions> options, ILogger<ReportSchedulerWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opt = options.Value;
        if (!opt.SchedulerEnabled)
        {
            logger.LogInformation("Report scheduler worker is disabled.");
            return;
        }
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(15, opt.SchedulerPollSeconds)));
        try
        {
            do { await PollOnceAsync(stoppingToken); }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public async Task PollOnceAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ReportScheduleRunner>().RunDueAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Report scheduler poll failed.");
        }
    }
}
