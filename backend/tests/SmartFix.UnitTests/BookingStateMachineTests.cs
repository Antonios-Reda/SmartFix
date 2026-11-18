using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;
using Xunit;

namespace SmartFix.UnitTests;

public class BookingStateMachineTests
{
    [Theory]
    [InlineData(BookingStatus.REQUESTED, BookingStatus.ACCEPTED, UserRole.Technician, true)]
    [InlineData(BookingStatus.REQUESTED, BookingStatus.DECLINED, UserRole.Technician, true)]
    [InlineData(BookingStatus.REQUESTED, BookingStatus.CANCELLED, UserRole.Customer, true)]
    [InlineData(BookingStatus.REQUESTED, BookingStatus.ACCEPTED, UserRole.Customer, false)]
    [InlineData(BookingStatus.ACCEPTED, BookingStatus.ON_THE_WAY, UserRole.Technician, true)]
    [InlineData(BookingStatus.ACCEPTED, BookingStatus.CANCELLED, UserRole.Customer, true)]
    [InlineData(BookingStatus.ACCEPTED, BookingStatus.ARRIVED, UserRole.Technician, false)]
    [InlineData(BookingStatus.ON_THE_WAY, BookingStatus.ARRIVED, UserRole.Technician, true)]
    [InlineData(BookingStatus.ON_THE_WAY, BookingStatus.CANCELLED, UserRole.Customer, false)]
    [InlineData(BookingStatus.ARRIVED, BookingStatus.IN_PROGRESS, UserRole.Technician, true)]
    [InlineData(BookingStatus.IN_PROGRESS, BookingStatus.COMPLETED, UserRole.Technician, true)]
    [InlineData(BookingStatus.IN_PROGRESS, BookingStatus.COMPLETED, UserRole.Customer, false)]
    [InlineData(BookingStatus.COMPLETED, BookingStatus.CLOSED, UserRole.Admin, true)]
    [InlineData(BookingStatus.COMPLETED, BookingStatus.CLOSED, UserRole.Technician, false)]
    [InlineData(BookingStatus.COMPLETED, BookingStatus.CLOSED, UserRole.Customer, false)]
    [InlineData(BookingStatus.CLOSED, BookingStatus.COMPLETED, UserRole.Admin, false)]
    [InlineData(BookingStatus.CANCELLED, BookingStatus.ACCEPTED, UserRole.Technician, false)]
    [InlineData(BookingStatus.DECLINED, BookingStatus.ACCEPTED, UserRole.Technician, false)]
    public void Transition_matrix(BookingStatus from, BookingStatus to, UserRole actor, bool expected)
        => Assert.Equal(expected, BookingStateMachine.CanTransition(from, to, actor));

    [Fact]
    public void Starting_work_requires_before_photos()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => BookingStateMachine.EnsureTransition(BookingStatus.ARRIVED, BookingStatus.IN_PROGRESS, UserRole.Technician, hasBeforePhotos: false, hasAfterPhotos: false));
        Assert.Equal(ErrorCodes.BeforePhotosRequired, ex.Code);
        BookingStateMachine.EnsureTransition(BookingStatus.ARRIVED, BookingStatus.IN_PROGRESS, UserRole.Technician, true, false);
    }

    [Fact]
    public void Completing_work_requires_after_photos()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => BookingStateMachine.EnsureTransition(BookingStatus.IN_PROGRESS, BookingStatus.COMPLETED, UserRole.Technician, true, hasAfterPhotos: false));
        Assert.Equal(ErrorCodes.AfterPhotosRequired, ex.Code);
        BookingStateMachine.EnsureTransition(BookingStatus.IN_PROGRESS, BookingStatus.COMPLETED, UserRole.Technician, true, true);
    }

    [Fact]
    public void Invalid_transition_reports_stable_error_code()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => BookingStateMachine.EnsureTransition(BookingStatus.REQUESTED, BookingStatus.COMPLETED, UserRole.Technician, true, true));
        Assert.Equal(ErrorCodes.InvalidStateTransition, ex.Code);
    }

    [Fact]
    public void Active_statuses_exclude_terminal_and_requested()
    {
        Assert.DoesNotContain(BookingStatus.REQUESTED, BookingStateMachine.ActiveStatuses);
        Assert.DoesNotContain(BookingStatus.COMPLETED, BookingStateMachine.ActiveStatuses);
        Assert.Contains(BookingStatus.ACCEPTED, BookingStateMachine.ActiveStatuses);
        Assert.Contains(BookingStatus.IN_PROGRESS, BookingStateMachine.ActiveStatuses);
        Assert.Equal(new[] { BookingStatus.ON_THE_WAY }, BookingStateMachine.TrackingStatuses);
    }

    [Fact]
    public void Full_name_is_revealed_only_after_acceptance()
    {
        Assert.False(BookingStateMachine.RevealsTechnicianFullName(BookingStatus.REQUESTED));
        Assert.False(BookingStateMachine.RevealsTechnicianFullName(BookingStatus.DECLINED));
        Assert.True(BookingStateMachine.RevealsTechnicianFullName(BookingStatus.ACCEPTED));
        Assert.True(BookingStateMachine.RevealsTechnicianFullName(BookingStatus.COMPLETED));
    }
}

