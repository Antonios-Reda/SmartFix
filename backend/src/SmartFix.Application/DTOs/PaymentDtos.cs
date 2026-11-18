using SmartFix.Domain.Enums;

namespace SmartFix.Application.DTOs;

public sealed record PaymentProofDto(int Id, string Url, string? FileName, string? Note, string? TransferReference, bool IsSuperseded, DateTime SubmittedAt);

/// <summary>
/// Customer payment for a booking. <c>Breakdown</c> carries the amounts frozen on the booking (service total,
/// commission snapshot, technician net) so clients never compute money themselves.
/// </summary>
public sealed record PaymentDto(
    int Id,
    int BookingId,
    PaymentMethod Method,
    PaymentStatus Status,
    decimal Amount,
    string Currency,
    string ProviderName,
    /// <summary>Cash only: when the assigned technician confirmed the receipt.</summary>
    DateTime? CashReceivedAt,
    /// <summary>Electronic only: when an administrator verified the transfer.</summary>
    DateTime? VerifiedAt,
    DateTime? RejectedAt,
    string? RejectionReason,
    /// <summary>Legacy: the customer self-reported paying cash before the redesign (informational).</summary>
    DateTime? CustomerCashConfirmedAt,
    IReadOnlyList<PaymentProofDto> Proofs,
    PaymentInstructionsDto? Instructions,
    PaymentBreakdownDto Breakdown,
    DateTime CreatedAt);

/// <summary>Frozen booking money: total, platform commission (rate + amount) and technician net earnings.</summary>
public sealed record PaymentBreakdownDto(decimal ServiceTotal, decimal CommissionRate, decimal CommissionAmount, decimal TechnicianNet, string Currency);

/// <summary>
/// Where the customer (or a technician settling commission) should send money. <c>IsConfigured</c> is false when the
/// administrators have not entered the account details yet — the UI must show a "not configured" state instead of
/// inventing numbers.
/// </summary>
public sealed record PaymentInstructionsDto(
    PaymentMethod Method, bool RequiresProofUpload, bool IsConfigured, string? BankName, string? BankAccountName, string? BankAccountNumber,
    string? BankIban, string? BankInstructions, string? InstaPayHandle, string? InstaPayMobile, string? InstaPayAccountName, string? InstaPayInstructions)
{
    /// <summary>Money flow for the method: cash goes customer → technician (commission owed back to the platform); electronic goes customer → platform → technician.</summary>
    public string Direction => Method == PaymentMethod.CASH ? "CUSTOMER_TO_TECHNICIAN" : "CUSTOMER_TO_PLATFORM";
}

public sealed record SelectPaymentMethodRequest(PaymentMethod Method);
public sealed record SubmitPaymentProofRequest(string? Note, string? TransferReference);
public sealed record RejectPaymentRequest(string Reason);

public sealed record AdminPaymentListItemDto(
    int Id, int BookingId, PaymentMethod Method, PaymentStatus Status, decimal Amount, string Currency,
    string CustomerName, string TechnicianName, string ServiceNameAr, string ServiceNameEn, int ProofCount, DateTime UpdatedAt, DateTime CreatedAt);

public sealed record PayoutDto(
    int Id, int BookingId, int TechnicianId, string TechnicianName, string ServiceNameAr, string ServiceNameEn,
    decimal TotalAmount, decimal CommissionAmount, decimal PayoutAmount, string Currency, PayoutStatus Status,
    PaymentStatus PaymentStatus, BookingStatus BookingStatus, DateTime? AvailableAt, DateTime? PaidAt, PaymentMethod? Method,
    string? BankTransferReference, string? Note, int? PaidByAdminId, DateTime CreatedAt,
    /// <summary>Masked destination summary: the technician's preferred account while unpaid, the recorded snapshot once paid.</summary>
    PayoutDestinationDto Destination);

// ---------------------------------------------------------------- technician payout account (the TECHNICIAN's receiving accounts)

/// <summary>
/// Technician → platform request to create or replace the payout account. Only the fields of the configured
/// method(s) are required; a group whose fields are all empty is treated as "not configured".
/// </summary>
public sealed record UpsertTechnicianPayoutDetailsRequest(
    PaymentMethod PreferredMethod,
    string? InstaPayIdentifier, string? InstaPayMobile, string? InstaPayHolderName,
    string? BankName, string? BankBeneficiaryName, string? BankAccountNumber, string? BankIban);

/// <summary>Full values are null in masked views (admin lists); the owner and administrators recording a payout see them.</summary>
public sealed record InstaPayPayoutAccountDto(string? Identifier, string? Mobile, string HolderName, string IdentifierMasked, string? MobileMasked);
public sealed record BankPayoutAccountDto(string BankName, string BeneficiaryName, string? AccountNumber, string? Iban, string AccountNumberMasked, string? IbanMasked);
public sealed record TechnicianPayoutDetailsDto(
    bool Configured, PaymentMethod? PreferredMethod, InstaPayPayoutAccountDto? InstaPay, BankPayoutAccountDto? Bank, DateTime? UpdatedAt,
    /// <summary>True when stored values exist but cannot be decrypted (key ring lost); the technician must re-enter them.</summary>
    bool DecryptionFailed);

