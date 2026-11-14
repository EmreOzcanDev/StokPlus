using FluentAssertions;
using StokPlus.Infrastructure.Security;
using Xunit;

namespace StokPlus.UnitTests.Infrastructure;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_and_verify_roundtrip()
    {
        var hasher = new PasswordHasher();
        var hash = hasher.Hash("S3curePass!");

        hash.Should().StartWith("pbkdf2$");
        hasher.Verify("S3curePass!", hash).Should().BeTrue();
        hasher.Verify("wrong", hash).Should().BeFalse();
    }

    [Fact]
    public void Verify_with_malformed_hash_returns_false()
    {
        var hasher = new PasswordHasher();
        hasher.Verify("x", "not-a-hash").Should().BeFalse();
    }
}
