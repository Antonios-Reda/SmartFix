using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Payouts;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

/// <summary>
/// The technician's own receiving account(s) for payouts. Technicians read and replace their own row; administrators
/// read any technician's row while preparing a transfer (every such read is audited). Customers have no access, the
/// data never appears in profile DTOs, tokens or public endpoints, and account identifiers are encrypted at rest.
/// </summary>
public class TechnicianPayoutDetailsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly ISensitiveDataProtector _protector;
    private readonly IAuditLogger _audit;

    public TechnicianPayoutDetailsService(IAppDbContext db, ICurrentUser user, ISensitiveDataProtector protector, IAuditLogger audit)
    {
        _db = db;
        _user = user;
        _protector = protector;
        _audit = audit;
    }

    /// <summary>Owner view (full values).</summary>
    public async Task<TechnicianPayoutDetailsDto> GetMineAsync(CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Technician) throw new ForbiddenException();
        var d = await _db.TechnicianPayoutDetails.AsNoTracking().FirstOrDefaultAsync(x => x.TechnicianId == _user.Id, ct);
        return PayoutDestinationMapper.ToDto(d, _protector, includeFullValues: true);
    }

    /// <summary>Administrator view of a technician's accounts (full values, audited).</summary>
    public async Task<TechnicianPayoutDetailsDto> GetForAdminAsync(int technicianId, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        if (!await _db.Technicians.AnyAsync(t => t.Id == technicianId, ct)) throw new NotFoundException("Technician", technicianId);
        var d = await _db.TechnicianPayoutDetails.AsNoTracking().FirstOrDefaultAsync(x => x.TechnicianId == technicianId, ct);
        var dto = PayoutDestinationMapper.ToDto(d, _protector, includeFullValues: true);
        if (dto.Configured)
        {
            await _audit.LogAsync("payout_details.viewed", "Technician", technicianId, new { preferredMethod = dto.PreferredMethod?.ToString() }, ct);
            await _db.SaveChangesAsync(ct);
        }
        return dto;
    }

    /// <summary>
    /// Creates or replaces the caller's payout account. The request has already passed the FluentValidation rules
    /// (format, lengths, required fields per method); this method re-checks the structural invariants so the entity
    /// can never be persisted in an inconsistent state, then encrypts the identifiers.
    /// </summary>
    public async Task<TechnicianPayoutDetailsDto> UpsertMineAsync(UpsertTechnicianPayoutDetailsRequest r, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Technician) throw new ForbiddenException();
        var instaPay = HasAny(r.InstaPayIdentifier, r.InstaPayMobile, r.InstaPayHolderName);
        var bank = HasAny(r.BankName, r.BankBeneficiaryName, r.BankAccountNumber, r.BankIban);
        if (!instaPay && !bank) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Provide the details of at least one payout method.");
        if (r.PreferredMethod == PaymentMethod.INSTAPAY && !instaPay || r.PreferredMethod == PaymentMethod.BANK_TRANSFER && !bank)
            throw new BusinessRuleException(ErrorCodes.ValidationFailed, "The preferred method must be one of the configured methods.");
        if (instaPay && (!PayoutDestinationRules.IsValidInstaPayIdentifier(r.InstaPayIdentifier) || !PayoutDestinationRules.IsValidHolderName(r.InstaPayHolderName)))
            throw new BusinessRuleException(ErrorCodes.ValidationFailed, "InstaPay details are incomplete.");
        if (bank && (!PayoutDestinationRules.IsValidAccountNumber(r.BankAccountNumber) || !PayoutDestinationRules.IsValidBankName(r.BankName) || !PayoutDestinationRules.IsValidHolderName(r.BankBeneficiaryName)))
            throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Bank details are incomplete.");

        var d = await _db.TechnicianPayoutDetails.FirstOrDefaultAsync(x => x.TechnicianId == _user.Id, ct);
        var created = d is null;
        if (d is null)
        {
            d = new TechnicianPayoutDetails { TechnicianId = _user.Id };
            _db.TechnicianPayoutDetails.Add(d);
        }
        d.PreferredMethod = r.PreferredMethod;
        if (instaPay)
        {
            var identifier = PayoutDestinationRules.NormalizeInstaPayIdentifier(r.InstaPayIdentifier!);
            var mobile = string.IsNullOrWhiteSpace(r.InstaPayMobile) ? null : PayoutDestinationRules.NormalizeMobile(r.InstaPayMobile);
            d.InstaPayIdentifierEncrypted = _protector.Protect(identifier);
            d.InstaPayIdentifierMasked = PayoutDestinationRules.MaskInstaPayIdentifier(identifier);
            d.InstaPayMobileEncrypted = mobile is null ? null : _protector.Protect(mobile);
            d.InstaPayMobileMasked = mobile is null ? null : PayoutDestinationRules.MaskMobile(mobile);
            d.InstaPayHolderName = r.InstaPayHolderName!.Trim();
        }
        else
        {
            d.InstaPayIdentifierEncrypted = d.InstaPayIdentifierMasked = d.InstaPayMobileEncrypted = d.InstaPayMobileMasked = d.InstaPayHolderName = null;
        }
        if (bank)
        {
            var account = PayoutDestinationRules.NormalizeAccountNumber(r.BankAccountNumber!);
            var iban = string.IsNullOrWhiteSpace(r.BankIban) ? null : PayoutDestinationRules.NormalizeIban(r.BankIban);
            d.BankName = r.BankName!.Trim();
            d.BankBeneficiaryName = r.BankBeneficiaryName!.Trim();
            d.BankAccountNumberEncrypted = _protector.Protect(account);
            d.BankAccountNumberMasked = PayoutDestinationRules.MaskLast4(account);
            d.BankIbanEncrypted = iban is null ? null : _protector.Protect(iban);
            d.BankIbanMasked = iban is null ? null : PayoutDestinationRules.MaskIban(iban);
        }
        else
        {
            d.BankName = d.BankBeneficiaryName = d.BankAccountNumberEncrypted = d.BankAccountNumberMasked = d.BankIbanEncrypted = d.BankIbanMasked = null;
        }
        d.UpdatedAt = DateTime.UtcNow;
        // Audit rows carry masked identifiers only — never the full account number, IBAN, address or mobile.
        // (The audit logger only stages the row; it is persisted by the SaveChanges below, atomically with the change.)
        await _audit.LogAsync(created ? "payout_details.created" : "payout_details.updated", "Technician", _user.Id, new
        {
            preferredMethod = d.PreferredMethod.ToString(),
            instaPay = d.InstaPayConfigured ? d.InstaPayIdentifierMasked : null,
            bank = d.BankConfigured ? $"{d.BankName} {d.BankAccountNumberMasked}" : null
        }, ct);
        await _db.SaveChangesAsync(ct);
        return PayoutDestinationMapper.ToDto(d, _protector, includeFullValues: true);
    }

    private static bool HasAny(params string?[] values) => values.Any(v => !string.IsNullOrWhiteSpace(v));
}
