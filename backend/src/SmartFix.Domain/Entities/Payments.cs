using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

/// <summary>
/// One payment per booking. The amount is the booking's frozen total; who receives the money depends on the
/// method (cash → technician, bank transfer / InstaPay → platform).
/// </summary>
public class Payment : BaseEntity
{
    public int BookingId { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.PENDING_PAYMENT;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public string ProviderName { get; set; } = "Manual";
    public string? ProviderReference { get; set; }

    /// <summary>Legacy (pre-redesign): moment the customer self-reported paying cash. Informational only.</summary>
    public DateTime? CustomerCashConfirmedAt { get; set; }

    /// <summary>Cash only: moment the assigned technician confirmed receiving the cash from the customer.</summary>
    public DateTime? CashReceivedAt { get; set; }
    public int? CashReceivedByTechnicianId { get; set; }

    /// <summary>Electronic only: moment an administrator verified that the platform received the transfer.</summary>
    public DateTime? ConfirmedAt { get; set; }
    public int? ConfirmedByAdminId { get; set; }
    public DateTime? RejectedAt { get; set; }
    public int? RejectedByAdminId { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public byte[]? RowVersion { get; set; }

    public Booking Booking { get; set; } = null!;
    public ICollection<PaymentProof> Proofs { get; set; } = new List<PaymentProof>();
}

public class PaymentProof : BaseEntity, IStoredFile
{
    public int PaymentId { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string? OriginalFileName { get; set; }
    public string? Note { get; set; }
    public string? TransferReference { get; set; }
    public bool IsSuperseded { get; set; }
    public Payment Payment { get; set; } = null!;
}

/// <summary>
/// Platform → technician payout for an electronically paid booking. Created when the payment is verified,
/// becomes AVAILABLE once the service is completed, and PAID when an administrator records the transfer.
/// Cash bookings never create payouts (the technician already holds the money).
/// </summary>
public class Payout : BaseEntity
{
    public int BookingId { get; set; }
    public int TechnicianId { get; set; }
    public int PaymentId { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal PayoutAmount { get; set; }
    public string Currency { get; set; } = "EGP";
    public PayoutStatus Status { get; set; } = PayoutStatus.PENDING;
    public DateTime? AvailableAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public int? PaidByAdminId { get; set; }
    /// <summary>Transfer method used by the platform (BANK_TRANSFER or INSTAPAY); null until paid.</summary>
    public PaymentMethod? Method { get; set; }
    public string? BankTransferReference { get; set; }
    public string? Note { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public byte[]? RowVersion { get; set; }

    public Booking Booking { get; set; } = null!;
    public Technician Technician { get; set; } = null!;
    public Payment Payment { get; set; } = null!;
    /// <summary>Immutable record of where the money was actually sent; null until paid (and for payouts paid before snapshots existed).</summary>
    public PayoutDestinationSnapshot? DestinationSnapshot { get; set; }
}

/// <summary>
/// Commission owed by a technician to the platform for one cash booking. Created exactly once when the technician
/// confirms the cash receipt; the amount is the commission frozen on the booking. Settled only through verified
/// settlements (see <see cref="CommissionSettlementAllocation"/>).
/// </summary>
public class CommissionDebt : BaseEntity
{
    public int BookingId { get; set; }
    public int TechnicianId { get; set; }
    public int PaymentId { get; set; }
    public decimal Amount { get; set; }
    public decimal SettledAmount { get; set; }
    public string Currency { get; set; } = "EGP";
    public CommissionDebtStatus Status { get; set; } = CommissionDebtStatus.OUTSTANDING;
    public DateTime? SettledAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public byte[]? RowVersion { get; set; }

    public decimal RemainingAmount => Amount - SettledAmount;

    public Booking Booking { get; set; } = null!;
    public Technician Technician { get; set; } = null!;
    public Payment Payment { get; set; } = null!;
    public ICollection<CommissionSettlementAllocation> Allocations { get; set; } = new List<CommissionSettlementAllocation>();
}

/// <summary>
/// A transfer declared by a technician to settle commission debt. Nothing is settled until an administrator verifies
/// it; the verified amount (which may be lower than the declared amount) is then allocated to the oldest debts first.
/// </summary>
public class CommissionSettlement : BaseEntity
{
    public int TechnicianId { get; set; }
    public decimal DeclaredAmount { get; set; }
    public decimal? VerifiedAmount { get; set; }
    public string Currency { get; set; } = "EGP";
    public PaymentMethod Method { get; set; }
    public string TransferReference { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string? ReceiptStoragePath { get; set; }
    public string? ReceiptContentType { get; set; }
    public long? ReceiptSizeBytes { get; set; }
    public string? ReceiptFileName { get; set; }
    public SettlementStatus Status { get; set; } = SettlementStatus.PENDING_VERIFICATION;
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
    public int? ReviewedByAdminId { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public byte[]? RowVersion { get; set; }

    public Technician Technician { get; set; } = null!;
    public ICollection<CommissionSettlementAllocation> Allocations { get; set; } = new List<CommissionSettlementAllocation>();
}

/// <summary>Immutable ledger line: part of a verified settlement applied to one debt.</summary>
public class CommissionSettlementAllocation : BaseEntity
{
    public int SettlementId { get; set; }
    public int DebtId { get; set; }
    public decimal Amount { get; set; }

    public CommissionSettlement Settlement { get; set; } = null!;
    public CommissionDebt Debt { get; set; } = null!;
}
