using Finnova.Models.Domain.Enums;
using Finnova.Repository.Interfaces;
using Finnova.Service.DebtCollection.Commands;
using Finnova.Service.DemandProcessing.Ports;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Finnova.Service.DebtCollection;

/// <summary>
/// Polls for the latest completed Demand period of each LOB and starts one assignment run per
/// Demand revision set (Assumption A12). Safe with several instances: the run key is unique.
/// </summary>
public sealed class DebtCollectorAutoAssignmentWorker(
    IServiceScopeFactory scopes,
    IOptions<DebtCollectionOptions> options,
    ILogger<DebtCollectorAutoAssignmentWorker> logger) : BackgroundService
{
    public const string SystemActor = "system:auto-assignment";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opt = options.Value;
        if (!opt.Enabled)
        {
            logger.LogInformation("Debt collector auto-assignment worker is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(30, opt.PollIntervalSeconds)));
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
            var source = scope.ServiceProvider.GetRequiredService<IOverdueAccountSource>();
            var repository = scope.ServiceProvider.GetRequiredService<IDebtCollectionRepository>();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var local = TimeZoneInfo.ConvertTimeFromUtc(clock.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));
            var today = DateOnly.FromDateTime(local);
            var startAfter = TimeOnly.TryParse(options.Value.StartAfterLocalTime, out var t) ? t : new TimeOnly(1, 0);
            if (TimeOnly.FromDateTime(local) < startAfter) return;   // too early in the day

            foreach (var period in await source.ListLatestCompletedPerLobAsync(ct))
            {
                if (period.RunDate >= today) continue;   // wait for the day after the Demand Run Date
                var key = period.IdempotencyKey;
                var existing = await repository.GetRunByKeyAsync(key, ct);
                if (existing is { Status: AssignmentRunStatus.Completed or AssignmentRunStatus.CompletedWithExceptions })
                    continue;

                try
                {
                    await mediator.Send(new StartAssignmentRunCommand(
                        period.LineOfBusinessId, period.Year, period.Month, null, false, key,
                        AssignmentRunTrigger.Scheduler, SystemActor, Guid.NewGuid().ToString("N")), ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Auto-assignment run failed for LOB {Lob} period {Year}-{Month}.",
                        period.LineOfBusinessId, period.Year, period.Month);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Debt collector auto-assignment poll failed.");
        }
    }
}
