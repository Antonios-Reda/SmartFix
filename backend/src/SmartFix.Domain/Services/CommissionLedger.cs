using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Domain.Services;

/// <summary>
/// Pure commission-debt arithmetic shared by the application services and the unit tests.
/// All amounts are decimals rounded to 2 places (EGP piasters); nothing here touches the database.
/// </summary>
public static class CommissionLedger
{
    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>Total still owed across the given debts (settled debts contribute zero).</summary>
    public static decimal Outstanding(IEnumerable<CommissionDebt> debts) =>
        Round(debts.Where(d => d.Status == CommissionDebtStatus.OUTSTANDING).Sum(d => d.Amount - d.SettledAmount));

    /// <summary>A technician may take new work only when nothing is owed.</summary>
    public static bool IsEligibleForNewJobs(IEnumerable<CommissionDebt> debts) => Outstanding(debts) <= 0m;

    /// <summary>
    /// Applies a verified settlement amount to outstanding debts, oldest first. Mutates the debts (SettledAmount /
    /// Status / SettledAt) and returns the immutable allocation lines. Throws when the amount exceeds what is owed —
    /// an over-payment must be handled explicitly by an administrator rather than silently absorbed.
    /// </summary>
    public static IReadOnlyList<CommissionSettlementAllocation> Allocate(CommissionSettlement settlement, decimal verifiedAmount, IReadOnlyList<CommissionDebt> debts, DateTime now)
    {
        verifiedAmount = Round(verifiedAmount);
        if (verifiedAmount <= 0m)
            throw new BusinessRuleException(ErrorCodes.ValidationFailed, "The verified amount must be greater than zero.");

        var outstanding = Outstanding(debts);
        if (verifiedAmount > outstanding)
            throw new BusinessRuleException(ErrorCodes.SettlementExceedsDebt,
                $"The verified amount ({verifiedAmount:0.00}) exceeds the technician's outstanding commission ({outstanding:0.00}).",
                new { verifiedAmount, outstanding });

        var remaining = verifiedAmount;
        var lines = new List<CommissionSettlementAllocation>();
        foreach (var debt in debts.Where(d => d.Status == CommissionDebtStatus.OUTSTANDING).OrderBy(d => d.CreatedAt).ThenBy(d => d.Id))
        {
            if (remaining <= 0m) break;
            var open = Round(debt.Amount - debt.SettledAmount);
            if (open <= 0m) continue;
            var applied = Math.Min(open, remaining);
            debt.SettledAmount = Round(debt.SettledAmount + applied);
            debt.UpdatedAt = now;
            if (debt.SettledAmount >= debt.Amount)
            {
                debt.Status = CommissionDebtStatus.SETTLED;
                debt.SettledAt = now;
            }
            lines.Add(new CommissionSettlementAllocation { Settlement = settlement, Debt = debt, DebtId = debt.Id, Amount = applied, CreatedAt = now });
            remaining = Round(remaining - applied);
        }
        return lines;
    }
}
