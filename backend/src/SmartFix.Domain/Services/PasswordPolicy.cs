namespace SmartFix.Domain.Services;

/// <summary>
/// Single source of truth for password strength: at least 10 characters with an uppercase letter, a lowercase
/// letter, a digit and a special (non-alphanumeric) character. Used by the API validators, the admin CLI and the
/// seeder so no entry point can create a weaker password. Existing hashes are never re-validated.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 10;
    public const int MaxLength = 128;

    public static bool HasUppercase(string p) => p.Any(char.IsUpper);
    public static bool HasLowercase(string p) => p.Any(char.IsLower);
    public static bool HasDigit(string p) => p.Any(char.IsDigit);
    public static bool HasSpecial(string p) => p.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c));

    /// <summary>Returns the stable error codes of every violated rule (empty when the password is acceptable).</summary>
    public static IReadOnlyList<string> Violations(string? password)
    {
        var p = password ?? string.Empty;
        var codes = new List<string>();
        if (p.Length < MinLength) codes.Add("PASSWORD_TOO_SHORT");
        if (p.Length > MaxLength) codes.Add("PASSWORD_TOO_LONG");
        if (!HasUppercase(p)) codes.Add("PASSWORD_NEEDS_UPPERCASE");
        if (!HasLowercase(p)) codes.Add("PASSWORD_NEEDS_LOWERCASE");
        if (!HasDigit(p)) codes.Add("PASSWORD_NEEDS_DIGIT");
        if (!HasSpecial(p)) codes.Add("PASSWORD_NEEDS_SPECIAL");
        return codes;
    }

    public static bool IsValid(string? password) => Violations(password).Count == 0;
}
