using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Finnova.Tests.Integration;

/// <summary>
/// Host wiring, authorization, gateway-shaped routes and error codes for the debt collection
/// features (FINNOVA-29): Aging Bucket Master, Debt Collector Master, auto-assignment, dues reassignment.
/// </summary>
public class DebtCollectionApiTests : IClassFixture<SystemAdminAppFactory>
{
    private readonly SystemAdminAppFactory _factory;
    public DebtCollectionApiTests(SystemAdminAppFactory factory) => _factory = factory;

    private HttpClient Client(string? token = null)
    {
        var c = _factory.CreateClient();
        if (token is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    public static IEnumerable<object[]> Endpoints() => new[]
    {
        new object[] { "GET", "/api/aging-bucket" },
        new object[] { "GET", "/api/aging-bucket/current" },
        new object[] { "GET", "/api/debt-collector-master" },
        new object[] { "GET", "/api/debt-collector-assignment/rules" },
        new object[] { "GET", "/api/debt-collector-assignment/runs" },
        new object[] { "GET", "/api/debt-collector-assignment/assignments" },
        new object[] { "GET", "/api/debt-collector-transfer/transfers" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_WithoutToken_Returns401(string method, string url)
        => Assert.Equal(HttpStatusCode.Unauthorized,
            (await Client().SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode);

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_WithoutProgramAccess_Returns403(string method, string url)
        => Assert.Equal(HttpStatusCode.Forbidden,
            (await Client(DevJwt.NoRole()).SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode);

    private static async Task<string?> CodeOf(HttpResponseMessage r)
    {
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    private static object Slabs(int? expectedVersion) => new
    {
        lineOfBusinessId = (Guid?)null,
        branchId = (Guid?)null,
        daySlabs = new[]
        {
            new { code = "B1", description = "0-30 days", fromDay = 0, toDay = 30, category = "Dlinq" },
            new { code = "B2", description = "31-999 days", fromDay = 31, toDay = 999, category = "Legal" },
        },
        valueSlabs = new object[]
        {
            new { severity = "Low", fromValue = 0, toValue = 10000 },
            new { severity = "Medium", fromValue = 10001, toValue = 50000 },
            new { severity = "High", fromValue = 50001, toValue = 200000 },
            new { severity = "VeryHigh", fromValue = 200001, toValue = (long?)null },
        },
        expectedVersion,
        remarks = "Initial slabs",
    };

    [Fact]
    public async Task AgingBucket_PublishThenRead_AndStaleVersionIs409()
    {
        var c = Client(DevJwt.SystemAdmin());

        var first = await c.PutAsJsonAsync("/api/aging-bucket", Slabs(null));
        if (first.StatusCode == HttpStatusCode.Conflict)            // another test in the class fixture published first
            first = await c.PutAsJsonAsync("/api/aging-bucket", Slabs(
                (await (await c.GetAsync("/api/aging-bucket")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("versionNumber").GetInt32()));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var version = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("versionNumber").GetInt32();

        var current = await c.GetAsync("/api/aging-bucket");
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        var body = await current.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(version, body.GetProperty("versionNumber").GetInt32());
        Assert.Equal("0-30 days", body.GetProperty("daySlabs")[0].GetProperty("description").GetString());

        var stale = await c.PutAsJsonAsync("/api/aging-bucket", Slabs(version - 1 == 0 ? null : version - 1));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("ERR-AGB-409", await CodeOf(stale));
    }

    [Fact]
    public async Task AgingBucket_OverlappingSlabs_Return400WithAgbCode()
    {
        var c = Client(DevJwt.SystemAdmin());
        var bad = new
        {
            daySlabs = new[]
            {
                new { code = "B1", description = "a", fromDay = 0, toDay = 30, category = "Dlinq" },
                new { code = "B2", description = "b", fromDay = 25, toDay = 60, category = "Dlinq" },
            },
            valueSlabs = Array.Empty<object>(),
        };
        var r = await c.PutAsJsonAsync("/api/aging-bucket", bad);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("ERR-AGB-400", await CodeOf(r));
        Assert.Contains("Day range overlaps with existing slab (0-30)", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CollectorMaster_InvalidCreate_Returns400WithDcmCode()
    {
        var r = await Client(DevJwt.SystemAdmin()).PostAsJsonAsync("/api/debt-collector-master",
            new { code = "", entityId = Guid.Empty, collectorType = "Employee" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("ERR-DCM-400", await CodeOf(r));
    }

    [Fact]
    public async Task AssignmentRun_UnknownLob_Returns400WithDcaCode()
    {
        var r = await Client(DevJwt.SystemAdmin()).PostAsJsonAsync("/api/debt-collector-assignment/runs",
            new { lineOfBusinessId = Guid.NewGuid(), dryRun = true });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("ERR-DCA-400", await CodeOf(r));
    }

    [Fact]
    public async Task TransferCandidates_UnknownCollector_Returns404WithDctCode()
    {
        var r = await Client(DevJwt.SystemAdmin()).GetAsync(
            $"/api/debt-collector-transfer/candidates?lineOfBusinessId={Guid.NewGuid()}&debtCollectorId={Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal("ERR-DCT-404", await CodeOf(r));
    }
}
