using System.Text.RegularExpressions;

namespace SmartFix.Application.Common.Payouts;

/// <summary>
/// Format rules and masking for technician receiving accounts. The rules are deliberately permissive where Egyptian
/// practice varies (account number length, InstaPay address suffix) and strict where a checksum exists (IBAN).
/// All <c>Normalize*</c> helpers return the canonical form that is stored and compared.
/// </summary>
public static partial class PayoutDestinationRules
{
    public const int MaxHolderNameLength = 120;
    public const int MaxBankNameLength = 100;
    public const int MaxInstaPayIdentifierLength = 100;
    public const int MaxAccountNumberLength = 34;
    public const int MinAccountNumberLength = 6;
    public const int MaxIbanLength = 34;
    public const int MinIbanLength = 15;
    public const int MaxMobileLength = 20;

    // InstaPay payment address (IPA), e.g. "ahmed.ali@instapay" — bank / wallet specific suffixes are also accepted.
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{1,63}@[A-Za-z][A-Za-z0-9]{1,30}$")] private static partial Regex InstaPayAddress();
    // Egyptian mobile numbers: 010/011/012/015 + 8 digits, optionally prefixed with +20 / 0020 / 20.
    [GeneratedRegex(@"^(?:\+20|0020|20)?0?1[0125][0-9]{8}$")] private static partial Regex EgyptianMobile();
    // Generic international phone (same shape the rest of the platform accepts).
    [GeneratedRegex(@"^\+?[0-9]{8,15}$")] private static partial Regex GenericPhone();
    [GeneratedRegex(@"^[0-9]{6,34}$")] private static partial Regex AccountNumber();
    [GeneratedRegex(@"^[A-Z]{2}[0-9]{2}[A-Z0-9]{11,30}$")] private static partial Regex IbanShape();
    [GeneratedRegex(@"[\s\-]")] private static partial Regex SeparatorChars();

    /// <summary>Removes spaces and dashes (people type "1234 5678" or "+20-10-...").</summary>
    public static string StripSeparators(string value) => SeparatorChars().Replace(value.Trim(), string.Empty);

    public static bool IsValidHolderName(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length is >= 3 and <= MaxHolderNameLength;

    public static bool IsValidBankName(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length is >= 2 and <= MaxBankNameLength;

    public static bool IsValidMobile(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var v = StripSeparators(value);
        if (v.Length > MaxMobileLength) return false;
        return EgyptianMobile().IsMatch(v) || GenericPhone().IsMatch(v);
    }

    public static string NormalizeMobile(string value) => StripSeparators(value);

    /// <summary>
    /// Accepted InstaPay identifiers: a payment address (name@instapay), an Egyptian mobile number, or a plain
    /// account / card-style number (8–34 digits). Anything else is rejected.
    /// </summary>
    public static bool IsValidInstaPayIdentifier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var v = value.Trim();
        if (v.Length > MaxInstaPayIdentifierLength) return false;
        if (v.Contains('@')) return InstaPayAddress().IsMatch(v);
        var digits = StripSeparators(v);
        return EgyptianMobile().IsMatch(digits) || GenericPhone().IsMatch(digits) || (digits.Length is >= 8 and <= MaxAccountNumberLength && digits.All(char.IsDigit));
    }

    public static string NormalizeInstaPayIdentifier(string value)
    {
        var v = value.Trim();
        return v.Contains('@') ? v.ToLowerInvariant() : StripSeparators(v);
    }

    public static bool IsValidAccountNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var v = StripSeparators(value);
        return v.Length >= MinAccountNumberLength && v.Length <= MaxAccountNumberLength && AccountNumber().IsMatch(v);
    }

    public static string NormalizeAccountNumber(string value) => StripSeparators(value);

    /// <summary>ISO 13616 IBAN check: shape + mod-97 == 1. Egyptian IBANs are "EG" + 27 digits (29 characters).</summary>
    public static bool IsValidIban(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var iban = NormalizeIban(value);
        if (iban.Length < MinIbanLength || iban.Length > MaxIbanLength || !IbanShape().IsMatch(iban)) return false;
        if (iban.StartsWith("EG", StringComparison.Ordinal) && iban.Length != 29) return false;
        var rearranged = string.Concat(iban.AsSpan(4), iban.AsSpan(0, 4));
        var remainder = 0;
        foreach (var ch in rearranged)
        {
            var piece = char.IsDigit(ch) ? ch - '0' : ch - 'A' + 10; // A=10 … Z=35
            remainder = piece >= 10 ? (remainder * 100 + piece) % 97 : (remainder * 10 + piece) % 97;
        }
        return remainder == 1;
    }

    public static string NormalizeIban(string value) => StripSeparators(value).ToUpperInvariant();

    // ------------------------------------------------------------------ masking (safe for lists, logs and audit rows)

    /// <summary>Keeps the last four characters: "•••• 1234". Short values are fully masked.</summary>
    public static string MaskLast4(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var v = StripSeparators(value);
        return v.Length <= 4 ? "••••" : $"•••• {v[^4..]}";
    }

    /// <summary>"EG•• •••• 1234" — country code and the last four digits stay readable.</summary>
    public static string MaskIban(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var v = NormalizeIban(value);
        return v.Length <= 6 ? "••••" : $"{v[..2]}•• •••• {v[^4..]}";
    }

    /// <summary>"a•••@instapay" for payment addresses, last-four masking for numeric identifiers.</summary>
    public static string MaskInstaPayIdentifier(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var v = value.Trim();
        var at = v.IndexOf('@');
        return at > 0 ? $"{v[0]}•••{v[at..]}" : MaskLast4(v);
    }

    public static string MaskMobile(string? value) => MaskLast4(value);
}
