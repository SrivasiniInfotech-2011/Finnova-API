using System.Net;
using System.Net.Http.Headers;
using Finnova.Tests.Integration;
using Xunit;

namespace Finnova.Tests.GL;

/// <summary>
/// Host-wiring / authorization checks against the AccountsService governed host (via
/// <see cref="GLAppFactory"/>, which binds to the AccountsService host and swaps in the EF Core
/// InMemory provider). The GL routes require auth: no token -> 401 (R11.1); wrong/no GL role ->
/// 403 (R11.2/11.6). A full create->submit->authorize happy path requires seeded maker/checker
/// identities; these tests verify role-policy access at the endpoint boundary.
/// </summary>
public class GLEndpointsIntegrationTests : IClassFixture<GLAppFactory>
{
    private readonly GLAppFactory _factory;
    public GLEndpointsIntegrationTests(GLAppFactory factory) => _factory = factory;

    [Fact]
    public async Task Get_paged_without_token_returns_401()
    {
        var client = _factory.CreateClient();
        var resp = await client.GetAsync("/api/gl?page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);   // R11.1
    }

    [Fact]
    public async Task Create_without_token_returns_401()
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsync("/api/gl",
            new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Admin_can_read_gl_accounts()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", DevJwt.ForRole("Admin"));

        var resp = await client.GetAsync("/api/gl?page=1&pageSize=20");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task Admin_can_save_gl_accounts_but_non_admin_user_cannot()
    {
        var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", DevJwt.ForRole("Admin"));

        var adminResponse = await adminClient.PostAsync("/api/gl",
            new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, adminResponse.StatusCode);

        var userClient = _factory.CreateClient();
        userClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", DevJwt.NoRole());

        var userResponse = await userClient.PostAsync("/api/gl",
            new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Forbidden, userResponse.StatusCode);
    }

    [Fact]
    public async Task Admin_can_reach_gl_checker_authorization_endpoint()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", DevJwt.ForRole("Admin"));

        var response = await client.PostAsync($"/api/gl/{Guid.NewGuid()}/authorize", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Gl_maker_without_checker_role_cannot_authorize()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", DevJwt.ForRole("GLMaker"));

        var response = await client.PostAsync($"/api/gl/{Guid.NewGuid()}/authorize", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Health_is_anonymous()
    {
        var client = _factory.CreateClient();
        var resp = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }
}
