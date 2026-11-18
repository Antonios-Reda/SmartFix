using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;
using Xunit;

namespace SmartFix.UnitTests;

public class PricingCalculatorTests
{
    [Fact]
    public void Meter_based_service_multiplies_unit_price_by_quantity()
    {
        var q = PricingCalculator.Calculate(PricingUnit.METER, 120m, 12.5m, false, 0.10m, 0.10m);
        Assert.Equal(1500.00m, q.BaseAmount);
        Assert.Equal(0m, q.UrgentFee);
        Assert.Equal(1500.00m, q.TotalAmount);
        Assert.Equal(150.00m, q.CommissionAmount);
        Assert.Equal(1350.00m, q.TechnicianPayout);
        Assert.Equal("EGP", q.Currency);
    }

    [Fact]
    public void Fixed_service_ignores_quantity()
    {
        var q = PricingCalculator.Calculate(PricingUnit.FIXED, 250m, 7m, false, 0.10m, 0.10m);
        Assert.Equal(1m, q.Quantity);
        Assert.Equal(250m, q.BaseAmount);
    }

    [Fact]
    public void Urgent_surcharge_is_applied_to_base_amount()
    {
        var q = PricingCalculator.Calculate(PricingUnit.DAY, 900m, 2m, true, 0.10m, 0.10m);
        Assert.Equal(1800m, q.BaseAmount);
        Assert.Equal(180m, q.UrgentFee);
        Assert.Equal(1980m, q.TotalAmount);
        Assert.Equal(198m, q.CommissionAmount);
        Assert.Equal(1782m, q.TechnicianPayout);
        Assert.Equal(0.10m, q.UrgentRate);
    }

    [Fact]
    public void Rounding_is_half_away_from_zero_to_two_decimals()
    {
        // 33.335 * 1 → 33.34 (banker's rounding would give 33.34 too, so use a .xx5 case that differs: 0.125 → 0.13 vs 0.12)
        var q = PricingCalculator.Calculate(PricingUnit.PIECE, 0.125m, 1m, false, 0m, 0m);
        Assert.Equal(0.13m, q.BaseAmount);
        var q2 = PricingCalculator.Calculate(PricingUnit.PIECE, 10.005m, 1m, false, 0m, 0.5m);
        Assert.Equal(10.01m, q2.BaseAmount);
        Assert.Equal(5.01m, q2.CommissionAmount); // 10.01 * 0.5 = 5.005 → 5.01
        Assert.Equal(5.00m, q2.TechnicianPayout);
    }

    [Fact]
    public void Commission_plus_payout_always_equals_total()
    {
        foreach (var price in new[] { 33.33m, 99.99m, 1234.56m, 0.07m })
        foreach (var qty in new[] { 1m, 3m, 7.5m })
        {
            var q = PricingCalculator.Calculate(PricingUnit.METER, price, qty, true, 0.10m, 0.10m);
            Assert.Equal(q.TotalAmount, q.CommissionAmount + q.TechnicianPayout);
            Assert.Equal(q.TotalAmount, q.BaseAmount + q.UrgentFee);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Non_positive_quantity_is_rejected_for_unit_services(decimal quantity)
    {
        var ex = Assert.Throws<BusinessRuleException>(() => PricingCalculator.Calculate(PricingUnit.PIECE, 100m, quantity, false, 0.1m, 0.1m));
        Assert.Equal(ErrorCodes.InvalidQuantity, ex.Code);
    }

    [Fact]
    public void Quantity_above_configured_maximum_is_rejected()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => PricingCalculator.Calculate(PricingUnit.METER, 100m, 1001m, false, 0.1m, 0.1m, "EGP", 1000m));
        Assert.Equal(ErrorCodes.QuantityTooLarge, ex.Code);
        Assert.NotNull(Record.Exception(() => PricingCalculator.Calculate(PricingUnit.METER, 100m, 51m, false, 0.1m, 0.1m, "EGP", 50m)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Non_positive_unit_price_is_rejected(decimal price)
    {
        var ex = Assert.Throws<BusinessRuleException>(() => PricingCalculator.Calculate(PricingUnit.FIXED, price, 1m, false, 0.1m, 0.1m));
        Assert.Equal(ErrorCodes.InvalidPrice, ex.Code);
    }

    [Fact]
    public void Invalid_rates_are_rejected()
    {
        Assert.Throws<BusinessRuleException>(() => PricingCalculator.Calculate(PricingUnit.FIXED, 100m, 1m, true, 1.5m, 0.1m));
        Assert.Throws<BusinessRuleException>(() => PricingCalculator.Calculate(PricingUnit.FIXED, 100m, 1m, false, 0.1m, -0.1m));
    }
}
