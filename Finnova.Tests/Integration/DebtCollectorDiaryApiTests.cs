using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Finnova.Tests.Integration;

/// <summary>Host wiring, authorization, routes and error codes of the Debt Collector Diary (FINNOVA-70).</summary>
public class DebtCollectorDiaryApiTests : IClassFixture<SystemAdminAppFactory>
{
    private readonly SystemAdminAppFactory _factory;
    public DebtCollectorDiaryApiTests(SystemAdminAppFactory factory) => _factory = factory;

    private HttpClient Client(string? token = null)
    {
        var c = _factory.CreateClient();
        if (token is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    public static IEnumerable<object[]> Endpoints() => new[]
    {
        new object[] { "GET", "/api/debt-collector-diary/references" },
        new object[] { "GET", "/api/debt-collector-diary/inbox" },
        new object[] { "GET", "/api/debt-collector-diary/outbox" },
        new object[] { "GET", "/api/debt-collector-diary/pending" },
        new object[] { "GET", "/api/debt-collector-diary/query?accountNumber=X" },
        new object[] { "POST", "/api/debt-collector-diary/remarks" },
        new object[] { "PUT", "/api/debt-collector-diary/remarks/00000000-0000-0000-0000-000000000001" },
        new object[] { "POST", "/api/debt-collector-diary/remarks/00000000-0000-0000-0000-000000000001/images" },
        new object[] { "GET", "/api/debt-collector-diary/remarks/00000000-0000-0000-0000-000000000001/images/00000000-0000-0000-0000-000000000002" },
        new object[] { "DELETE", "/api/debt-collector-diary/remarks/00000000-0000-0000-0000-000000000001/images/00000000-0000-0000-0000-000000000002" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_WithoutToken_Returns401(string method, string url)
        => Assert.Equal(HttpStatusCode.Unauthorized, (await Client().SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode);

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_WithoutProgramAccess_Returns403(string method, string url)
        => Assert.Equal(HttpStatusCode.Forbidden,
            (await Client(DevJwt.NoRole()).SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode);

    private static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private Guid SeedAccount(string number)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FinnovaDbContext>();
        if (!db.NumberingSchemes.Any(x => x.DocumentType == "DebtCollectorDiary"))
            db.NumberingSchemes.Add(new NumberingScheme
            {
                Code = "DCDIARY", Name = "Debt collector diary", DocumentType = "DebtCollectorDiary", FormatTemplate = "{SEQ}",
                SeqStart = 15557, SeqPadding = 5, Scope = NumberScope.Global,
            });
        var lob = new LineOfBusiness { LOB_Name = "LOB " + number, LOB_Description = "d" };
        var branch = new Location { Code = "B" + number, Name = "Branch " + number, Level = 5 };
        var acc = new LoanAccount
        {
            AccountNumber = number, AccountName = "n", CustomerNameSnapshot = "Customer " + number,
            LineOfBusinessId = lob.Id, BranchId = branch.Id, Status = AccountStatus.Active,
        };
        db.AddRange(lob, branch, acc);
        db.SaveChanges();
        return acc.Id;
    }

    private static object Body(Guid accountId, string action, string? date, string visibility = "General") => new
    {
        accountId, remarkType = "Collections", remarkSubType = "PTP", comments = "Customer promised to pay on Friday",
        actionType = action, visibility, nextActionDate = date,
    };

    [Fact]
    public async Task SelfFollowUp_Flow_GivesSequentialReferencesAndAPendingTask()
    {
        var accountId = SeedAccount("ACC-889021");
        var c = Client(DevJwt.SystemAdmin());
        var due = DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd");

        var first = await c.PostAsJsonAsync("/api/debt-collector-diary/remarks", Body(accountId, "RemarksOnly", null));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstJson = await Json(first);
        var reference1 = firstJson.GetProperty("referenceNumber").GetString()!;
        Assert.EndsWith("-001", reference1);

        var second = await c.PostAsJsonAsync("/api/debt-collector-diary/remarks", Body(accountId, "SelfFollowUp", due));
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var secondJson = await Json(second);
        Assert.Equal(reference1.Replace("-001", "-002"), secondJson.GetProperty("referenceNumber").GetString());
        Assert.Equal("Pending", secondJson.GetProperty("taskStatus").GetString());

        var pending = await Json(await c.GetAsync("/api/debt-collector-diary/pending"));
        Assert.Equal(1, pending.GetProperty("total").GetInt32());

        var query = await Json(await c.GetAsync("/api/debt-collector-diary/query?accountNumber=ACC-889021"));
        Assert.Equal(2, query.GetProperty("total").GetInt32());

        var close = await c.PostAsJsonAsync($"/api/debt-collector-diary/remarks/{secondJson.GetProperty("id").GetString()}/close", new { comments = "Paid" });
        Assert.Equal(HttpStatusCode.OK, close.StatusCode);
        Assert.Equal(0, (await Json(await c.GetAsync("/api/debt-collector-diary/pending"))).GetProperty("total").GetInt32());

        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/debt-collector-diary/references")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/debt-collector-diary/accounts/{accountId}/context")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/debt-collector-diary/accounts/{accountId}/odi")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/debt-collector-diary/accounts/{accountId}/soa")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/debt-collector-diary/accounts/{accountId}/history")).StatusCode);
    }

    private static readonly byte[] JpegBytes = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46 };
    private static readonly byte[] PngBytes = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0 };

    private static MultipartFormDataContent Files(params (string Name, string Type, byte[] Bytes)[] files)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, type, bytes) in files)
        {
            var part = new ByteArrayContent(bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue(type);
            form.Add(part, "files", name);
        }
        return form;
    }

    [Fact]
    public async Task References_ComeFromTheSeededLookupMaster_WithTheFormerCatalogue()
    {
        var refs = await Json(await Client(DevJwt.SystemAdmin()).GetAsync("/api/debt-collector-diary/references"));
        var types = refs.GetProperty("remarkTypes").EnumerateArray().ToList();
        Assert.Equal(new[] { "CRS", "Collections", "Delinquency", "General" }, types.Select(t => t.GetProperty("code").GetString()));
        var collections = types.Single(t => t.GetProperty("code").GetString() == "Collections");
        Assert.Equal(new[] { "PTP", "Call", "Visit", "Notice", "Dispute", "Other" },
            collections.GetProperty("subTypes").EnumerateArray().Select(s => s.GetProperty("code").GetString()));
    }

    [Fact]
    public async Task EditAndImages_Flow_EditHistoryConflictAndConfidentialImageVisibility()
    {
        var accountId = SeedAccount("ACC-EDIT");
        var author = DevJwt.SystemAdmin();
        var other = DevJwt.SystemAdmin();
        var c = Client(author);
        var due = DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd");
        var created = await Json(await c.PostAsJsonAsync("/api/debt-collector-diary/remarks", Body(accountId, "SelfFollowUp", due, "Confidential")));
        var id = created.GetProperty("id").GetString()!;
        var version = created.GetProperty("rowVersion").GetString()!;
        Assert.False(string.IsNullOrEmpty(version));

        // edit by the author
        var edit = await c.PutAsJsonAsync($"/api/debt-collector-diary/remarks/{id}", new
        {
            remarkType = "CRS", remarkSubType = "Query", comments = "Customer asked for a statement", visibility = "Confidential",
            nextActionDate = due, rowVersion = version,
        });
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var edited = await Json(edit);
        Assert.Equal(created.GetProperty("referenceNumber").GetString(), edited.GetProperty("referenceNumber").GetString());
        Assert.Equal(1, edited.GetProperty("editCount").GetInt32());

        // the old version is now stale: 409 and nothing overwritten
        var stale = await c.PutAsJsonAsync($"/api/debt-collector-diary/remarks/{id}", new
        {
            remarkType = "CRS", remarkSubType = "Query", comments = "lost update", visibility = "Confidential", nextActionDate = due, rowVersion = version,
        });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("ERR-DCD-409", (await Json(stale)).GetProperty("code").GetString());

        // someone else cannot edit (confidential: not found)
        var foreign = await Client(other).PutAsJsonAsync($"/api/debt-collector-diary/remarks/{id}", new
        {
            remarkType = "CRS", remarkSubType = "Query", comments = "x", visibility = "Confidential", nextActionDate = due,
            rowVersion = edited.GetProperty("rowVersion").GetString(),
        });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        // images: upload jpg + png, reject a pdf and a fake jpg
        var up = await c.PostAsync($"/api/debt-collector-diary/remarks/{id}/images", Files(("a.jpg", "image/jpeg", JpegBytes), ("b.png", "image/png", PngBytes)));
        Assert.Equal(HttpStatusCode.Created, up.StatusCode);
        var images = (await Json(up)).EnumerateArray().ToList();
        Assert.Equal(2, images.Count);
        var imageId = images[0].GetProperty("id").GetString()!;
        var pdf = await c.PostAsync($"/api/debt-collector-diary/remarks/{id}/images", Files(("a.pdf", "application/pdf", new byte[] { 0x25, 0x50, 0x44, 0x46 })));
        Assert.Equal(HttpStatusCode.BadRequest, pdf.StatusCode);
        var fake = await c.PostAsync($"/api/debt-collector-diary/remarks/{id}/images", Files(("fake.jpg", "image/jpeg", new byte[] { 1, 2, 3, 4 })));
        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);
        Assert.Equal("ERR-DCD-400", (await Json(fake)).GetProperty("code").GetString());

        // download: author yes, outsider 404 for a confidential remark
        var download = await c.GetAsync($"/api/debt-collector-diary/remarks/{id}/images/{imageId}");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("image/jpeg", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal(JpegBytes, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await Client(other).GetAsync($"/api/debt-collector-diary/remarks/{id}/images/{imageId}")).StatusCode);

        // detail shows the history and the images
        var detail = await Json(await c.GetAsync($"/api/debt-collector-diary/remarks/{id}"));
        Assert.Equal(1, detail.GetProperty("edits").GetArrayLength());
        Assert.Equal(2, detail.GetProperty("images").GetArrayLength());
        Assert.True(detail.GetProperty("canEdit").GetBoolean());
        var outsiderView = await Client(other).GetAsync($"/api/debt-collector-diary/remarks/{id}");
        Assert.Equal(HttpStatusCode.NotFound, outsiderView.StatusCode);

        // soft delete, then the image is gone; a closed task blocks further changes
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/debt-collector-diary/remarks/{id}/images/{imageId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/debt-collector-diary/remarks/{id}/images/{imageId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync($"/api/debt-collector-diary/remarks/{id}/close", new { comments = "done" })).StatusCode);
        var late = await c.PostAsync($"/api/debt-collector-diary/remarks/{id}/images", Files(("c.jpg", "image/jpeg", JpegBytes)));
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
    }

    [Fact]
    public async Task PastNextActionDate_Returns400_WithTheFutureDateMessage()
    {
        var accountId = SeedAccount("ACC-PAST");
        var r = await Client(DevJwt.SystemAdmin()).PostAsJsonAsync("/api/debt-collector-diary/remarks",
            Body(accountId, "SelfFollowUp", DateTime.UtcNow.AddDays(-2).ToString("yyyy-MM-dd")));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var json = await Json(r);
        Assert.Equal("ERR-DCD-400", json.GetProperty("code").GetString());
        Assert.Contains("Next Action Date must be a future date", json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task UnknownAccount_Returns404()
    {
        var r = await Client(DevJwt.SystemAdmin()).GetAsync($"/api/debt-collector-diary/accounts/{Guid.NewGuid()}/odi");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal("ERR-DCD-404", (await Json(r)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task GatewayAliasRoutesExist()
    {
        var gateway = await File.ReadAllTextAsync(FindGatewaySettings());
        Assert.Contains("/api/ua/api/debt-collector-diary/{**catch-all}", gateway);
    }

    private static string FindGatewaySettings()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Finnova.ApiGateway", "appsettings.json"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "Finnova.ApiGateway", "appsettings.json");
    }
}

/// <summary>Separate host so no numbering scheme exists: the diary number cannot be issued.</summary>
public class DebtCollectorDiaryNumberingApiTests : IClassFixture<SystemAdminAppFactory>
{
    private readonly SystemAdminAppFactory _factory;
    public DebtCollectorDiaryNumberingApiTests(SystemAdminAppFactory factory) => _factory = factory;

    [Fact]
    public async Task MissingNumberingScheme_Returns503_AndNothingIsSaved()
    {
        Guid accountId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FinnovaDbContext>();
            var lob = new LineOfBusiness { LOB_Name = "LOB N", LOB_Description = "d" };
            var branch = new Location { Code = "BN", Name = "Branch N", Level = 5 };
            var acc = new LoanAccount { AccountNumber = "ACC-N", AccountName = "n", LineOfBusinessId = lob.Id, BranchId = branch.Id, Status = AccountStatus.Active };
            db.AddRange(lob, branch, acc);
            db.SaveChanges();
            accountId = acc.Id;
        }
        var c = _factory.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", DevJwt.SystemAdmin());
        var r = await c.PostAsJsonAsync("/api/debt-collector-diary/remarks", new
        {
            accountId, remarkType = "General", remarkSubType = "Information", comments = "x", actionType = "RemarksOnly", visibility = "General",
        });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        Assert.Equal("ERR-DCD-503", doc.RootElement.GetProperty("code").GetString());
        using var check = _factory.Services.CreateScope();
        Assert.Empty(check.ServiceProvider.GetRequiredService<FinnovaDbContext>().DebtCollectorDiaries);
    }
}
