using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using StokPlus.Application.Abstractions;

namespace StokPlus.Infrastructure.Security;

public sealed class JwtTokenService : ITokenService
{
    private readonly IConfiguration _config;

    public JwtTokenService(IConfiguration config) => _config = config;

    public (string accessToken, DateTime expiry) CreateAccessToken(string username, string role)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.")));
        var expiry = DateTime.UtcNow.AddMinutes(int.Parse(_config["Jwt:AccessTokenMinutes"] ?? "30"));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"] ?? "StokPlus",
            audience: _config["Jwt:Audience"] ?? "StokPlusAdmin",
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, username),
                new Claim(ClaimTypes.Role, role)
            },
            expires: expiry,
            signingCredentials: creds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expiry);
    }

    public string CreateRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
}

/// <summary>PBKDF2-SHA256 password hashing (no external dependency).</summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private const int Iterations = 100_000;
    private const int KeySize = 32;
    private const int SaltSize = 16;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Pbkdf2(password, salt, Iterations, KeySize);
        return $"pbkdf2${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public bool Verify(string password, string hash)
    {
        try
        {
            var parts = hash.Split('$');
            if (parts.Length != 4 || parts[0] != "pbkdf2") return false;
            var iterations = int.Parse(parts[1]);
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Pbkdf2(password, salt, iterations, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Manual PBKDF2-HMAC-SHA256 (Rfc28944DeriveBytes is unavailable in this runtime).</summary>
    private static byte[] Pbkdf2(string password, byte[] salt, int iterations, int keyLength)
    {
        const int hashSize = 32; // SHA-256
        var result = new byte[keyLength];
        var offset = 0;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(password));
        int blocks = (keyLength + hashSize - 1) / hashSize;
        for (int block = 1; block <= blocks && offset < keyLength; block++)
        {
            var saltBlock = new byte[salt.Length + 4];
            Buffer.BlockCopy(salt, 0, saltBlock, 0, salt.Length);
            saltBlock[salt.Length] = (byte)(block >> 24);
            saltBlock[salt.Length + 1] = (byte)(block >> 16);
            saltBlock[salt.Length + 2] = (byte)(block >> 8);
            saltBlock[salt.Length + 3] = (byte)block;

            var u = hmac.ComputeHash(saltBlock);
            var t = u;
            for (int i = 1; i < iterations; i++)
            {
                u = hmac.ComputeHash(u);
                for (int j = 0; j < t.Length; j++) t[j] ^= u[j];
            }
            Array.Copy(t, 0, result, offset, Math.Min(hashSize, keyLength - offset));
            offset += hashSize;
        }
        return result;
    }
}

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
