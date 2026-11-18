using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

/// <summary>
/// Where the platform sends a technician's electronic earnings (the technician's own receiving accounts). This is
/// deliberately separate from <see cref="PlatformSetting"/>, which holds the PLATFORM's receiving accounts that
/// customers pay into. One row per technician; both methods may be configured with one marked as preferred.
/// Account identifiers are stored encrypted (<c>*Encrypted</c>) next to a masked copy (<c>*Masked</c>) that is safe
/// for lists, logs and audit rows. Holder/beneficiary names and the bank name are stored in clear text.
/// </summary>
public class TechnicianPayoutDetails : BaseEntity
{
    public int TechnicianId { get; set; }
    /// <summary>BANK_TRANSFER or INSTAPAY; always one of the configured methods.</summary>
    public PaymentMethod PreferredMethod { get; set; }

    // ---- InstaPay (optional group)
    public string? InstaPayIdentifierEncrypted { get; set; }
    public string? InstaPayIdentifierMasked { get; set; }
    public string? InstaPayMobileEncrypted { get; set; }
    public string? InstaPayMobileMasked { get; set; }
    public string? InstaPayHolderName { get; set; }

    // ---- Bank transfer (optional group)
    public string? BankName { get; set; }
    public string? BankBeneficiaryName { get; set; }
    public string? BankAccountNumberEncrypted { get; set; }
    public string? BankAccountNumberMasked { get; set; }
    public string? BankIbanEncrypted { get; set; }
    public string? BankIbanMasked { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public byte[]? RowVersion { get; set; }

    public Technician Technician { get; set; } = null!;

    public bool InstaPayConfigured => InstaPayIdentifierEncrypted != null;
    public bool BankConfigured => BankAccountNumberEncrypted != null;
}

/// <summary>
/// Immutable copy of the destination an administrator actually transferred a payout to, written in the same
/// transaction that marks the payout PAID. Later edits of the technician's payout account never touch this row.
/// </summary>
public class PayoutDestinationSnapshot : BaseEntity
{
    public int PayoutId { get; set; }
    public int TechnicianId { get; set; }
    public PaymentMethod Method { get; set; }
    public PayoutDestinationSource Source { get; set; }
    /// <summary>Beneficiary (bank) or account holder (InstaPay) name.</summary>
    public string HolderName { get; set; } = string.Empty;
    public string? BankName { get; set; }
    /// <summary>Bank account number or InstaPay identifier, encrypted at rest.</summary>
    public string AccountIdentifierEncrypted { get; set; } = string.Empty;
    public string AccountIdentifierMasked { get; set; } = string.Empty;
    public string? IbanEncrypted { get; set; }
    public string? IbanMasked { get; set; }
    public string? MobileEncrypted { get; set; }
    public string? MobileMasked { get; set; }
    public string TransferReference { get; set; } = string.Empty;
    public DateTime RecordedAt { get; set; }
    public int RecordedByAdminId { get; set; }

    public Payout Payout { get; set; } = null!;
}
