using MediatR;
using Microsoft.EntityFrameworkCore;
using StokPlus.Application.Abstractions;
using StokPlus.Domain.Entities;

namespace StokPlus.Application.Auth;

public record LoginCommand(string Username, string Password) : IRequest<AuthResultDto>;

public record RefreshTokenCommand(string RefreshToken) : IRequest<AuthResultDto>;

public record RegisterUserCommand(string Username, string Password, string FullName, string Role)
    : IRequest<UserDto>;

public record GetCurrentUserQuery() : IRequest<UserDto>;

public record AuthResultDto(string AccessToken, string RefreshToken, DateTime AccessExpiry, string Role);

public record UserDto(int Id, string Username, string FullName, string Role);

public class LoginHandler : IRequestHandler<LoginCommand, AuthResultDto>
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _passwords;
    private readonly ITokenService _tokens;
    private readonly IClock _clock;

    public LoginHandler(AppDbContext db, IPasswordHasher passwords, ITokenService tokens, IClock clock)
    {
        _db = db;
        _passwords = passwords;
        _tokens = tokens;
        _clock = clock;
    }

    public async Task<AuthResultDto> Handle(LoginCommand request, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == request.Username, ct)
            ?? throw new UnauthorizedAccessException("Invalid credentials.");
        if (!user.IsActive || !_passwords.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid credentials.");

        var (access, expiry) = _tokens.CreateAccessToken(user.Username, user.Role.ToString());
        var refresh = _tokens.CreateRefreshToken();
        user.RefreshToken = refresh;
        user.RefreshTokenExpiry = _clock.UtcNow.AddDays(7);
        await _db.SaveChangesAsync(ct);
        return new AuthResultDto(access, refresh, expiry, user.Role.ToString());
    }
}

public class RefreshTokenHandler : IRequestHandler<RefreshTokenCommand, AuthResultDto>
{
    private readonly AppDbContext _db;
    private readonly ITokenService _tokens;
    private readonly IClock _clock;

    public RefreshTokenHandler(AppDbContext db, ITokenService tokens, IClock clock)
    {
        _db = db;
        _tokens = tokens;
        _clock = clock;
    }

    public async Task<AuthResultDto> Handle(RefreshTokenCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            throw new UnauthorizedAccessException("Refresh token is required.");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.RefreshToken == request.RefreshToken, ct);
        if (user is null || !user.IsActive || user.RefreshTokenExpiry is null || user.RefreshTokenExpiry < _clock.UtcNow)
            throw new UnauthorizedAccessException("Refresh token is invalid or expired.");

        var (access, expiry) = _tokens.CreateAccessToken(user.Username, user.Role.ToString());
        var refresh = _tokens.CreateRefreshToken();
        user.RefreshToken = refresh;
        user.RefreshTokenExpiry = _clock.UtcNow.AddDays(7);
        await _db.SaveChangesAsync(ct);
        return new AuthResultDto(access, refresh, expiry, user.Role.ToString());
    }
}

public class RegisterUserHandler : IRequestHandler<RegisterUserCommand, UserDto>
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _passwords;

    public RegisterUserHandler(AppDbContext db, IPasswordHasher passwords)
    {
        _db = db;
        _passwords = passwords;
    }

    public async Task<UserDto> Handle(RegisterUserCommand request, CancellationToken ct)
    {
        if (await _db.Users.AnyAsync(u => u.Username == request.Username, ct))
            throw new InvalidOperationException($"Username '{request.Username}' is already taken.");

        var user = new User
        {
            Username = request.Username,
            PasswordHash = _passwords.Hash(request.Password),
            FullName = request.FullName,
            Role = Enum.Parse<Domain.Enums.UserRole>(request.Role, ignoreCase: true)
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);
        return new UserDto(user.Id, user.Username, user.FullName, user.Role.ToString());
    }
}

public class GetCurrentUserHandler : IRequestHandler<GetCurrentUserQuery, UserDto>
{
    private readonly AppDbContext _db;
    public GetCurrentUserHandler(AppDbContext db) => _db = db;

    public async Task<UserDto> Handle(GetCurrentUserQuery request, CancellationToken ct)
    {
        var username = UserContext.CurrentUsername
            ?? throw new UnauthorizedAccessException("No authenticated user.");
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == username, ct)
            ?? throw new UnauthorizedAccessException("User no longer exists.");
        return new UserDto(user.Id, user.Username, user.FullName, user.Role.ToString());
    }
}

/// <summary>Carries the authenticated identity into handlers (set by Api middleware).</summary>
public static class UserContext
{
    public static string? CurrentUsername { get; set; }
}
