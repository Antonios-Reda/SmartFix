namespace SmartFix.Domain.Enums;

public enum UserRole { Customer = 1, Technician = 2, Admin = 3 }

public enum AccountStatus { Active = 1, Blocked = 2 }

public enum VerificationStatus { PendingVerification = 1, Verified = 2, Rejected = 3 }

/// <summary>Pricing unit of a catalog service. Names are stored as-is in the database.</summary>
public enum PricingUnit { DAY = 1, METER = 2, PIECE = 3, FIXED = 4 }

public enum ServiceRequestStatus { Open = 1, Booked = 2, Completed = 3, Cancelled = 4 }

public enum BookingStatus
{
    REQUESTED = 1,
    ACCEPTED = 2,
    DECLINED = 3,
    CANCELLED = 4,
    ON_THE_WAY = 5,
    ARRIVED = 6,
    IN_PROGRESS = 7,
    COMPLETED = 8,
    CLOSED = 9
}

public enum PaymentMethod { CASH = 1, BANK_TRANSFER = 2, INSTAPAY = 3 }

/// <summary>
/// Customer payment status. Money direction depends on the method:
/// cash goes customer → technician (PAID once the technician confirms receipt), bank transfer / InstaPay go
/// customer → platform (PAID once an administrator verifies the transfer).
/// </summary>
public enum PaymentStatus
{
    PENDING_PAYMENT = 1,
    /// <summary>Electronic only: the customer submitted a transfer reference / receipt; an administrator must verify it.</summary>
    AWAITING_VERIFICATION = 2,
    /// <summary>Funds received (by the technician for cash, by the platform for electronic methods).</summary>
    PAID = 4,
    /// <summary>Electronic only: the submitted proof was rejected; the customer may submit a new one.</summary>
    REJECTED = 5
}

/// <summary>
/// Platform → technician payout record (electronic methods only; cash never produces a payout).
/// PENDING = payment verified but the service is not completed yet, AVAILABLE = payable, PAID = transferred.
/// </summary>
public enum PayoutStatus { PENDING = 1, PAID = 2, AVAILABLE = 3 }

/// <summary>Commission owed by a technician to the platform for a cash booking.</summary>
public enum CommissionDebtStatus { OUTSTANDING = 1, SETTLED = 2 }

/// <summary>A technician's declared transfer to the platform covering commission debt.</summary>
public enum SettlementStatus { PENDING_VERIFICATION = 1, VERIFIED = 2, REJECTED = 3 }

public enum ComplaintStatus { OPEN = 1, UNDER_REVIEW = 2, RESOLVED = 3 }

public enum ComplaintResolutionAction { REFUND = 1, TECHNICIAN_PENALTY = 2, BLOCK_TECHNICIAN = 3 }

public enum WorkPhotoType { BEFORE = 1, AFTER = 2 }

public enum VerificationDocType { PROFILE_PHOTO = 1, NATIONAL_ID_FRONT = 2, NATIONAL_ID_BACK = 3, CERTIFICATE = 4 }

public enum NotificationType
{
    BookingRequested = 1,
    BookingAccepted = 2,
    BookingDeclined = 3,
    BookingCancelled = 4,
    BookingStatusChanged = 5,
    TechnicianOnTheWay = 6,
    PaymentProofSubmitted = 7,
    PaymentConfirmed = 8,
    PaymentRejected = 9,
    CashReceivedConfirmed = 10,
    ComplaintStatusUpdated = 11,
    VerificationApproved = 12,
    VerificationRejected = 13,
    NewMessage = 14,
    PayoutPaid = 15,
    BookingClosed = 16,
    ReviewReceived = 17,
    AccountBlocked = 18,
    SettlementSubmitted = 19,
    SettlementVerified = 20,
    SettlementRejected = 21,
    /// <summary>Legacy (pre payment redesign): customer self-reported a cash payment. Kept so history stays readable; never emitted.</summary>
    CashConfirmedByCustomer = 22,
    /// <summary>A party of a complaint (technician, customer or administrator) posted a response.</summary>
    ComplaintResponseAdded = 23
}

/// <summary>Where the destination recorded on a paid payout came from.</summary>
public enum PayoutDestinationSource
{
    /// <summary>Copied from the technician's configured payout account at the moment the payout was marked paid.</summary>
    TECHNICIAN_PROFILE = 1,
    /// <summary>Entered by the administrator who recorded the transfer (the technician had no usable configured account).</summary>
    ADMIN_ENTERED = 2
}

public enum ChatRole { User = 1, Assistant = 2 }

public enum ContentStatus { Visible = 1, Hidden = 2, Deleted = 3 }

public enum AiAnalysisStatus { Completed = 1, Unavailable = 2, Failed = 3 }

public enum StoredFileKind
{
    RequestImage = 1,
    WorkPhoto = 2,
    PaymentProof = 3,
    VerificationDoc = 4,
    ComplaintEvidence = 5,
    TechnicianPhoto = 6,
    SettlementReceipt = 7
}
