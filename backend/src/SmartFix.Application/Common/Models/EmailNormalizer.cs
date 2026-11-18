namespace SmartFix.Application.Common.Models;

public static class EmailNormalizer
{
    public static string Normalize(string email) => (email ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>Masks an email for logs: j***@example.com.</summary>
    public static string Mask(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return "***";
        var at = email.IndexOf('@');
        if (at <= 1) return "***" + email[Math.Max(at, 0)..];
        return email[0] + "***" + email[at..];
    }

    public static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone) || phone.Length < 4) return "***";
        return new string('*', phone.Length - 3) + phone[^3..];
    }
}
