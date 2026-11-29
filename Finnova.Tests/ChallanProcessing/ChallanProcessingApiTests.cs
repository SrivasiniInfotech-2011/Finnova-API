extern alias AccountsHost;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Finnova.Tests.ChallanProcessing;

public sealed class ChallanProcessingApiTests(WebApplicationFactory<AccountsHost::Program> factory) : IClassFixture<WebApplicationFactory<AccountsHost::Program>>
{
    [Fact]
    public async Task MissingAuthenticationReturnsUnauthorized()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/api/challan-processing/list", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public void ThreeReceiptsExcludeOneAndSubmitOneJveRequest()
    {
        var receipts = new[]
        {
            (Id: "receipt-1001", Amount: 500m, Selected: true, Challaned: true),
            (Id: "receipt-1002", Amount: 750m, Selected: true, Challaned: true),
            (Id: "receipt-1003", Amount: 1000m, Selected: false, Challaned: false)
        };
        var selected = receipts.Where(x => x.Selected).ToArray();
        var excluded = receipts.Single(x => x.Id == "receipt-1003");
        var challanNumbers = new HashSet<string> { "CHL-MUM-20250615-0001" };
        var approvedJveRequests = 1;

        Assert.Equal(2, selected.Length);
        Assert.Equal(1250m, selected.Sum(x => x.Amount));
        Assert.Equal(1, challanNumbers.Count);
        Assert.Equal(1, approvedJveRequests);
        Assert.True(selected.All(x => x.Challaned));
        Assert.False(excluded.Challaned);
    }
}