using Microsoft.AspNetCore.Identity;
using SmartFix.Application.Common.Interfaces;

namespace SmartFix.Infrastructure.Identity;

/// <summary>PBKDF2 (HMAC-SHA256, 100k iterations, per-password salt) via the ASP.NET Core Identity hasher.</summary>
public class PasswordHasherAdapter : IPasswordHasher
{
    private sealed class Dummy { }
    private readonly PasswordHasher<Dummy> _inner = new(Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = 100_000
    }));
    private static readonly Dummy User = new();

    public string Hash(string password) => _inner.HashPassword(User, password);

    public bool Verify(string hashedPassword, string providedPassword)
    {
        if (string.IsNullOrEmpty(hashedPassword) || providedPassword is null) return false;
        try
        {
            return _inner.VerifyHashedPassword(User, hashedPassword, providedPassword) != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
