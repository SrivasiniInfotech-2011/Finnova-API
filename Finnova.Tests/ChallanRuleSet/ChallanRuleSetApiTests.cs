extern alias SystemAdminHost;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Finnova.Tests.ChallanRuleSet;

public sealed class ChallanRuleSetApiTests : IClassFixture<WebApplicationFactory<SystemAdminHost::Program>>
{
    private readonly HttpClient client;

    public ChallanRuleSetApiTests(WebApplicationFactory<SystemAdminHost::Program> factory) => client = factory.CreateClient();

    [Fact]
    public async Task Missing_authentication_returns_unauthorized()
    {
        using var response = await client.GetAsync("/api/challan-rule-sets/00000000-0000-0000-0000-000000000001");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Missing_runtime_mapping_fails_closed()
    {
        using var response = await client.GetAsync("/internal/challan-routing/resolve?lineOfBusinessId=00000000-0000-0000-0000-000000000001&branchId=00000000-0000-0000-0000-000000000002&draweeBankKey=SBI");
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }
}