using Microsoft.Extensions.Options;
using SmartFix.Application.Common.Options;
using SmartFix.Domain.Entities;
using SmartFix.Infrastructure.Identity;
using Xunit;

namespace SmartFix.UnitTests;

public class PasswordHasherTests
{
    private readonly PasswordHasherAdapter _hasher = new();

    [Fact]
    public void Hash_is_salted_and_verifiable()
    {
        var h1 = _hasher.Hash("correct horse battery");
        var h2 = _hasher.Hash("correct horse battery");
        Assert.NotEqual(h1, h2);
        Assert.True(_hasher.Verify(h1, "correct horse battery"));
        Assert.False(_hasher.Verify(h1, "Correct horse battery"));
        Assert.False(_hasher.Verify("not-a-hash", "x"));
        Assert.False(_hasher.Verify("", "x"));
    }
}

public class JwtTokenServiceTests
{
    private static JwtTokenService Create(string key = "unit-test-signing-key-with-at-least-32-chars") =>
        new(Options.Create(new JwtOptions { SigningKey = key, AccessTokenMinutes = 15 }));

    [Fact]
    public void Rejects_short_signing_keys()
        => Assert.Throws<InvalidOperationException>(() => Create("short"));

    [Fact]
    public void Access_token_contains_role_and_expires_in_15_minutes()
    {
        var svc = Create();
        var account = new Technician { Id = 42, Email = "t@example.com", FullName = "Tech" };
        var (token, expires) = svc.CreateAccessToken(account, "ar");
        Assert.InRange(expires, DateTime.UtcNow.AddMinutes(14), DateTime.UtcNow.AddMinutes(16));
        var parsed = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal("42", parsed.Subject);
        Assert.Contains(parsed.Claims, c => c.Type == "role" && c.Value == "Technician");
        Assert.Contains(parsed.Claims, c => c.Type == "lang" && c.Value == "ar");
    }

    [Fact]
    public void Secure_tokens_are_random_and_hashes_are_deterministic()
    {
        var svc = Create();
        var a = svc.GenerateSecureToken();
        var b = svc.GenerateSecureToken();
        Assert.NotEqual(a, b);
        Assert.True(a.Length >= 60);
        Assert.Equal(svc.HashToken(a), svc.HashToken(a));
        Assert.NotEqual(svc.HashToken(a), svc.HashToken(b));
        Assert.Equal(64, svc.HashToken(a).Length); // SHA-256 hex
    }
}