public class PaymentStateMachineTests
{
    [Fact]
    public void Proof_can_only_be_submitted_for_electronic_methods_on_accepted_bookings()
    {
        PaymentStateMachine.EnsureProofSubmission(PaymentMethod.BANK_TRANSFER, PaymentStatus.PENDING_PAYMENT, BookingStatus.ACCEPTED);
        PaymentStateMachine.EnsureProofSubmission(PaymentMethod.INSTAPAY, PaymentStatus.REJECTED, BookingStatus.ACCEPTED);
        // Re-submitting while awaiting verification supersedes the previous proof (allowed).
        PaymentStateMachine.EnsureProofSubmission(PaymentMethod.INSTAPAY, PaymentStatus.AWAITING_VERIFICATION, BookingStatus.ACCEPTED);
        Assert.Equal(ErrorCodes.InvalidPaymentState, Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureProofSubmission(PaymentMethod.CASH, PaymentStatus.PENDING_PAYMENT, BookingStatus.ACCEPTED)).Code);
        Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureProofSubmission(PaymentMethod.BANK_TRANSFER, PaymentStatus.PAID, BookingStatus.ACCEPTED));
        Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureProofSubmission(PaymentMethod.BANK_TRANSFER, PaymentStatus.PENDING_PAYMENT, BookingStatus.CANCELLED));
    }

    [Fact]
    public void Cash_receipt_is_confirmed_by_the_technician_on_site_only()
    {
        PaymentStateMachine.EnsureCashReceipt(PaymentMethod.CASH, PaymentStatus.PENDING_PAYMENT, BookingStatus.ARRIVED);
        PaymentStateMachine.EnsureCashReceipt(PaymentMethod.CASH, PaymentStatus.PENDING_PAYMENT, BookingStatus.IN_PROGRESS);
        Assert.Equal(ErrorCodes.InvalidPaymentState, Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureCashReceipt(PaymentMethod.INSTAPAY, PaymentStatus.PENDING_PAYMENT, BookingStatus.ARRIVED)).Code);
        Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureCashReceipt(PaymentMethod.CASH, PaymentStatus.PAID, BookingStatus.ARRIVED));
        Assert.Equal(ErrorCodes.InvalidStateTransition, Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureCashReceipt(PaymentMethod.CASH, PaymentStatus.PENDING_PAYMENT, BookingStatus.ACCEPTED)).Code);
    }

    [Fact]
    public void Admin_review_only_for_electronic_payments_awaiting_verification()
    {
        PaymentStateMachine.EnsureAdminReview(PaymentMethod.BANK_TRANSFER, PaymentStatus.AWAITING_VERIFICATION);
        PaymentStateMachine.EnsureAdminReview(PaymentMethod.INSTAPAY, PaymentStatus.AWAITING_VERIFICATION);
        Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureAdminReview(PaymentMethod.CASH, PaymentStatus.AWAITING_VERIFICATION));
        Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureAdminReview(PaymentMethod.BANK_TRANSFER, PaymentStatus.PENDING_PAYMENT));
        Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureAdminReview(PaymentMethod.BANK_TRANSFER, PaymentStatus.PAID));
        Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureAdminReview(PaymentMethod.BANK_TRANSFER, PaymentStatus.REJECTED));
    }

    [Fact]
    public void Electronic_payment_blocks_departure_until_verified_and_cash_blocks_completion_until_received()
    {
        // Electronic: nothing moves before the platform verified the transfer.
        foreach (var target in new[] { BookingStatus.ON_THE_WAY, BookingStatus.ARRIVED, BookingStatus.IN_PROGRESS, BookingStatus.COMPLETED })
        {
            Assert.Equal(ErrorCodes.PaymentNotVerified, Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureBookingTransitionAllowed(target, PaymentMethod.INSTAPAY, PaymentStatus.AWAITING_VERIFICATION)).Code);
            PaymentStateMachine.EnsureBookingTransitionAllowed(target, PaymentMethod.INSTAPAY, PaymentStatus.PAID);
        }
        // Cash: the technician may travel and work, but cannot complete before confirming the cash receipt.
        PaymentStateMachine.EnsureBookingTransitionAllowed(BookingStatus.ON_THE_WAY, PaymentMethod.CASH, PaymentStatus.PENDING_PAYMENT);
        PaymentStateMachine.EnsureBookingTransitionAllowed(BookingStatus.IN_PROGRESS, PaymentMethod.CASH, PaymentStatus.PENDING_PAYMENT);
        Assert.Equal(ErrorCodes.CashNotConfirmed, Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureBookingTransitionAllowed(BookingStatus.COMPLETED, PaymentMethod.CASH, PaymentStatus.PENDING_PAYMENT)).Code);
        PaymentStateMachine.EnsureBookingTransitionAllowed(BookingStatus.COMPLETED, PaymentMethod.CASH, PaymentStatus.PAID);
        // Cancellation is never blocked by payment state; no payment row (before acceptance) never blocks.
        PaymentStateMachine.EnsureBookingTransitionAllowed(BookingStatus.CANCELLED, PaymentMethod.INSTAPAY, PaymentStatus.AWAITING_VERIFICATION);
        PaymentStateMachine.EnsureBookingTransitionAllowed(BookingStatus.ON_THE_WAY, null, null);
    }

    [Fact]
    public void Method_can_change_only_while_accepted_and_unpaid()
    {
        Assert.True(PaymentStateMachine.AllowsMethodChange(BookingStatus.ACCEPTED, PaymentStatus.PENDING_PAYMENT));
        Assert.True(PaymentStateMachine.AllowsMethodChange(BookingStatus.ACCEPTED, PaymentStatus.REJECTED));
        Assert.False(PaymentStateMachine.AllowsMethodChange(BookingStatus.ACCEPTED, PaymentStatus.AWAITING_VERIFICATION));
        Assert.False(PaymentStateMachine.AllowsMethodChange(BookingStatus.ON_THE_WAY, PaymentStatus.PENDING_PAYMENT));
        Assert.Throws<BusinessRuleException>(() => PaymentStateMachine.EnsureMethodChange(BookingStatus.ACCEPTED, PaymentStatus.PAID));
    }
}

public class GeoMathTests
{
    [Fact]
    public void Haversine_distance_between_cairo_and_alexandria_is_about_180km()
    {
        var km = GeoMath.HaversineKm(30.0444, 31.2357, 31.2001, 29.9187);
        Assert.InRange(km, 175, 185);
    }

    [Fact]
    public void Eta_uses_configured_average_speed()
    {
        Assert.Equal(20.0, GeoMath.EtaMinutes(10, 30));
        Assert.Null(GeoMath.EtaMinutes(10, 0));
    }

    [Theory]
    [InlineData(91, 0, false)]
    [InlineData(-91, 0, false)]
    [InlineData(0, 181, false)]
    [InlineData(30.1, 31.2, true)]
    [InlineData(double.NaN, 31.2, false)]
    public void Coordinate_validation(double lat, double lng, bool valid)
        => Assert.Equal(valid, GeoMath.IsValidLatitude(lat) && GeoMath.IsValidLongitude(lng));
}
