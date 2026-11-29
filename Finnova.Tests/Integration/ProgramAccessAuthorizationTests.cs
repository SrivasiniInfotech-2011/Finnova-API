using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

namespace Finnova.Tests.Integration;

public sealed class ProgramAccessAuthorizationTests : IClassFixture<SystemAdminAppFactory>
{
    private readonly SystemAdminAppFactory _factory;

    public ProgramAccessAuthorizationTests(SystemAdminAppFactory factory) => _factory = factory;

    [Fact]
    public async Task AssignedUser_WithLookupQueryAccess_CanQueryLookupScreen()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", DevJwt.ForUser(DevJwt.ProgramAccessUserId));

        var response = await client.GetAsync("/api/Lookup?page=1&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AssignedUser_WithoutCanAdd_IsDeniedBeforeCommandBinding()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", DevJwt.ForUser(DevJwt.ProgramAccessUserId));

        var response = await client.PostAsJsonAsync("/api/Lookup", new { });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
