using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using StokPlus.Infrastructure;
using NSubstitute;
using StokPlus.Application.Abstractions;
using StokPlus.Application.Auth;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;
using Xunit;

namespace StokPlus.UnitTests.Application;

public class AuthHandlerTests
{
    private static Task<T> act<T>(Func<Task<T>> a) => a();
    private static (StokDbContext db, IPasswordHasher passwords, ITokenService tokens, IClock clock) Seed()
    {
        var db = TestDb.Create();
        var passwords = Substitute.For<IPasswordHasher>();
        passwords.Hash("Passw0rd!").Returns("HASH");
        passwords.Verify("Passw0rd!", "HASH").Returns(true);
        var tokens = Substitute.For<ITokenService>();
        tokens.CreateAccessToken("alice", "Admin").Returns(("AT", DateTime.UtcNow.AddMinutes(15)));
        tokens.CreateRefreshToken().Returns("RT-1");
        var clock = Substitute.For<IClock>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        return (db, passwords, tokens, clock);
    }

    private static User ActiveUser() => new()
    {
        Username = "alice",
        PasswordHash = "HASH",
        FullName = "Alice",
        Role = UserRole.Admin,
        IsActive = true
    };

    [Fact]
    public async Task Login_Success_ReturnsTokensAndStoresRefresh()
    {
        var (db, passwords, tokens, clock) = Seed();
        db.Users.Add(ActiveUser());
        db.SaveChanges();

        var handler = new LoginHandler(db, passwords, tokens, clock);
        var result = await handler.Handle(new LoginCommand("alice", "Passw0rd!"), CancellationToken.None);

        result.AccessToken.Should().Be("AT");
        result.RefreshToken.Should().Be("RT-1");
        result.Role.Should().Be("Admin");
        db.Users.Single().RefreshToken.Should().Be("RT-1");
        db.Users.Single().RefreshTokenExpiry.Should().BeAfter(DateTime.UtcNow);
    }

    [Fact]
    public async Task Login_WrongPassword_Throws()
    {
        var (db, passwords, tokens, clock) = Seed();
        db.Users.Add(ActiveUser());
        db.SaveChanges();

        var handler = new LoginHandler(db, passwords, tokens, clock);
        var a = async () => await handler.Handle(new LoginCommand("alice", "wrong"), CancellationToken.None);
        await a.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Login_UnknownUser_Throws()
    {
        var (db, passwords, tokens, clock) = Seed();
        var handler = new LoginHandler(db, passwords, tokens, clock);

        var a = async () => await handler.Handle(new LoginCommand("ghost", "Passw0rd!"), CancellationToken.None);
        await a.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Login_InactiveUser_Throws()
    {
        var (db, passwords, tokens, clock) = Seed();
        var user = ActiveUser();
        user.IsActive = false;
        db.Users.Add(user);
        db.SaveChanges();

        var handler = new LoginHandler(db, passwords, tokens, clock);
        var a = async () => await handler.Handle(new LoginCommand("alice", "Passw0rd!"), CancellationToken.None);
        await a.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Refresh_Valid_ReturnsNewTokens()
    {
        var (db, _, tokens, clock) = Seed();
        var user = ActiveUser();
        user.RefreshToken = "old-rt";
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(1);
        db.Users.Add(user);
        db.SaveChanges();

        var handler = new RefreshTokenHandler(db, tokens, clock);
        var result = await handler.Handle(new RefreshTokenCommand("old-rt"), CancellationToken.None);

        result.AccessToken.Should().Be("AT");
        db.Users.Single().RefreshToken.Should().Be("RT-1"); // rotated
    }

    [Fact]
    public async Task Refresh_Empty_Throws()
    {
        var (db, _, tokens, clock) = Seed();
        var handler = new RefreshTokenHandler(db, tokens, clock);

        var a = async () => await handler.Handle(new RefreshTokenCommand("  "), CancellationToken.None);
        await a.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Refresh_Unknown_Throws()
    {
        var (db, _, tokens, clock) = Seed();
        var handler = new RefreshTokenHandler(db, tokens, clock);

        var a = async () => await handler.Handle(new RefreshTokenCommand("nope"), CancellationToken.None);
        await a.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Refresh_Expired_Throws()
    {
        var (db, _, tokens, clock) = Seed();
        var user = ActiveUser();
        user.RefreshToken = "old-rt";
        user.RefreshTokenExpiry = DateTime.UtcNow.AddHours(-1);
        db.Users.Add(user);
        db.SaveChanges();

        var handler = new RefreshTokenHandler(db, tokens, clock);
        var a = async () => await handler.Handle(new RefreshTokenCommand("old-rt"), CancellationToken.None);
        await a.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task RegisterUser_Success_CreatesUserWithHashedPassword()
    {
        var (db, passwords, _, _) = Seed();
        var handler = new RegisterUserHandler(db, passwords);

        var dto = await handler.Handle(new RegisterUserCommand("bob", "Passw0rd!", "Bob", "staff"), CancellationToken.None);

        dto.Role.Should().Be("Staff");
        db.Users.Single().PasswordHash.Should().Be("HASH");
    }

    [Fact]
    public async Task RegisterUser_Duplicate_Throws()
    {
        var (db, passwords, _, _) = Seed();
        db.Users.Add(ActiveUser());
        db.SaveChanges();

        var handler = new RegisterUserHandler(db, passwords);
        var a = async () => await handler.Handle(new RegisterUserCommand("alice", "Passw0rd!", "A", "Admin"), CancellationToken.None);
        await a.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task RegisterUser_BadRole_Throws()
    {
        var (db, passwords, _, _) = Seed();
        var handler = new RegisterUserHandler(db, passwords);

        var a = async () => await handler.Handle(new RegisterUserCommand("bob", "Passw0rd!", "Bob", "Superuser"), CancellationToken.None);
        await a.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task GetCurrentUser_ReturnsUser()
    {
        var db = TestDb.Create();
        db.Users.Add(ActiveUser());
        db.SaveChanges();

        var handler = new GetCurrentUserHandler(db);
        var dto = await handler.Handle(new GetCurrentUserQuery("alice"), CancellationToken.None);

        dto.FullName.Should().Be("Alice");
    }

    [Fact]
    public async Task GetCurrentUser_NullUsername_Throws()
    {
        var db = TestDb.Create();
        var handler = new GetCurrentUserHandler(db);

        var a = async () => await handler.Handle(new GetCurrentUserQuery(null), CancellationToken.None);
        await a.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task GetCurrentUser_Unknown_Throws()
    {
        var db = TestDb.Create();
        var handler = new GetCurrentUserHandler(db);

        var a = async () => await handler.Handle(new GetCurrentUserQuery("ghost"), CancellationToken.None);
        await a.Should().ThrowAsync<UnauthorizedAccessException>();
    }
}
