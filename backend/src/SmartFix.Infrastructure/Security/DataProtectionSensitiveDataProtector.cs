using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using SmartFix.Application.Common.Interfaces;

namespace SmartFix.Infrastructure.Security;

/// <summary>
/// Encrypts account identifiers with the application's Data Protection key ring (the same persisted key ring that
/// protects authentication cookies; see <c>Security:DataProtectionKeysPath</c>). Ciphertexts are prefixed with a
/// version marker so the format can evolve. Decryption failures (lost or rotated-away keys, tampered values) are
/// reported as <c>null</c> and logged WITHOUT the payload.
/// </summary>
public sealed class DataProtectionSensitiveDataProtector : ISensitiveDataProtector
{
    private const string Prefix = "v1:";
    private readonly IDataProtector _protector;
    private readonly ILogger<DataProtectionSensitiveDataProtector> _logger;

    public DataProtectionSensitiveDataProtector(IDataProtectionProvider provider, ILogger<DataProtectionSensitiveDataProtector> logger)
    {
        _protector = provider.CreateProtector("SmartFix.PayoutDestinations", "v1");
        _logger = logger;
    }

    public string Protect(string plaintext)
    {
        ArgumentException.ThrowIfNullOrEmpty(plaintext);
        return Prefix + _protector.Protect(plaintext);
    }

    public string? TryUnprotect(string? ciphertext)
    {
        if (string.IsNullOrEmpty(ciphertext)) return null;
        if (!ciphertext.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        try
        {
            return _protector.Unprotect(ciphertext[Prefix.Length..]);
        }
        catch (CryptographicException ex)
        {
            _logger.LogWarning(ex, "A protected payout destination value could not be decrypted (key ring changed or value tampered).");
            return null;
        }
    }
}
