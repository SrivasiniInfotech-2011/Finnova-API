using Finnova.Repository.Interfaces;
using Finnova.Service.DemandProcessing.Ports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectionsReports.Snapshots;

/// <summary>
/// Builds the Overdue Snapshot of each LOB's latest completed monthly Demand period on a business day after the
/// Demand Run Date, from the configured local time (default 01:00), so reports are ready by that afternoon (A4).
/// Safe with several instances: a second builder finds the same source key and does nothing.
/// </summary>
public sealed class OdSnapshotWorker(
    IServiceScopeFactory scopes, IOptions<CollectionsReportOptions> options, ILogger<OdSnapshotWorker> logger) : BackgroundService
{
    public const string SystemActor = "system:od-snapshot";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opt = options.Value;
        if (!opt.SnapshotWorkerEnabled)
        {
            logger.LogInformation("Overdue snapshot worker is disabled.");
            return;
        }
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(30, opt.SnapshotPollIntervalSeconds)));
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
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var local = ReportClock.LocalNow(clock);
            var startAfter = TimeOnly.TryParse(options.Value.SnapshotStartAfterLocalTime, out var t) ? t : new TimeOnly(1, 0);
            if (TimeOnly.FromDateTime(local) < startAfter) return;
            var today = DateOnly.FromDateTime(local);

            var source = scope.ServiceProvider.GetRequiredService<IOverdueAccountSource>();
            var builder = scope.ServiceProvider.GetRequiredService<OdSnapshotBuilder>();
            foreach (var period in await source.ListLatestCompletedPerLobAsync(ct))
            {
                if (period.RunDate >= today) continue;   // wait for the day after the Demand Run Date
                try { await builder.BuildAsync(period, SystemActor, ct); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Overdue snapshot build failed for LOB {Lob} period {Year}-{Month}.",
                        period.LineOfBusinessId, period.Year, period.Month);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Overdue snapshot poll failed.");
        }
    }
}
