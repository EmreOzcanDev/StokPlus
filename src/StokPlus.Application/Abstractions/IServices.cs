namespace StokPlus.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface ITokenService
{
    (string accessToken, DateTime expiry) CreateAccessToken(string username, string role);
    string CreateRefreshToken();
}

public interface IClock
{
    DateTime UtcNow { get; }
}