public enum PayoutDestinationState
{
    /// <summary>Unpaid payout and the technician has a configured account for the shown method.</summary>
    CONFIGURED = 1,
    /// <summary>Unpaid payout and the technician has not configured any payout account.</summary>
    MISSING = 2,
    /// <summary>Paid payout with an immutable destination snapshot.</summary>
    SNAPSHOT = 3,
    /// <summary>Paid before destination snapshots existed (or the snapshot cannot be decrypted) — nothing is fabricated.</summary>
    UNAVAILABLE = 4
}

/// <summary>Masked destination summary, safe for lists and the technician's own earnings page.</summary>
public sealed record PayoutDestinationDto(
    PayoutDestinationState State, PaymentMethod? Method, bool IsPreferred, bool HasAlternative,
    string? HolderName, string? BankName, string? AccountNumberMasked, string? IbanMasked, string? InstaPayIdentifierMasked, string? MobileMasked,
    PayoutDestinationSource? Source, DateTime? RecordedAt);

/// <summary>Full destination snapshot (administrators only).</summary>
public sealed record PayoutDestinationSnapshotDto(
    PaymentMethod Method, PayoutDestinationSource Source, string HolderName, string? BankName,
    string? AccountIdentifier, string AccountIdentifierMasked, string? Iban, string? IbanMasked, string? Mobile, string? MobileMasked,
    string TransferReference, DateTime RecordedAt, int RecordedByAdminId, bool DecryptionFailed);

/// <summary>Administrator view used while recording a transfer: the payout, the technician's current accounts and the snapshot (if paid).</summary>
public sealed record AdminPayoutDetailDto(PayoutDto Payout, TechnicianPayoutDetailsDto TechnicianPayoutDetails, PayoutDestinationSnapshotDto? Snapshot);

/// <summary>Destination entered by the administrator when the technician has no usable configured account for the chosen method.</summary>
public sealed record PayoutDestinationInput(string HolderName, string? BankName, string? AccountNumber, string? Iban, string? InstaPayIdentifier, string? Mobile);

/// <summary>Electronic earnings summary: held (service not finished), available (payable now) and paid.</summary>
public sealed record PayoutSummaryDto(decimal TotalBookingAmount, decimal TotalCommission, decimal TotalPayout, decimal HeldPayout, decimal AvailablePayout, decimal PaidPayout, int Count, string Currency);
public sealed record TechnicianPayoutsDto(PayoutSummaryDto Summary, IReadOnlyList<PayoutDto> Items);
/// <summary>
/// Records a manual transfer. When <see cref="Destination"/> is omitted the technician's configured account for
/// <see cref="Method"/> is snapshotted; when supplied it is validated and recorded as ADMIN_ENTERED.
/// </summary>
public sealed record MarkPayoutPaidRequest(PaymentMethod Method, string BankTransferReference, string? Note, PayoutDestinationInput? Destination = null);

// ---------------------------------------------------------------- commission debt & settlements (cash bookings)

public sealed record CommissionDebtDto(
    int Id, int BookingId, string ServiceNameAr, string ServiceNameEn, decimal BookingTotal, decimal CommissionRate,
    decimal Amount, decimal SettledAmount, decimal RemainingAmount, string Currency, CommissionDebtStatus Status,
    DateTime CreatedAt, DateTime? SettledAt);

public sealed record SettlementAllocationDto(int DebtId, int BookingId, decimal Amount);

public sealed record CommissionSettlementDto(
    int Id, int TechnicianId, string TechnicianName, decimal DeclaredAmount, decimal? VerifiedAmount, string Currency, PaymentMethod Method,
    string TransferReference, string? Note, string? ReceiptUrl, string? ReceiptFileName, SettlementStatus Status, DateTime SubmittedAt,
    DateTime? ReviewedAt, int? ReviewedByAdminId, string? RejectionReason, IReadOnlyList<SettlementAllocationDto> Allocations);

/// <summary>Technician-facing commission account: what is owed, what was paid, what is pending.</summary>
public sealed record CommissionAccountDto(
    decimal TotalCommission,
    decimal SettledAmount,
    decimal OutstandingAmount,
    decimal PendingVerificationAmount,
    bool IsBlockedFromNewJobs,
    string Currency,
    IReadOnlyList<CommissionDebtDto> Debts,
    IReadOnlyList<CommissionSettlementDto> Settlements,
    IReadOnlyList<PaymentInstructionsDto> PlatformAccounts);

public sealed record SubmitSettlementRequest(decimal Amount, PaymentMethod Method, string TransferReference, string? Note);
public sealed record VerifySettlementRequest(decimal? VerifiedAmount, string? Note);
public sealed record RejectSettlementRequest(string Reason);

public sealed record AdminTechnicianCommissionDto(int TechnicianId, string TechnicianName, decimal OutstandingAmount, decimal PendingVerificationAmount, int OpenDebts, string Currency);
