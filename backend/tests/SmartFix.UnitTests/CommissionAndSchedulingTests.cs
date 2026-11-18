using SmartFix.Application.Common.Models;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;
using System.Text.Json;
using Xunit;

namespace SmartFix.UnitTests;

public class CommissionCalculationTests
{
    [Theory]
    [InlineData(PaymentMethod.CASH)]
    [InlineData(PaymentMethod.BANK_TRANSFER)]
    [InlineData(PaymentMethod.INSTAPAY)]
    public void Service_of_1000_with_10_percent_commission_splits_100_and_900_for_every_method(PaymentMethod method)
    {
        // The split never depends on the method — only the money flow direction does.
        var quote = PricingCalculator.Calculate(PricingUnit.FIXED, 1000m, 1m, false, 0.25m, 0.10m);
        Assert.Equal(1000m, quote.TotalAmount);
        Assert.Equal(100m, quote.CommissionAmount);
        Assert.Equal(900m, quote.TechnicianPayout);

        if (method == PaymentMethod.CASH)
        {
            // Customer → technician: the technician keeps 1000 and owes the platform 100; the platform pays out nothing.
            var debt = new CommissionDebt { Amount = quote.CommissionAmount };
            Assert.Equal(100m, CommissionLedger.Outstanding(new[] { debt }));
            Assert.Equal(0m, quote.TotalAmount - quote.CommissionAmount - quote.TechnicianPayout);
        }
        else
        {
            // Customer → platform → technician: the platform holds 1000 and owes the technician 900.
            Assert.Equal(900m, quote.TotalAmount - quote.CommissionAmount);
        }
    }

    [Fact]
    public void Commission_uses_decimal_rounding_half_away_from_zero()
    {
        var quote = PricingCalculator.Calculate(PricingUnit.METER, 33.33m, 3m, false, 0m, 0.125m);
        Assert.Equal(99.99m, quote.TotalAmount);
        Assert.Equal(12.50m, quote.CommissionAmount); // 12.49875 → 12.50
        Assert.Equal(87.49m, quote.TechnicianPayout);
        Assert.Equal(quote.TotalAmount, quote.CommissionAmount + quote.TechnicianPayout);
        Assert.Equal(0.13m, CommissionLedger.Round(0.125m));
    }
}

public class CommissionLedgerTests
{
    private static CommissionDebt Debt(int id, decimal amount, int ageDays) => new()
    {
        Id = id, Amount = amount, SettledAmount = 0m, Status = CommissionDebtStatus.OUTSTANDING,
        CreatedAt = DateTime.UtcNow.AddDays(-ageDays)
    };

    [Fact]
    public void Outstanding_ignores_settled_debts_and_counts_partial_settlements()
    {
        var debts = new[]
        {
            Debt(1, 100m, 3),
            new CommissionDebt { Id = 2, Amount = 50m, SettledAmount = 50m, Status = CommissionDebtStatus.SETTLED },
            new CommissionDebt { Id = 3, Amount = 80m, SettledAmount = 30m, Status = CommissionDebtStatus.OUTSTANDING }
        };
        Assert.Equal(150m, CommissionLedger.Outstanding(debts));
        Assert.False(CommissionLedger.IsEligibleForNewJobs(debts));
        Assert.True(CommissionLedger.IsEligibleForNewJobs(new[] { debts[1] }));
        Assert.True(CommissionLedger.IsEligibleForNewJobs(Array.Empty<CommissionDebt>()));
    }

    [Fact]
    public void Allocation_settles_oldest_debts_first_and_keeps_the_technician_blocked_until_fully_settled()
    {
        var oldest = Debt(1, 100m, 10);
        var middle = Debt(2, 40m, 5);
        var newest = Debt(3, 60m, 1);
        var settlement = new CommissionSettlement { Id = 7, TechnicianId = 1, DeclaredAmount = 120m };
        var now = DateTime.UtcNow;

        var lines = CommissionLedger.Allocate(settlement, 120m, new[] { newest, oldest, middle }, now);

        Assert.Equal(2, lines.Count);
        Assert.Equal((1, 100m), (lines[0].DebtId, lines[0].Amount));
        Assert.Equal((2, 20m), (lines[1].DebtId, lines[1].Amount));
        Assert.Equal(CommissionDebtStatus.SETTLED, oldest.Status);
        Assert.NotNull(oldest.SettledAt);
        Assert.Equal(CommissionDebtStatus.OUTSTANDING, middle.Status);
        Assert.Equal(20m, middle.SettledAmount);
        Assert.Equal(CommissionDebtStatus.OUTSTANDING, newest.Status);
        // 80 EGP still owed → still blocked from new jobs (partial settlements never unblock).
        Assert.Equal(80m, CommissionLedger.Outstanding(new[] { oldest, middle, newest }));
        Assert.False(CommissionLedger.IsEligibleForNewJobs(new[] { oldest, middle, newest }));

        var rest = CommissionLedger.Allocate(settlement, 80m, new[] { oldest, middle, newest }, now);
        Assert.Equal(2, rest.Count);
        Assert.True(CommissionLedger.IsEligibleForNewJobs(new[] { oldest, middle, newest }));
    }

