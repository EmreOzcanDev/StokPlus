using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using StokPlus.Application.Auth;
using Xunit;

namespace StokPlus.IntegrationTests.Auth;

public class AuthTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public AuthTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static async Task<AuthResultDto> LoginAsync(ApiFactory factory, string username, string password = "Passw0rd!")
    {
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
        resp.StatusCode.Should().Be(HttpStatusCode.OK, "login should succeed");
        return (await resp.Content.ReadFromJsonAsync<AuthResultDto>())!;
    }

    // ---------- Login ----------

    [Fact]
    public async Task Login_ValidCredentials_ReturnsTokensAndRole()
    {
        await _factory.SeedUserAsync("admin", "Admin");
        var result = await LoginAsync(_factory, "admin");

        result.AccessToken.Should().NotBeEmpty();
        result.RefreshToken.Should().NotBeEmpty();
        result.AccessExpiry.Should().BeAfter(DateTime.UtcNow);
        result.Role.Should().Be("Admin");
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        await _factory.SeedUserAsync("admin", "Admin");
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new { username = "admin", password = "nope" });
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_UnknownUser_Returns401()
    {
        await _factory.SeedUserAsync("admin", "Admin");
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new { username = "ghost", password = "Passw0rd!" });
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---------- Refresh ----------

    [Fact]
    public async Task Refresh_ValidToken_IssuesNewPairAndRotates()
    {
        await _factory.SeedUserAsync("admin", "Admin");
        var login = await LoginAsync(_factory, "admin");

        var refreshResp = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = login.RefreshToken });
        refreshResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var refreshed = (await refreshResp.Content.ReadFromJsonAsync<AuthResultDto>())!;
        refreshed.AccessToken.Should().NotBeEmpty();
        refreshed.RefreshToken.Should().NotBe(login.RefreshToken, "refresh token must be rotated");

        // The old refresh token is now invalid.
        var oldResp = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = login.RefreshToken });
        oldResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_InvalidToken_Returns401()
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "bogus" });
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---------- Identity ----------

    [Fact]
    public async Task Me_Authenticated_ReturnsCurrentUser()
    {
        await _factory.SeedUserAsync("manager1", "Manager");
        var login = await LoginAsync(_factory, "manager1");
        var client = _factory.CreateAuthedClient(login.AccessToken);

        var resp = await client.GetAsync("/api/auth/me");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var me = (await resp.Content.ReadFromJsonAsync<UserDto>())!;
        me.Username.Should().Be("manager1");
        me.Role.Should().Be("Manager");
    }

    [Fact]
    public async Task Me_Unauthenticated_Returns401()
    {
        var resp = await _client.GetAsync("/api/auth/me");
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---------- Role enforcement ----------

    [Fact]
    public async Task Unauthenticated_ApiRequest_Returns401()
    {
        var resp = await _client.GetAsync("/api/categories");
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Staff_CanReadCatalog()
    {
        await _factory.SeedUserAsync("staff1", "Staff");
        var login = await LoginAsync(_factory, "staff1");
        var client = _factory.CreateAuthedClient(login.AccessToken);

        var resp = await client.GetAsync("/api/categories");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Staff_WritingCatalog_Returns403()
    {
        await _factory.SeedUserAsync("staff1", "Staff");
        var login = await LoginAsync(_factory, "staff1");
        var client = _factory.CreateAuthedClient(login.AccessToken);

        var resp = await client.PostAsJsonAsync("/api/categories", new { name = "X" });
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Manager_WritingCatalog_PassesRoleGate()
    {
        await _factory.SeedUserAsync("manager1", "Manager");
        var login = await LoginAsync(_factory, "manager1");
        var client = _factory.CreateAuthedClient(login.AccessToken);

        // A successful write proves the request cleared the auth (401) and role (403) gates.
        var resp = await client.PostAsJsonAsync("/api/categories", new { name = "Manager-created" });
        resp.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
    }

    [Fact]
    public async Task Manager_AccessingReports_PassesRoleGate()
    {
        await _factory.SeedUserAsync("manager1", "Manager");
        var login = await LoginAsync(_factory, "manager1");
        var client = _factory.CreateAuthedClient(login.AccessToken);

        var resp = await client.GetAsync("/api/reports/sales?from=2026-01-01&to=2026-01-31");
        resp.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
        resp.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Staff")]
    [InlineData("Manager")]
    public async Task NonAdmin_RegisteringUser_Returns403(string role)
    {
        var username = $"{role.ToLowerInvariant()}-registrar";
        await _factory.SeedUserAsync(username, role);
        var login = await LoginAsync(_factory, username);
        var client = _factory.CreateAuthedClient(login.AccessToken);

        var resp = await client.PostAsJsonAsync("/api/auth/register",
            new { username = $"escalated-{role}", password = "Passw0rd!", fullName = "X", role = "Admin" });
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Admin_RegisteringUser_CreatesUserWithRequestedRole()
    {
        await _factory.SeedUserAsync("admin", "Admin");
        var login = await LoginAsync(_factory, "admin");
        var client = _factory.CreateAuthedClient(login.AccessToken);

        var resp = await client.PostAsJsonAsync("/api/auth/register",
            new { username = "new-manager", password = "Passw0rd!", fullName = "New Manager", role = "Manager" });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resp.Content.ReadFromJsonAsync<UserDto>())!.Role.Should().Be("Manager");
    }
}
