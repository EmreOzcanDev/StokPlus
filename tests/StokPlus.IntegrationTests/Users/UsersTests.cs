using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using StokPlus.Application.Auth;
using Xunit;

namespace StokPlus.IntegrationTests.Users;

public record UserListItemDto(int Id, string Username, string FullName, string Role, bool IsActive);

public class UsersTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public UsersTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AuthedAsync(string username, string role)
    {
        await _factory.SeedUserAsync(username, role);
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { username, password = "Passw0rd!" });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResultDto>())!;
        return _factory.CreateAuthedClient(auth.AccessToken);
    }

    [Fact]
    public async Task GetUsers_Staff_Returns403()
    {
        var client = await AuthedAsync($"staff-{Guid.NewGuid():N}", "Staff");
        var resp = await client.GetAsync("/api/users");
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetUsers_Manager_Returns403()
    {
        var client = await AuthedAsync($"mgr-{Guid.NewGuid():N}", "Manager");
        var resp = await client.GetAsync("/api/users");
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetUsers_Admin_ReturnsList()
    {
        var client = await AuthedAsync($"admin-{Guid.NewGuid():N}", "Admin");
        var resp = await client.GetAsync("/api/users");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var users = (await resp.Content.ReadFromJsonAsync<IReadOnlyList<UserListItemDto>>())!;
        users.Should().NotBeEmpty();
        users.Should().Contain(u => u.Role == "Admin");
    }

    [Fact]
    public async Task UpdateRole_Admin_CanChangeRole()
    {
        var admin = await AuthedAsync($"admin2-{Guid.NewGuid():N}", "Admin");
        var staff = await AuthedAsync($"staff2-{Guid.NewGuid():N}", "Staff");

        var list = (await (await admin.GetAsync("/api/users")).Content.ReadFromJsonAsync<IReadOnlyList<UserListItemDto>>())!;
        var target = list.First(u => u.Username.StartsWith("staff2-"));

        var resp = await admin.PatchAsync($"/api/users/{target.Id}/role",
            new StringContent("{\"role\":\"Manager\"}", System.Text.Encoding.UTF8, "application/json"));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await resp.Content.ReadFromJsonAsync<UserListItemDto>())!;
        updated.Role.Should().Be("Manager");

        // Staff cannot change roles
        var denied = await staff.PatchAsync($"/api/users/{target.Id}/role",
            new StringContent("{\"role\":\"Admin\"}", System.Text.Encoding.UTF8, "application/json"));
        denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UpdateRole_UnknownUser_Returns404()
    {
        var admin = await AuthedAsync($"admin3-{Guid.NewGuid():N}", "Admin");
        var resp = await admin.PatchAsync("/api/users/999999/role",
            new StringContent("{\"role\":\"Manager\"}", System.Text.Encoding.UTF8, "application/json"));
        resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