    [Fact]
    public void Allocation_rejects_zero_and_over_payments()
    {
        var debt = Debt(1, 100m, 1);
        var settlement = new CommissionSettlement { Id = 1, TechnicianId = 1, DeclaredAmount = 150m };
        Assert.Equal(ErrorCodes.SettlementExceedsDebt, Assert.Throws<BusinessRuleException>(() => CommissionLedger.Allocate(settlement, 150m, new[] { debt }, DateTime.UtcNow)).Code);
        Assert.Throws<BusinessRuleException>(() => CommissionLedger.Allocate(settlement, 0m, new[] { debt }, DateTime.UtcNow));
        Assert.Equal(0m, debt.SettledAmount);
    }
}

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Strong-Pass-123")]
    [InlineData("Customer-Pass-12345")]
    [InlineData("Aa1!aaaaaa")]
    public void Accepts_compliant_passwords(string password) => Assert.True(PasswordPolicy.IsValid(password));

    [Theory]
    [InlineData("Short1!", "PASSWORD_TOO_SHORT")]
    [InlineData("alllowercase1!", "PASSWORD_NEEDS_UPPERCASE")]
    [InlineData("ALLUPPERCASE1!", "PASSWORD_NEEDS_LOWERCASE")]
    [InlineData("NoDigitsHere!", "PASSWORD_NEEDS_DIGIT")]
    [InlineData("NoSpecial1234", "PASSWORD_NEEDS_SPECIAL")]
    public void Reports_each_missing_rule(string password, string expectedCode)
    {
        var violations = PasswordPolicy.Violations(password);
        Assert.Contains(expectedCode, violations);
        Assert.False(PasswordPolicy.IsValid(password));
    }

    [Fact]
    public void Reports_all_violations_at_once_for_a_weak_password()
    {
        var violations = PasswordPolicy.Violations("abc");
        Assert.Contains("PASSWORD_TOO_SHORT", violations);
        Assert.Contains("PASSWORD_NEEDS_UPPERCASE", violations);
        Assert.Contains("PASSWORD_NEEDS_DIGIT", violations);
        Assert.Contains("PASSWORD_NEEDS_SPECIAL", violations);
        Assert.NotEmpty(PasswordPolicy.Violations(null));
    }
}

public class SchedulingRulesTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 14, 7, 0); // Monday 14:07 Cairo

    private static string Reason(BusinessRuleException ex) =>
        JsonSerializer.SerializeToElement(ex.Details).GetProperty("reason").GetString() ?? string.Empty;

    [Fact]
    public void Rejects_past_same_day_slots_in_cairo_time()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => SchedulingRules.EnsureValidAppointment(new DateTime(2026, 11, 9, 13, 45, 0), Now));
        Assert.Equal(ErrorCodes.InvalidSchedule, ex.Code);
        Assert.Equal("PAST", Reason(ex));
        Assert.Throws<BusinessRuleException>(() => SchedulingRules.EnsureValidAppointment(new DateTime(2026, 11, 8, 18, 0, 0), Now));
    }

    [Fact]
    public void Accepts_the_next_aligned_slot_and_future_days()
    {
        SchedulingRules.EnsureValidAppointment(new DateTime(2026, 11, 9, 14, 15, 0), Now);
        SchedulingRules.EnsureValidAppointment(new DateTime(2026, 11, 20, 8, 0, 0), Now);
        SchedulingRules.EnsureValidAppointment(new DateTime(2026, 11, 20, 22, 45, 0), Now);
    }

    [Fact]
    public void Rejects_unaligned_out_of_hours_and_too_far_slots()
    {
        Assert.Equal("NOT_ALIGNED", Reason(Assert.Throws<BusinessRuleException>(() => SchedulingRules.EnsureValidAppointment(new DateTime(2026, 11, 10, 10, 7, 0), Now))));
        Assert.Equal("OUTSIDE_HOURS", Reason(Assert.Throws<BusinessRuleException>(() => SchedulingRules.EnsureValidAppointment(new DateTime(2026, 11, 10, 7, 45, 0), Now))));
        Assert.Equal("OUTSIDE_HOURS", Reason(Assert.Throws<BusinessRuleException>(() => SchedulingRules.EnsureValidAppointment(new DateTime(2026, 11, 10, 23, 0, 0), Now))));
        Assert.Equal("TOO_FAR", Reason(Assert.Throws<BusinessRuleException>(() => SchedulingRules.EnsureValidAppointment(Now.Date.AddDays(91).AddHours(10), Now))));
    }

    [Fact]
    public void Next_available_slot_rounds_up_and_rolls_to_the_next_service_day()
    {
        Assert.Equal(new DateTime(2026, 11, 9, 14, 15, 0), SchedulingRules.NextAvailableSlot(Now));
        Assert.Equal(new DateTime(2026, 11, 10, 8, 0, 0), SchedulingRules.NextAvailableSlot(new DateTime(2026, 11, 9, 22, 50, 0)));
        Assert.Equal(new DateTime(2026, 11, 9, 8, 0, 0), SchedulingRules.NextAvailableSlot(new DateTime(2026, 11, 9, 3, 20, 0)));
        Assert.Equal(new DateTime(2026, 11, 9, 14, 0, 0), SchedulingRules.NextAvailableSlot(new DateTime(2026, 11, 9, 14, 0, 0)));
    }

    [Fact]
    public void Cairo_conversion_applies_the_egypt_offset_and_round_trips()
    {
        var utc = new DateTime(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);
        var local = CairoTime.ToLocal(utc);
        var offset = CairoTime.TimeZone.GetUtcOffset(utc);
        Assert.True(offset == TimeSpan.FromHours(2) || offset == TimeSpan.FromHours(3), $"unexpected Cairo offset {offset}");
        Assert.Equal(utc.Add(offset), local);
        Assert.Equal(utc, CairoTime.ToUtc(local));
        // A UTC instant that is already past in Cairo is rejected regardless of the caller's clock.
        Assert.Throws<BusinessRuleException>(() => CairoTime.EnsureValidAppointmentUtc(DateTime.UtcNow.AddHours(-3)));
    }
}
