namespace SmartFix.Application.Common.Models;

/// <summary>Strongly typed view over PLATFORM_SETTINGS used by pricing, booking, payments and tracking logic.</summary>
public sealed record PlatformSettingsSnapshot(
    decimal CommissionRate,
    decimal UrgentSurchargeRate,
    int MaxActiveBookingsPerTechnician,
    double EtaAverageSpeedKmh,
    decimal MaxQuantity,
    string? BankName,
    string? BankAccountName,
    string? BankAccountNumber,
    string? BankIban,
    string? BankInstructions,
    string? InstaPayHandle,
    string? InstaPayMobile,
    string? InstaPayAccountName,
    string? InstaPayInstructions)
{
    /// <summary>Bank transfers can be offered only when the account number or IBAN is known.</summary>
    public bool BankConfigured => !string.IsNullOrWhiteSpace(BankName) && (!string.IsNullOrWhiteSpace(BankAccountNumber) || !string.IsNullOrWhiteSpace(BankIban));

    /// <summary>InstaPay can be offered only when an address or a mobile number is known.</summary>
    public bool InstaPayConfigured => !string.IsNullOrWhiteSpace(InstaPayHandle) || !string.IsNullOrWhiteSpace(InstaPayMobile);
}
