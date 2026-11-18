using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Domain.Services;

/// <summary>
/// Payment workflow rules (pure, no I/O). Money direction differs per method:
///
///   Cash         customer → technician:  PENDING_PAYMENT → PAID (technician confirms receipt; creates a commission debt)
///   Bank/InstaPay customer → platform:   PENDING_PAYMENT → AWAITING_VERIFICATION → PAID (admin verifies)
///                                                                               → REJECTED → AWAITING_VERIFICATION (new proof)
///
/// Booking gates derived from the payment:
///   - electronic payments must be PAID before the technician departs (ON_THE_WAY / ARRIVED / IN_PROGRESS);
///   - no booking can be COMPLETED until its payment is PAID (cash: receipt confirmed; electronic: verified).
/// </summary>
public static class PaymentStateMachine
{
    public static bool IsElectronic(PaymentMethod method) => method is PaymentMethod.BANK_TRANSFER or PaymentMethod.INSTAPAY;

    /// <summary>Booking statuses during which the customer may still change the payment method.</summary>
    public static bool AllowsMethodChange(BookingStatus bookingStatus, PaymentStatus paymentStatus) =>
        bookingStatus == BookingStatus.ACCEPTED && paymentStatus is PaymentStatus.PENDING_PAYMENT or PaymentStatus.REJECTED;

    public static void EnsureMethodChange(BookingStatus bookingStatus, PaymentStatus paymentStatus)
    {
        if (paymentStatus is not (PaymentStatus.PENDING_PAYMENT or PaymentStatus.REJECTED))
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, "The payment method can no longer be changed.");
        if (bookingStatus != BookingStatus.ACCEPTED)
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, "The payment method can only be changed while the booking is accepted and the technician has not departed.");
    }

    public static void EnsureProofSubmission(PaymentMethod method, PaymentStatus current, BookingStatus bookingStatus)
    {
        if (!IsElectronic(method))
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, "Cash payments do not use transfer proofs.");
        if (bookingStatus is BookingStatus.REQUESTED or BookingStatus.DECLINED or BookingStatus.CANCELLED)
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, "Payment is only possible for accepted bookings.");
        if (current is not (PaymentStatus.PENDING_PAYMENT or PaymentStatus.REJECTED or PaymentStatus.AWAITING_VERIFICATION))
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, $"A proof cannot be submitted while the payment is {current}.");
    }

    /// <summary>Technician confirms cash receipt: cash method, on-site booking statuses, not already paid.</summary>
    public static void EnsureCashReceipt(PaymentMethod method, PaymentStatus current, BookingStatus bookingStatus)
    {
        if (method != PaymentMethod.CASH)
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, "Only cash payments are confirmed by the technician.");
        if (current == PaymentStatus.PAID)
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, "The cash receipt has already been confirmed.");
        if (bookingStatus is not (BookingStatus.ARRIVED or BookingStatus.IN_PROGRESS))
            throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Cash can be confirmed after arriving at the customer and before completing the job.");
    }

    public static void EnsureAdminReview(PaymentMethod method, PaymentStatus current)
    {
        if (!IsElectronic(method))
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, "Cash payments are not verified by administrators; the technician confirms the receipt.");
        if (current != PaymentStatus.AWAITING_VERIFICATION)
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, $"Payment in status {current} is not awaiting verification.");
    }

    public static bool IsAwaitingReview(PaymentStatus status) => status == PaymentStatus.AWAITING_VERIFICATION;

    /// <summary>
    /// Gate applied before a technician-driven booking transition. <paramref name="method"/> / <paramref name="status"/>
    /// are null when no payment row exists yet (which only happens before acceptance).
    /// </summary>
    public static void EnsureBookingTransitionAllowed(BookingStatus target, PaymentMethod? method, PaymentStatus? status)
    {
        if (method is null || status is null) return;

        var departing = target is BookingStatus.ON_THE_WAY or BookingStatus.ARRIVED or BookingStatus.IN_PROGRESS;
        if (departing && IsElectronic(method.Value) && status != PaymentStatus.PAID)
            throw new BusinessRuleException(ErrorCodes.PaymentNotVerified,
                "The customer's transfer must be verified by the platform before you can start this job.", new { method = method.ToString(), paymentStatus = status.ToString() });

        if (target == BookingStatus.COMPLETED && status != PaymentStatus.PAID)
        {
            if (method == PaymentMethod.CASH)
                throw new BusinessRuleException(ErrorCodes.CashNotConfirmed, "Confirm that you received the cash payment before completing the job.");
            throw new BusinessRuleException(ErrorCodes.PaymentNotVerified, "The customer's transfer must be verified before the job can be completed.");
        }
    }
}
