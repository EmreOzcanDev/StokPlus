using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;
using StokPlus.Infrastructure;

namespace StokPlus.IntegrationTests;

/// <summary>Same model as <see cref="StokDbContext"/>, backed by the EF InMemory provider.</summary>
public class TestDbContext : StokDbContext
{
    public TestDbContext(DbContextOptions<TestDbContext> options) : base(options) { }
}

/// <summary>
/// Boots the real API (Program.cs) with the SQL Server DbContext swapped for an
/// EF InMemory database (Docker/MSSQL is unavailable in this environment).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = Guid.NewGuid().ToString("N");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Startup migration targets the SQL Server context; tests seed the InMemory one themselves.
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.ConfigureServices(services =>
        {
            // Last registration wins: AppDbContext now resolves to the InMemory context.
            services.AddDbContext<TestDbContext>(opt => opt.UseInMemoryDatabase(_dbName));
            services.AddScoped<AppDbContext>(sp => sp.GetRequiredService<TestDbContext>());
        });
    }

    /// <summary>Creates a user in the shared InMemory database (idempotent per username).</summary>
    public async Task SeedUserAsync(string username, string role, string password = "Passw0rd!")
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        if (await db.Users.AnyAsync(u => u.Username == username)) return;
        db.Users.Add(new User
        {
            Username = username,
            PasswordHash = hasher.Hash(password),
            FullName = username,
            Role = Enum.Parse<UserRole>(role, ignoreCase: true)
        });
        await db.SaveChangesAsync();
    }

    public HttpClient CreateAuthedClient(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }
}
