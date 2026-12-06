using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Finnova.Tests.Integration;

/// <summary>Host wiring, authorization, gateway-shaped routes and error codes for FINNOVA-73.</summary>
public class CollectionsReportsApiTests : IClassFixture<SystemAdminAppFactory>
{
    private readonly SystemAdminAppFactory _factory;
    public CollectionsReportsApiTests(SystemAdminAppFactory factory) => _factory = factory;

    private HttpClient Client(string? token = null)
    {
        var c = _factory.CreateClient();
        if (token is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    public static IEnumerable<object[]> Endpoints() => new[]
    {
        new object[] { "GET", "/api/collections-reports/references" },
        new object[] { "GET", "/api/collections-reports/catalog" },
        new object[] { "GET", "/api/collections-reports/reports/od-status" },
        new object[] { "GET", "/api/collections-reports/schedules" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_WithoutToken_Returns401(string method, string url) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client().SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode);

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_WithoutProgramAccess_Returns403(string method, string url) =>
        Assert.Equal(HttpStatusCode.Forbidden,
            (await Client(DevJwt.NoRole()).SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode);

    private static async Task<string?> CodeOf(HttpResponseMessage r)
    {
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    [Fact]
    public async Task Catalog_ListsTheSixReports()
    {
        var r = await Client(DevJwt.SystemAdmin()).GetAsync("/api/collections-reports/catalog");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(6, (await r.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());
    }

    [Fact]
    public async Task UnknownReport_Returns404WithCrpCode()
    {
        var r = await Client(DevJwt.SystemAdmin()).GetAsync("/api/collections-reports/reports/nope");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal("ERR-CRP-404", await CodeOf(r));
    }

    [Fact]
    public async Task OdSummary_WithoutDates_Returns400WithCrpCode()
    {
        var r = await Client(DevJwt.SystemAdmin()).GetAsync("/api/collections-reports/reports/od-summary");
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("ERR-CRP-400", await CodeOf(r));
    }

    [Fact]
    public async Task ChequeReturnReport_ExportsCsv()
    {
        var r = await Client(DevJwt.SystemAdmin()).GetAsync("/api/collections-reports/reports/cheque-return-daily/export?format=csv");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("text/csv", r.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Schedule_InvalidTime_Returns400_AndValidCreateThenDuplicateIs409()
    {
        var c = Client(DevJwt.SystemAdmin());
        object Body(string name, string time) => new
        {
            name, reportKey = "cheque-return-dc-wise", filters = new { }, datePreset = "Yesterday", frequency = "Daily",
            startDate = "2026-12-01", timeOfDay = time, formats = new[] { "Excel" }, isActive = true
        };

        var bad = await c.PostAsJsonAsync("/api/collections-reports/schedules", Body("Daily DC Wise Cheque Return Report", "25:99"));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("ERR-CRP-400", await CodeOf(bad));

        var ok = await c.PostAsJsonAsync("/api/collections-reports/schedules", Body("Daily DC Wise Cheque Return Report", "08:00"));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        Assert.NotNull((await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("nextRunUtc").GetString());

        var dup = await c.PostAsJsonAsync("/api/collections-reports/schedules", Body("Daily DC Wise Cheque Return Report", "08:00"));
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Equal("ERR-CRP-409", await CodeOf(dup));
    }

    [Fact]
    public async Task RunNow_StoresTheFile_AndItCanBeDownloaded()
    {
        var c = Client(DevJwt.SystemAdmin());
        var created = await c.PostAsJsonAsync("/api/collections-reports/schedules", new
        {
            name = "Run now file", reportKey = "cheque-return-dc-wise", filters = new { }, datePreset = "Yesterday", frequency = "Daily",
            startDate = "2026-12-01", timeOfDay = "08:00", formats = new[] { "Csv" }, isActive = true
        });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var run = await c.PostAsync($"/api/collections-reports/schedules/{id}/run-now", null);
        Assert.Equal(HttpStatusCode.OK, run.StatusCode);
        var body = await run.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Succeeded", body.GetProperty("status").GetString());
        var runId = body.GetProperty("id").GetGuid();
        Assert.Equal("Csv", body.GetProperty("files")[0].GetProperty("format").GetString());

        var file = await c.GetAsync($"/api/collections-reports/schedules/{id}/runs/{runId}/files/csv");
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.StartsWith("\uFEFF", await file.Content.ReadAsStringAsync());

        var missing = await c.GetAsync($"/api/collections-reports/schedules/{id}/runs/{runId}/files/pdf");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
