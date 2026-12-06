using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectionsReports;
using Finnova.Service.CollectionsReports.Ports;
using Finnova.Service.CollectionsReports.Reports;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Finnova.Tests.Unit;

public class CollectionsReportsReportTests
{
    private static readonly Guid Lob = Guid.NewGuid();
    private static readonly Guid Branch = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 10, 31);
    private static IOptions<CollectionsReportOptions> Opt() => Options.Create(new CollectionsReportOptions());

    /// <summary>The Jira example slabs (Assumption A5), as the product owner would publish them.</summary>
    private static AgingBucketConfig JiraSlabs() => new()
    {
        VersionNumber = 1, IsCurrent = true,
        DaySlabs =
        {
            new AgingDaySlab { Code = "B1", Description = "0-30 days", FromDay = 0, ToDay = 30, Category = BucketCategory.Dlinq, SortOrder = 1 },
            new AgingDaySlab { Code = "B2", Description = "31-60 days", FromDay = 31, ToDay = 60, Category = BucketCategory.Dlinq, SortOrder = 2 },
            new AgingDaySlab { Code = "B3", Description = "61-90 days", FromDay = 61, ToDay = 90, Category = BucketCategory.Dlinq, SortOrder = 3 },
            new AgingDaySlab { Code = "B4", Description = "91-180 days", FromDay = 91, ToDay = 180, Category = BucketCategory.Legal, SortOrder = 4 },
            new AgingDaySlab { Code = "B5", Description = "181-365 days", FromDay = 181, ToDay = 365, Category = BucketCategory.Legal, SortOrder = 5 },
            new AgingDaySlab { Code = "B6", Description = ">365 days", FromDay = 366, ToDay = 99999, Category = BucketCategory.Wrtoff, SortOrder = 6 },
        }
    };

    private static OdRow Row(int n, int daysPastDue, decimal amount, DateOnly? asOf = null) => new(
        new Guid(n, 0, 0, new byte[8]), Branch, Lob, $"AC{n:D3}", $"Customer {n}",
        (asOf ?? Today).AddDays(-daysPastDue), 0m, amount, 0m, 0m, new DateOnly(2026, 10, 3), 2026, 9);

    private static (Mock<ICollectionsReportRepository> Repo, OdReportData Data) Setup(params OdRow[] rows)
    {
        var header = new OdSnapshot
        {
            LineOfBusinessId = Lob, PeriodYear = 2026, PeriodMonth = 9, RunDate = new DateOnly(2026, 10, 2),
            AsOfDate = new DateOnly(2026, 10, 3), DemandSourceKey = "k", AccountCount = rows.Length
        };
        var repo = new Mock<ICollectionsReportRepository>();
        repo.Setup(r => r.GetSnapshotsInEffectAsync(It.IsAny<DateOnly>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OdSnapshot> { header });
        repo.Setup(r => r.GetSnapshotsByRunDateAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OdSnapshot> { header });
        repo.Setup(r => r.ReadRowsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);
        repo.Setup(r => r.GetActiveCollectorByAccountAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyDictionary<Guid, Guid>)new Dictionary<Guid, Guid>());
        repo.Setup(r => r.GetNamesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new ReportNames(
            new Dictionary<Guid, string> { [Lob] = "Retail" }, new Dictionary<Guid, string> { [Branch] = "BR1 - Branch One" },
            new Dictionary<Guid, string>()));
        var aging = new Mock<IAgingBucketRepository>();
        aging.Setup(a => a.GetAllCurrentAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<AgingBucketConfig> { JiraSlabs() });
        return (repo, new OdReportData(repo.Object, aging.Object, Opt()));
    }

    [Fact]
    public async Task DaysPastDue_PlacesAccountsInTheJiraSlabs()
    {
        var (repo, data) = Setup(Row(1, 10, 100m), Row(2, 45, 200m), Row(3, 400, 300m), Row(4, 30, 50m), Row(5, 31, 25m));
        var table = await new DaysPastDueReport(data, repo.Object).BuildAsync(new ReportFilters(AsOn: Today), Today, default);

        var row = Assert.Single(table.Rows);
        Assert.Equal("Retail", row[0]);
        Assert.Equal(2, row[1]);          // B1 accounts: 10 and 30 days
        Assert.Equal(150m, row[2]);       // B1 amount
        Assert.Equal(2, row[3]);          // B2: 31 and 45 days
        Assert.Equal(1, row[11]);         // B6: 400 days
        Assert.Equal(5, row[13]);         // total accounts
        Assert.Equal(675m, row[14]);      // total overdue
        Assert.Equal((int)Math.Round((10 + 45 + 400 + 30 + 31) / 5.0), row[^1]);
        Assert.Equal(5, table.Totals![13]);
    }

    [Fact]
    public async Task DaysPastDue_RejectsFutureDate_AndUnknownGroupBy()
    {
        var (repo, data) = Setup();
        var report = new DaysPastDueReport(data, repo.Object);
        await Assert.ThrowsAsync<CollectionsReportValidationException>(() => report.BuildAsync(new ReportFilters(AsOn: Today.AddDays(1)), Today, default));
        await Assert.ThrowsAsync<CollectionsReportValidationException>(() => report.BuildAsync(new ReportFilters(GroupBy: "Region"), Today, default));
    }

    [Fact]
    public async Task OdStatus_SortsByDpd_AndAddsTotals()
    {
        var (repo, data) = Setup(Row(1, 10, 100m), Row(2, 95, 200m));
        var table = await new OdStatusReport(data, repo.Object)
            .BuildAsync(new ReportFilters(AsOn: Today), Today, default);

        Assert.Equal("AC002", table.Rows[0][0]);
        Assert.Equal(95, table.Rows[0][6]);
        Assert.Equal("B4", table.Rows[0][7]);
        Assert.Equal("Legal", table.Rows[0][8]);
        Assert.Equal(300m, table.Totals![11]);
        Assert.Equal(15, table.Columns.Count);   // no asset, ROP or TCSMP columns
    }

    [Fact]
    public async Task OdStatus_WithoutAgingBuckets_Throws409Type()
    {
        var (repo, _) = Setup();
        var aging = new Mock<IAgingBucketRepository>();
        aging.Setup(a => a.GetAllCurrentAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<AgingBucketConfig>());
        var data = new OdReportData(repo.Object, aging.Object, Opt());
        await Assert.ThrowsAsync<CollectionsReportConflictException>(() =>
            new OdStatusReport(data, repo.Object).BuildAsync(new ReportFilters(), Today, default));
    }

    [Fact]
    public async Task OdSummary_RequiresDates_AndShowsOneBlockPerPeriod()
    {
        var (repo, data) = Setup(Row(1, 20, 100m, new DateOnly(2026, 10, 3)), Row(2, 70, 40m, new DateOnly(2026, 10, 3)));
        var report = new OdSummaryReport(data, repo.Object);
        await Assert.ThrowsAsync<CollectionsReportValidationException>(() => report.BuildAsync(new ReportFilters(), Today, default));

        var table = await report.BuildAsync(new ReportFilters(From: new DateOnly(2026, 1, 1), To: new DateOnly(2026, 10, 31)), Today, default);
        var row = Assert.Single(table.Rows);
        Assert.Equal("2026-09", row[0]);
        Assert.Equal("Retail", row[1]);
        Assert.NotNull(table.Totals);   // one period only
    }

    [Fact]
    public async Task NpaMovement_UsesTheThreshold_AndNetEqualsGrossWithoutProvision()
    {
        var (repo, _) = Setup(
            Row(1, 120, 500m, new DateOnly(2026, 9, 30)),    // NPA on both dates
            Row(2, 10, 900m, new DateOnly(2026, 9, 30)));    // never NPA
        var report = new NpaMovementReport(repo.Object, new NullProvisionAmountSource(), Opt());
        var table = await report.BuildAsync(new ReportFilters(From: new DateOnly(2026, 10, 1), To: new DateOnly(2026, 10, 31)), Today, default);

        var row = Assert.Single(table.Rows);
        Assert.Equal(500m, row[1]);   // opening: only the 120-day account (days on 30 Sep above 90)
        Assert.Equal(500m, row[6]);   // closing
        Assert.Equal(row[6], row[8]); // net = gross
        Assert.Contains(table.Notes, n => n.Contains("Net NPA equals Closing Gross NPA"));
    }
}
