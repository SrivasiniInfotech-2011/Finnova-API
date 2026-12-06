using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectionsReports;
using Finnova.Service.CollectionsReports.Export;
using Finnova.Service.CollectionsReports.Reports;
using Finnova.Service.CollectionsReports.Schedules;
using Finnova.Service.DemandProcessing.Ports;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Finnova.Tests.Unit;

public class ReportScheduleRunnerTests
{
    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow { get; set; } = new(2026, 12, 7, 2, 31, 0, DateTimeKind.Utc);   // 08:01 India time
    }

    private static ReportSchedule Schedule() => new()
    {
        Name = "Daily DC Wise Cheque Return Report", ReportKey = "cheque-return-dc-wise", DatePreset = ReportDatePreset.Yesterday,
        Frequency = ReportFrequency.Daily, StartDate = new DateOnly(2026, 12, 1), TimeOfDay = new TimeOnly(8, 0),
        Formats = ReportFormats.Csv, IsActive = true,
        NextRunUtc = new DateTime(2026, 12, 7, 2, 30, 0, DateTimeKind.Utc)
    };

    private static readonly ReportTable Table = new("cheque-return-dc-wise", "Cheque Return Register", new[] { "From: 2026-12-06" },
        new[] { new ReportColumn("a", "A", "text") }, new List<object?[]> { new object?[] { "x" } }, null, Array.Empty<string>(), 1, false);

    private sealed record Host(
        ReportScheduleRunner Runner, Mock<IReportScheduleRepository> Repo,
        Mock<IReportGenerator> Generator, List<ReportScheduleRun> Runs, List<ReportScheduleRunFile> Files);

    private static Host NewHost(bool claim = true, bool snapshotReady = true, bool usesSnapshots = false)
    {
        var runs = new List<ReportScheduleRun>();
        var files = new List<ReportScheduleRunFile>();
        var repo = new Mock<IReportScheduleRepository>();
        repo.Setup(r => r.TryAddRunAsync(It.IsAny<ReportScheduleRun>(), It.IsAny<CancellationToken>()))
            .Callback<ReportScheduleRun, CancellationToken>((run, _) => runs.Add(run)).ReturnsAsync(claim);
        repo.Setup(r => r.AddRunFiles(It.IsAny<IEnumerable<ReportScheduleRunFile>>()))
            .Callback<IEnumerable<ReportScheduleRunFile>>(f => files.AddRange(f));
        var generator = new Mock<IReportGenerator>();
        generator.Setup(g => g.BuildAsync(It.IsAny<string>(), It.IsAny<ReportFilters>(), It.IsAny<CancellationToken>())).ReturnsAsync(Table);
        generator.Setup(g => g.UsesSnapshots(It.IsAny<string>())).Returns(usesSnapshots);
        generator.Setup(g => g.IsSnapshotReadyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(snapshotReady);
        var opts = Options.Create(new CollectionsReportOptions());
        var runner = new ReportScheduleRunner(repo.Object, generator.Object,
            new ReportExportService(new IReportExporter[] { new CsvReportExporter() }, opts),
            new FixedClock(), opts, NullLogger<ReportScheduleRunner>.Instance);
        return new Host(runner, repo, generator, runs, files);
    }

    [Fact]
    public async Task Due_Schedule_StoresTheFile_AndMovesToTomorrow()
    {
        var host = NewHost();
        var schedule = Schedule();
        host.Repo.Setup(r => r.GetDueAsync(It.IsAny<DateTime>(), 20, It.IsAny<CancellationToken>())).ReturnsAsync(new List<ReportSchedule> { schedule });

        var ran = await host.Runner.RunDueAsync(default);

        Assert.Equal(1, ran);
        var file = Assert.Single(host.Files);
        Assert.Equal("cheque-return-dc-wise-20261207.csv", file.FileName);
        Assert.Equal(ReportFormats.Csv, file.Format);
        Assert.Equal(host.Runs.Single().Id, file.RunId);
        Assert.True(file.Content.Length > 0);
        Assert.Equal(ReportRunStatus.Succeeded, host.Runs.Single().Status);
        Assert.Equal(new DateTime(2026, 12, 8, 2, 30, 0, DateTimeKind.Utc), schedule.NextRunUtc);
        Assert.Equal(ReportRunStatus.Succeeded, schedule.LastStatus);
        // the Yesterday preset reached the report
        host.Generator.Verify(g => g.BuildAsync("cheque-return-dc-wise",
            It.Is<ReportFilters>(f => f.From == new DateOnly(2026, 12, 6) && f.To == new DateOnly(2026, 12, 6)), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task LostClaim_StoresNothing()
    {
        var host = NewHost(claim: false);
        var result = await host.Runner.ExecuteAsync(Schedule(), new DateTime(2026, 12, 7, 2, 30, 0, DateTimeKind.Utc),
            ReportRunTrigger.Scheduler, "t", default);
        Assert.Null(result);
        Assert.Empty(host.Files);
    }

    [Fact]
    public async Task ReportFailure_RecordsAFailedRun_AndKeepsTheScheduleActive()
    {
        var host = NewHost();
        host.Generator.Setup(g => g.BuildAsync(It.IsAny<string>(), It.IsAny<ReportFilters>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Finnova.Models.Domain.Exceptions.CollectionsReportConflictException("Aging buckets are not configured."));
        var schedule = Schedule();

        var run = await host.Runner.ExecuteAsync(schedule, schedule.NextRunUtc!.Value, ReportRunTrigger.Scheduler, "t", default);

        Assert.Equal(ReportRunStatus.Failed, run!.Status);
        Assert.Equal("Aging buckets are not configured.", run.FailureReason);
        Assert.Empty(host.Files);
        Assert.True(schedule.IsActive);
        Assert.NotNull(schedule.NextRunUtc);
    }

    [Fact]
    public async Task SnapshotReport_WaitsUntilTheSnapshotExists()
    {
        var host = NewHost(snapshotReady: false, usesSnapshots: true);
        host.Repo.Setup(r => r.GetDueAsync(It.IsAny<DateTime>(), 20, It.IsAny<CancellationToken>())).ReturnsAsync(new List<ReportSchedule> { Schedule() });
        Assert.Equal(0, await host.Runner.RunDueAsync(default));
        Assert.Empty(host.Runs);
    }

    [Fact]
    public async Task ManualRun_DoesNotMoveTheNextRun()
    {
        var host = NewHost();
        var schedule = Schedule();
        var before = schedule.NextRunUtc;
        await host.Runner.ExecuteAsync(schedule, new DateTime(2026, 12, 7, 2, 31, 0, DateTimeKind.Utc), ReportRunTrigger.Manual, "u", default);
        Assert.Equal(before, schedule.NextRunUtc);
    }
}
