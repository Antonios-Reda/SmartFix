using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;

namespace SmartFix.Application.Services;

/// <summary>
/// Builds destination views for payouts. <see cref="Summarize"/> never decrypts anything (lists, technician earnings
/// page); the full projections take an <see cref="ISensitiveDataProtector"/> and are reserved for the owner and for
/// administrators recording a transfer.
/// </summary>
public static class PayoutDestinationMapper
{
    /// <summary>
    /// Unpaid payout → the technician's configured account for the preferred method (or MISSING).
    /// Paid payout → the immutable snapshot (or UNAVAILABLE for payouts paid before snapshots existed).
    /// Requires <c>Technician.PayoutDetails</c> and <c>DestinationSnapshot</c> to be loaded.
    /// </summary>
    public static PayoutDestinationDto Summarize(Payout p)
    {
        if (p.Status == PayoutStatus.PAID)
        {
            var s = p.DestinationSnapshot;
            if (s is null) return new PayoutDestinationDto(PayoutDestinationState.UNAVAILABLE, p.Method, false, false, null, null, null, null, null, null, null, null);
            return s.Method == PaymentMethod.BANK_TRANSFER
                ? new PayoutDestinationDto(PayoutDestinationState.SNAPSHOT, s.Method, false, false, s.HolderName, s.BankName, s.AccountIdentifierMasked, s.IbanMasked, null, null, s.Source, s.RecordedAt)
                : new PayoutDestinationDto(PayoutDestinationState.SNAPSHOT, s.Method, false, false, s.HolderName, null, null, null, s.AccountIdentifierMasked, s.MobileMasked, s.Source, s.RecordedAt);
        }
        var d = p.Technician?.PayoutDetails;
        return Summarize(d, d?.PreferredMethod);
    }

    /// <summary>Masked view of the configured account for <paramref name="method"/> (defaults to the preferred one).</summary>
    public static PayoutDestinationDto Summarize(TechnicianPayoutDetails? d, PaymentMethod? method)
    {
        if (d is null || (!d.BankConfigured && !d.InstaPayConfigured))
            return new PayoutDestinationDto(PayoutDestinationState.MISSING, null, false, false, null, null, null, null, null, null, null, null);
        var m = method ?? d.PreferredMethod;
        if (m == PaymentMethod.BANK_TRANSFER && !d.BankConfigured) m = PaymentMethod.INSTAPAY;
        if (m == PaymentMethod.INSTAPAY && !d.InstaPayConfigured) m = PaymentMethod.BANK_TRANSFER;
        var hasAlternative = d.BankConfigured && d.InstaPayConfigured;
        return m == PaymentMethod.BANK_TRANSFER
            ? new PayoutDestinationDto(PayoutDestinationState.CONFIGURED, m, d.PreferredMethod == m, hasAlternative, d.BankBeneficiaryName, d.BankName, d.BankAccountNumberMasked, d.BankIbanMasked, null, null, null, null)
            : new PayoutDestinationDto(PayoutDestinationState.CONFIGURED, m, d.PreferredMethod == m, hasAlternative, d.InstaPayHolderName, null, null, null, d.InstaPayIdentifierMasked, d.InstaPayMobileMasked, null, null);
    }

    public static TechnicianPayoutDetailsDto NotConfigured() => new(false, null, null, null, null, false);

    /// <summary>Owner / administrator projection. With <paramref name="includeFullValues"/> = false only masked values are returned.</summary>
    public static TechnicianPayoutDetailsDto ToDto(TechnicianPayoutDetails? d, ISensitiveDataProtector protector, bool includeFullValues)
    {
        if (d is null || (!d.BankConfigured && !d.InstaPayConfigured)) return NotConfigured();
        var failed = false;
        string? Read(string? cipher)
        {
            if (cipher is null || !includeFullValues) return null;
            var plain = protector.TryUnprotect(cipher);
            if (plain is null) failed = true;
            return plain;
        }
        InstaPayPayoutAccountDto? instaPay = d.InstaPayConfigured
            ? new InstaPayPayoutAccountDto(Read(d.InstaPayIdentifierEncrypted), Read(d.InstaPayMobileEncrypted), d.InstaPayHolderName ?? string.Empty,
                d.InstaPayIdentifierMasked ?? string.Empty, d.InstaPayMobileMasked)
            : null;
        BankPayoutAccountDto? bank = d.BankConfigured
            ? new BankPayoutAccountDto(d.BankName ?? string.Empty, d.BankBeneficiaryName ?? string.Empty, Read(d.BankAccountNumberEncrypted), Read(d.BankIbanEncrypted),
                d.BankAccountNumberMasked ?? string.Empty, d.BankIbanMasked)
            : null;
        return new TechnicianPayoutDetailsDto(true, d.PreferredMethod, instaPay, bank, d.UpdatedAt, failed);
    }

    public static PayoutDestinationSnapshotDto ToDto(PayoutDestinationSnapshot s, ISensitiveDataProtector protector)
    {
        var failed = false;
        string? Read(string? cipher)
        {
            if (cipher is null) return null;
            var plain = protector.TryUnprotect(cipher);
            if (plain is null) failed = true;
            return plain;
        }
        var identifier = Read(s.AccountIdentifierEncrypted);
        var iban = Read(s.IbanEncrypted);
        var mobile = Read(s.MobileEncrypted);
        return new PayoutDestinationSnapshotDto(s.Method, s.Source, s.HolderName, s.BankName, identifier, s.AccountIdentifierMasked, iban, s.IbanMasked,
            mobile, s.MobileMasked, s.TransferReference, s.RecordedAt, s.RecordedByAdminId, failed);
    }
}
