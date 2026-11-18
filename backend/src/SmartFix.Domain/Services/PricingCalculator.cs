using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Domain.Services;

/// <summary>Immutable financial snapshot produced by <see cref="PricingCalculator"/>.</summary>
public sealed record PriceQuote(
    PricingUnit PricingUnit,
    decimal UnitPrice,
    decimal Quantity,
    decimal BaseAmount,
    bool IsUrgent,
    decimal UrgentRate,
    decimal UrgentFee,
    decimal TotalAmount,
    decimal CommissionRate,
    decimal CommissionAmount,
    decimal TechnicianPayout,
    string Currency);

/// <summary>
/// The single source of truth for every monetary calculation on the platform.
/// All amounts use decimal(12,2) semantics and MidpointRounding.AwayFromZero.
/// </summary>
public static class PricingCalculator
{
    public const decimal DefaultMaxQuantity = 1000m;

    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static PriceQuote Calculate(
        PricingUnit unit,
        decimal unitPrice,
        decimal quantity,
        bool isUrgent,
        decimal urgentRate,
        decimal commissionRate,
        string currency = "EGP",
        decimal maxQuantity = DefaultMaxQuantity)
    {
        if (unitPrice <= 0)
            throw new BusinessRuleException(ErrorCodes.InvalidPrice, "Unit price must be greater than zero.");
        if (urgentRate < 0 || urgentRate > 1)
            throw new BusinessRuleException(ErrorCodes.InvalidPrice, "Urgent rate must be between 0 and 1.");
        if (commissionRate < 0 || commissionRate > 1)
            throw new BusinessRuleException(ErrorCodes.InvalidPrice, "Commission rate must be between 0 and 1.");

        // FIXED services always have a quantity of exactly one, regardless of client input.
        if (unit == PricingUnit.FIXED)
        {
            quantity = 1m;
        }
        else
        {
            if (quantity <= 0)
                throw new BusinessRuleException(ErrorCodes.InvalidQuantity, "Quantity must be greater than zero.");
            if (quantity > maxQuantity)
                throw new BusinessRuleException(ErrorCodes.QuantityTooLarge, $"Quantity cannot exceed {maxQuantity}.");
        }

        var baseAmount = Round(unitPrice * quantity);
        var urgentFee = isUrgent ? Round(baseAmount * urgentRate) : 0m;
        var total = Round(baseAmount + urgentFee);
        var commission = Round(total * commissionRate);
        var payout = Round(total - commission);

        if (total <= 0 || payout < 0)
            throw new BusinessRuleException(ErrorCodes.InvalidPrice, "Calculated amounts are invalid.");

        return new PriceQuote(unit, unitPrice, quantity, baseAmount, isUrgent, isUrgent ? urgentRate : 0m, urgentFee,
            total, commissionRate, commission, payout, currency);
    }
}
