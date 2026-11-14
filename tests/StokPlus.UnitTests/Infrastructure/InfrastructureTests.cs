using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Enums;
using StokPlus.Infrastructure;
using StokPlus.Infrastructure.Security;
using Xunit;

namespace StokPlus.UnitTests.Infrastructure;

public class DbSeederTests
{
    [Fact]
    public async Task Seed_EmptyDb_CreatesDefaultUsersCategoriesWarehousesProductsAndCustomer()
    {
        using var db = TestDb.Create();
        await DbSeeder.SeedAsync(db, new PasswordHasher(), CancellationToken.None);

        var users = await db.Users.ToListAsync();
        users.Should().HaveCount(3);
        users.Should().Contain(u => u.Username == "admin" && u.Role == UserRole.Admin);
        users.Should().Contain(u => u.Username == "manager" && u.Role == UserRole.Manager);
        users.Should().Contain(u => u.Username == "staff" && u.Role == UserRole.Staff);
        users.Should().OnlyContain(u => !string.IsNullOrEmpty(u.PasswordHash));

        (await db.Categories.CountAsync()).Should().Be(2);
        (await db.Warehouses.CountAsync()).Should().Be(2);
        (await db.Suppliers.CountAsync()).Should().Be(1);
        (await db.Products.CountAsync()).Should().Be(3);
        (await db.Customers.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Seed_RunningTwice_DoesNotDuplicateData()
    {
        using var db = TestDb.Create();
        var hasher = new PasswordHasher();

        await DbSeeder.SeedAsync(db, hasher, CancellationToken.None);
        await DbSeeder.SeedAsync(db, hasher, CancellationToken.None);

        (await db.Users.CountAsync()).Should().Be(3);
        (await db.Categories.CountAsync()).Should().Be(2);
        (await db.Warehouses.CountAsync()).Should().Be(2);
        (await db.Suppliers.CountAsync()).Should().Be(1);
        (await db.Products.CountAsync()).Should().Be(3);
        (await db.Customers.CountAsync()).Should().Be(1);
    }
}

public class DesignTimeDbContextFactoryTests
{
    [Fact]
    public void CreateDbContext_ReturnsSqlServerConfiguredContext()
    {
        var factory = new DesignTimeDbContextFactory();

        var db = factory.CreateDbContext(Array.Empty<string>());

        db.Should().NotBeNull();
        db.Database.ProviderName.Should().Be("Microsoft.EntityFrameworkCore.SqlServer");
    }
}

public class InfrastructureServiceExtensionsTests
{
    [Fact]
    public void AddInfrastructure_RegistersCoreServices()
    {
        // Empty config → exercises the fallback connection string branch.
        var config = new ConfigurationBuilder().Build();
        var services = new ServiceCollection().AddInfrastructure(config);
        var descriptors = services.ToList();

        descriptors.Should().Contain(d => d.ServiceType == typeof(AppDbContext) && d.Lifetime == ServiceLifetime.Scoped);
        descriptors.Should().Contain(d => d.ServiceType == typeof(IPasswordHasher) && d.ImplementationType == typeof(PasswordHasher));
        descriptors.Should().Contain(d => d.ServiceType == typeof(ITokenService) && d.ImplementationType == typeof(JwtTokenService));
        descriptors.Should().Contain(d => d.ServiceType == typeof(IClock));
    }
}

public class PasswordHasherTests
{
    [Fact]
    public void HashAndVerify_RoundTrips_AndRejectsWrongPassword()
    {
        var hasher = new PasswordHasher();

        var hash = hasher.Hash("Secret123!");

        hash.Should().StartWith("pbkdf2$");
        hasher.Verify("Secret123!", hash).Should().BeTrue();
        hasher.Verify("wrong-password", hash).Should().BeFalse();
    }

    [Fact]
    public void Verify_MalformedHash_ReturnsFalse()
    {
        var hasher = new PasswordHasher();

        hasher.Verify("Secret123!", "not-a-valid-hash").Should().BeFalse();
    }
}
