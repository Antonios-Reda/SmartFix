namespace SmartFix.Domain.Exceptions;

/// <summary>Stable, machine-readable error codes returned to the frontend (translated client-side).</summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string NotFound = "NOT_FOUND";
    public const string Forbidden = "FORBIDDEN";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string AccountBlocked = "ACCOUNT_BLOCKED";
    public const string AccountDeleted = "ACCOUNT_DELETED";
    public const string EmailAlreadyRegistered = "EMAIL_ALREADY_REGISTERED";
    public const string InvalidToken = "INVALID_TOKEN";
    public const string TokenReuseDetected = "TOKEN_REUSE_DETECTED";
    public const string CsrfValidationFailed = "CSRF_VALIDATION_FAILED";
    public const string RateLimited = "RATE_LIMITED";
    public const string Conflict = "CONFLICT";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string InvalidStateTransition = "INVALID_STATE_TRANSITION";
    public const string BeforePhotosRequired = "BEFORE_PHOTOS_REQUIRED";
    public const string AfterPhotosRequired = "AFTER_PHOTOS_REQUIRED";
    public const string TechnicianNotEligible = "TECHNICIAN_NOT_ELIGIBLE";
    public const string TechnicianBookingLimitReached = "TECHNICIAN_BOOKING_LIMIT_REACHED";
    public const string TechnicianNotVerified = "TECHNICIAN_NOT_VERIFIED";
    public const string RequestAlreadyBooked = "REQUEST_ALREADY_BOOKED";
    public const string ReviewAlreadyExists = "REVIEW_ALREADY_EXISTS";
    public const string ReviewNotAllowedYet = "REVIEW_NOT_ALLOWED_YET";
    public const string PaymentNotConfirmed = "PAYMENT_NOT_CONFIRMED";
    public const string OpenComplaintExists = "OPEN_COMPLAINT_EXISTS";
    public const string BookingNotCompleted = "BOOKING_NOT_COMPLETED";
    public const string InvalidPaymentState = "INVALID_PAYMENT_STATE";
    public const string PaymentNotVerified = "PAYMENT_NOT_VERIFIED";
    public const string CashNotConfirmed = "CASH_NOT_CONFIRMED";
    public const string CommissionDebtOutstanding = "COMMISSION_DEBT_OUTSTANDING";
    public const string NoOutstandingDebt = "NO_OUTSTANDING_DEBT";
    public const string SettlementExceedsDebt = "SETTLEMENT_EXCEEDS_DEBT";
    public const string SettlementPending = "SETTLEMENT_PENDING";
    public const string PaymentMethodNotConfigured = "PAYMENT_METHOD_NOT_CONFIGURED";
    public const string InvalidSchedule = "INVALID_SCHEDULE";
    public const string ScheduleConflict = "SCHEDULE_CONFLICT";
    public const string PasswordPolicyViolation = "PASSWORD_POLICY_VIOLATION";
    public const string PaymentProofRequired = "PAYMENT_PROOF_REQUIRED";
    public const string FileTooLarge = "FILE_TOO_LARGE";
    public const string FileTypeNotAllowed = "FILE_TYPE_NOT_ALLOWED";
    public const string FileInvalid = "FILE_INVALID";
    public const string TooManyFiles = "TOO_MANY_FILES";
    public const string InvalidQuantity = "INVALID_QUANTITY";
    public const string QuantityTooLarge = "QUANTITY_TOO_LARGE";
    public const string InvalidPrice = "INVALID_PRICE";
    public const string TrackingNotAllowed = "TRACKING_NOT_ALLOWED";
    public const string TrackingConsentRequired = "TRACKING_CONSENT_REQUIRED";
    public const string InvalidCoordinates = "INVALID_COORDINATES";
    public const string IdempotencyKeyRequired = "IDEMPOTENCY_KEY_REQUIRED";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";
    public const string RequestInProgress = "REQUEST_IN_PROGRESS";
    public const string ChatLanguageRequired = "CHAT_LANGUAGE_REQUIRED";
    public const string ChatUnavailable = "CHAT_UNAVAILABLE";
    public const string ServiceInactive = "SERVICE_INACTIVE";
    public const string AreaMismatch = "AREA_MISMATCH";
    public const string ProfileIncomplete = "PROFILE_INCOMPLETE";
    public const string PayoutDestinationMissing = "PAYOUT_DESTINATION_MISSING";
    public const string ServerError = "SERVER_ERROR";
}

public class DomainException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }
    public object? Details { get; }

    public DomainException(string code, string message, int statusCode = 400, object? details = null) : base(message)
    {
        Code = code;
        StatusCode = statusCode;
        Details = details;
    }
}

public class NotFoundException : DomainException
{
    public NotFoundException(string entity, object? key = null)
        : base(ErrorCodes.NotFound, key is null ? $"{entity} was not found." : $"{entity} '{key}' was not found.", 404) { }
}

public class ForbiddenException : DomainException
{
    public ForbiddenException(string message = "You are not allowed to access this resource.")
        : base(ErrorCodes.Forbidden, message, 403) { }
}

public class UnauthorizedException : DomainException
{
    public UnauthorizedException(string code = ErrorCodes.Unauthorized, string message = "Authentication is required.")
        : base(code, message, 401) { }
}

public class ConflictException : DomainException
{
    public ConflictException(string code, string message) : base(code, message, 409) { }
}

public class BusinessRuleException : DomainException
{
    public BusinessRuleException(string code, string message, object? details = null) : base(code, message, 422, details) { }
}

public class ValidationFailedException : DomainException
{
    public IDictionary<string, string[]> Errors { get; }
    public ValidationFailedException(IDictionary<string, string[]> errors)
        : base(ErrorCodes.ValidationFailed, "One or more validation errors occurred.", 400, errors)
    {
        Errors = errors;
    }
}
