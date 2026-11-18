namespace SmartFix.Application.Common.Interfaces;

/// <summary>
/// Outbound email abstraction. The default implementation only logs (masked) because no SMTP provider is configured
/// for local development; plug in a real provider (SendGrid, SES, SMTP) for production.
/// </summary>
public interface IEmailSender
{
    Task SendPasswordResetAsync(string toEmail, string resetUrl, string language, CancellationToken ct = default);
}
