using System.Text;
using FluentValidation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Payouts;
using SmartFix.Application.DTOs;
using SmartFix.Application.Services;
using SmartFix.Application.Validators;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;
using SmartFix.Infrastructure.Persistence;
using Xunit;

namespace SmartFix.UnitTests;

/// <summary>Format rules, masking and request validation for technician receiving accounts.</summary>
public class PayoutDestinationRulesTests
{
    // Valid checksums: an Egyptian IBAN (EG + 27 digits) and the well-known GB example.
    public const string ValidEgIban = "EG380019000500000000263180002";
    public const string ValidGbIban = "GB82WEST12345698765432";

    [Theory]
    [InlineData(ValidEgIban, true)]
    [InlineData("EG38 0019 0005 0000 0000 2631 8000 2", true)] // spaces are tolerated
    [InlineData("eg380019000500000000263180002", true)]        // case-insensitive
    [InlineData(ValidGbIban, true)]
    [InlineData("EG390019000500000000263180002", false)]      // wrong check digits
    [InlineData("EG38001900050000000026318000", false)]       // Egyptian IBANs are exactly 29 characters
    [InlineData("1234567890", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Iban_validation_uses_shape_and_mod97(string? iban, bool expected) => Assert.Equal(expected, PayoutDestinationRules.IsValidIban(iban));

    [Theory]
    [InlineData("1234567890123", true)]
    [InlineData("1234 5678 9012 3456", true)]  // separators stripped
    [InlineData("123456", true)]               // minimum 6 digits
    [InlineData("12345", false)]
    [InlineData("ABC123456", false)]           // letters are not account numbers
    [InlineData("12345678901234567890123456789012345", false)] // 35 digits > 34
    public void Account_number_structure(string value, bool expected) => Assert.Equal(expected, PayoutDestinationRules.IsValidAccountNumber(value));

    [Theory]
    [InlineData("ahmed.ali@instapay", true)]
    [InlineData("AHMED@CIB", true)]
    [InlineData("01012345678", true)]           // Egyptian mobile
    [InlineData("+201012345678", true)]
    [InlineData("0100 123 4567", true)]
    [InlineData("12345678", true)]              // account/card style number
    [InlineData("ahmed@", false)]
    [InlineData("@instapay", false)]
    [InlineData("ahmed", false)]
    [InlineData("ahmed ali@instapay", false)]
    [InlineData("", false)]
    public void InstaPay_identifier_formats(string value, bool expected) => Assert.Equal(expected, PayoutDestinationRules.IsValidInstaPayIdentifier(value));

    [Theory]
    [InlineData("01112345678", true)]
    [InlineData("0020 111 234 5678", true)]
    [InlineData("+20 111 234 5678", true)]
    [InlineData("0097150123456", true)]  // generic international shape is still accepted
    [InlineData("123", false)]
    [InlineData("abc", false)]
    public void Mobile_formats(string value, bool expected) => Assert.Equal(expected, PayoutDestinationRules.IsValidMobile(value));

    [Fact]
    public void Normalization_produces_canonical_stored_values()
    {
        Assert.Equal("AHMED.ALI@INSTAPAY".ToLowerInvariant(), PayoutDestinationRules.NormalizeInstaPayIdentifier(" Ahmed.Ali@InstaPay "));
        Assert.Equal("+201012345678", PayoutDestinationRules.NormalizeInstaPayIdentifier("+20 101 234 5678"));
        Assert.Equal("1234567890", PayoutDestinationRules.NormalizeAccountNumber("1234-567-890"));
        Assert.Equal(ValidEgIban, PayoutDestinationRules.NormalizeIban("eg38 0019 0005 0000 0000 2631 8000 2"));
    }

    [Fact]
    public void Masking_keeps_only_the_last_four_characters()
    {
        Assert.Equal("•••• 7890", PayoutDestinationRules.MaskLast4("1234567890"));
        Assert.Equal("••••", PayoutDestinationRules.MaskLast4("1234"));
        Assert.Equal("EG•• •••• 0002", PayoutDestinationRules.MaskIban(ValidEgIban));
        Assert.Equal("a•••@instapay", PayoutDestinationRules.MaskInstaPayIdentifier("ahmed.ali@instapay"));
        Assert.Equal("•••• 5678", PayoutDestinationRules.MaskInstaPayIdentifier("01012345678"));
        Assert.Equal("•••• 5678", PayoutDestinationRules.MaskMobile("+201012345678"));
        Assert.DoesNotContain("123456", PayoutDestinationRules.MaskLast4("1234567890"));
    }
}

public class UpsertTechnicianPayoutDetailsValidatorTests
{
    private static readonly IValidator<UpsertTechnicianPayoutDetailsRequest> Validator = new UpsertTechnicianPayoutDetailsValidator();

    private static Dictionary<string, string[]> Errors(UpsertTechnicianPayoutDetailsRequest r) =>
        Validator.Validate(r).Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(e => e.ErrorCode).ToArray());

    private static UpsertTechnicianPayoutDetailsRequest InstaPayOnly(string? identifier = "ahmed@instapay", string? mobile = null, string? holder = "Ahmed Ali") =>
        new(PaymentMethod.INSTAPAY, identifier, mobile, holder, null, null, null, null);

    private static UpsertTechnicianPayoutDetailsRequest BankOnly(string? bank = "Banque Misr", string? beneficiary = "Ahmed Ali", string? account = "1234567890123", string? iban = null) =>
        new(PaymentMethod.BANK_TRANSFER, null, null, null, bank, beneficiary, account, iban);

    [Fact]
    public void Only_the_fields_of_the_selected_method_are_required()
    {
        Assert.Empty(Errors(InstaPayOnly()));
        Assert.Empty(Errors(BankOnly()));
        Assert.Empty(Errors(BankOnly(iban: PayoutDestinationRulesTests.ValidEgIban)));
    }

    [Fact]
    public void Preferred_method_without_its_fields_is_rejected_with_required_codes()
    {
        var errors = Errors(new UpsertTechnicianPayoutDetailsRequest(PaymentMethod.INSTAPAY, null, null, null, null, null, null, null));
        Assert.Equal("REQUIRED", errors["InstaPayIdentifier"].Single());
        Assert.Equal("REQUIRED", errors["InstaPayHolderName"].Single());
        Assert.DoesNotContain("BankName", errors.Keys); // the other group is not in use → not required

        errors = Errors(new UpsertTechnicianPayoutDetailsRequest(PaymentMethod.BANK_TRANSFER, "ahmed@instapay", null, "Ahmed Ali", null, null, null, null));
        Assert.Equal("REQUIRED", errors["BankName"].Single());
        Assert.Equal("REQUIRED", errors["BankBeneficiaryName"].Single());
        Assert.Equal("REQUIRED", errors["BankAccountNumber"].Single());
    }

    [Fact]
    public void A_partially_filled_optional_group_is_validated_not_ignored()
    {
        var errors = Errors(new UpsertTechnicianPayoutDetailsRequest(PaymentMethod.BANK_TRANSFER, null, "01012345678", null, "CIB", "Ahmed Ali", "1234567890", null));
        Assert.Equal("REQUIRED", errors["InstaPayIdentifier"].Single());
        Assert.Equal("REQUIRED", errors["InstaPayHolderName"].Single());
    }

    [Fact]
    public void Format_errors_carry_stable_codes()
    {
        Assert.Equal("INVALID_IBAN", Errors(BankOnly(iban: "EG390019000500000000263180002"))["BankIban"].Single());
        Assert.Equal("INVALID_ACCOUNT_NUMBER", Errors(BankOnly(account: "12AB"))["BankAccountNumber"].Single());
        Assert.Equal("INVALID_INSTAPAY_IDENTIFIER", Errors(InstaPayOnly(identifier: "ahmed@"))["InstaPayIdentifier"].Single());
        Assert.Equal("INVALID_PHONE", Errors(InstaPayOnly(mobile: "12"))["InstaPayMobile"].Single());
        Assert.Equal("INVALID_LENGTH", Errors(InstaPayOnly(holder: "A"))["InstaPayHolderName"].Single());
        Assert.Equal("INVALID_LENGTH", Errors(BankOnly(bank: "X"))["BankName"].Single());
        Assert.Equal("INVALID_METHOD", Errors(new UpsertTechnicianPayoutDetailsRequest(PaymentMethod.CASH, "ahmed@instapay", null, "Ahmed Ali", null, null, null, null))["PreferredMethod"].First());
    }

    [Fact]
    public void Maximum_lengths_are_enforced()
    {
        Assert.Equal("TOO_LONG", Errors(InstaPayOnly(identifier: new string('a', 101) + "@instapay"))["InstaPayIdentifier"].Single());
        Assert.Equal("INVALID_LENGTH", Errors(InstaPayOnly(holder: new string('a', 121)))["InstaPayHolderName"].Single());
        Assert.Equal("INVALID_LENGTH", Errors(BankOnly(beneficiary: new string('b', 121)))["BankBeneficiaryName"].Single());
        Assert.Equal("INVALID_LENGTH", Errors(BankOnly(bank: new string('b', 101)))["BankName"].Single());
    }

    [Fact]
    public void Valid_egyptian_inputs_are_not_rejected()
    {
        Assert.Empty(Errors(new UpsertTechnicianPayoutDetailsRequest(PaymentMethod.INSTAPAY, "01012345678", "+20 101 234 5678", "أحمد علي", null, null, null, null)));
        Assert.Empty(Errors(new UpsertTechnicianPayoutDetailsRequest(PaymentMethod.BANK_TRANSFER, null, null, null, "البنك الأهلي المصري", "أحمد علي", "1234 5678 9012 3456", "EG38 0019 0005 0000 0000 2631 8000 2")));
    }
}

/// <summary>Destination snapshots written when a payout is marked paid.</summary>
public class PayoutDestinationSnapshotTests : IAsyncLifetime
{
    private sealed class FakeProtector : ISensitiveDataProtector
    {
        public string Protect(string plaintext) => "enc:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(plaintext));
        public string? TryUnprotect(string? ciphertext) => ciphertext is null || !ciphertext.StartsWith("enc:") ? null : Encoding.UTF8.GetString(Convert.FromBase64String(ciphertext[4..]));
    }

    private sealed class AdminUser : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int Id => 42;
        public UserRole Role => UserRole.Admin;
        public string? Email => "admin@example.com";
        public string Language => "en";
        public string? IpAddress => "127.0.0.1";
        public string? CorrelationId => "test";
    }

    private sealed class NoAudit : IAuditLogger
    {
        public Task LogAsync(string action, string entityType, object? entityId, object? metadata = null, CancellationToken ct = default) => Task.CompletedTask;
    }

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private AppDbContext _db = null!;
    private readonly FakeProtector _protector = new();
    private PayoutService _service = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
        _service = new PayoutService(_db, new AdminUser(), new NoAudit(), null!, _protector);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private TechnicianPayoutDetails BothConfigured(PaymentMethod preferred) => new()
    {
        TechnicianId = 5, PreferredMethod = preferred,
        InstaPayIdentifierEncrypted = _protector.Protect("ahmed@instapay"), InstaPayIdentifierMasked = PayoutDestinationRules.MaskInstaPayIdentifier("ahmed@instapay"),
        InstaPayMobileEncrypted = _protector.Protect("01012345678"), InstaPayMobileMasked = PayoutDestinationRules.MaskMobile("01012345678"), InstaPayHolderName = "Ahmed Ali",
        BankName = "Banque Misr", BankBeneficiaryName = "Ahmed Ali", BankAccountNumberEncrypted = _protector.Protect("1234567890123"),
        BankAccountNumberMasked = PayoutDestinationRules.MaskLast4("1234567890123"), BankIbanEncrypted = _protector.Protect(PayoutDestinationRulesTests.ValidEgIban),
        BankIbanMasked = PayoutDestinationRules.MaskIban(PayoutDestinationRulesTests.ValidEgIban)
    };

    private static Payout Payout(TechnicianPayoutDetails? details) => new()
    {
        Id = 9, BookingId = 1, TechnicianId = 5, PaymentId = 1, TotalAmount = 1000m, CommissionAmount = 100m, PayoutAmount = 900m, Status = PayoutStatus.AVAILABLE,
        Technician = new Technician { Id = 5, FullName = "Ahmed Ali", PayoutDetails = details }
    };

    [Fact]
    public void Example_1000_EGP_at_10_percent_pays_900_to_the_technicians_preferred_account()
    {
        var quote = PricingCalculator.Calculate(PricingUnit.FIXED, 1000m, 1m, false, 0.25m, 0.10m);
        Assert.Equal((1000m, 100m, 900m), (quote.TotalAmount, quote.CommissionAmount, quote.TechnicianPayout));
        var payout = Payout(BothConfigured(PaymentMethod.INSTAPAY));
        var summary = PayoutService.Summarize(new[] { payout });
        Assert.Equal(900m, summary.AvailablePayout);
        Assert.Equal(100m, summary.TotalCommission);

        var snapshot = _service.BuildSnapshot(payout, new MarkPayoutPaidRequest(PaymentMethod.INSTAPAY, "TRX-1", null), DateTime.UtcNow);
        Assert.Equal(PaymentMethod.INSTAPAY, snapshot.Method);
        Assert.Equal(PayoutDestinationSource.TECHNICIAN_PROFILE, snapshot.Source);
        Assert.Equal("Ahmed Ali", snapshot.HolderName);
        Assert.Equal("ahmed@instapay", _protector.TryUnprotect(snapshot.AccountIdentifierEncrypted));
        Assert.Equal("a•••@instapay", snapshot.AccountIdentifierMasked);
        Assert.Equal("•••• 5678", snapshot.MobileMasked);
        Assert.Equal("TRX-1", snapshot.TransferReference);
        Assert.Equal(42, snapshot.RecordedByAdminId);
        Assert.Equal(900m, payout.PayoutAmount); // the amount is never touched by the destination logic
    }

    [Fact]
    public void Administrator_choosing_the_non_preferred_method_records_that_method()
    {
        var payout = Payout(BothConfigured(PaymentMethod.INSTAPAY));
        var snapshot = _service.BuildSnapshot(payout, new MarkPayoutPaidRequest(PaymentMethod.BANK_TRANSFER, "TRX-2", null), DateTime.UtcNow);
        Assert.Equal(PaymentMethod.BANK_TRANSFER, snapshot.Method);
        Assert.Equal("Banque Misr", snapshot.BankName);
        Assert.Equal("1234567890123", _protector.TryUnprotect(snapshot.AccountIdentifierEncrypted));
        Assert.Equal("•••• 0123", snapshot.AccountIdentifierMasked);
        Assert.Equal("EG•• •••• 0002", snapshot.IbanMasked);
        Assert.Null(snapshot.MobileEncrypted);
    }

    [Fact]
    public void Missing_destination_for_the_chosen_method_blocks_the_payout_with_a_stable_code()
    {
        var none = Assert.Throws<BusinessRuleException>(() => _service.BuildSnapshot(Payout(null), new MarkPayoutPaidRequest(PaymentMethod.BANK_TRANSFER, "TRX-3", null), DateTime.UtcNow));
        Assert.Equal(ErrorCodes.PayoutDestinationMissing, none.Code);

        var instaPayOnly = BothConfigured(PaymentMethod.INSTAPAY);
        instaPayOnly.BankAccountNumberEncrypted = null; instaPayOnly.BankAccountNumberMasked = null; instaPayOnly.BankName = null; instaPayOnly.BankBeneficiaryName = null;
        var bankMissing = Assert.Throws<BusinessRuleException>(() => _service.BuildSnapshot(Payout(instaPayOnly), new MarkPayoutPaidRequest(PaymentMethod.BANK_TRANSFER, "TRX-3", null), DateTime.UtcNow));
        Assert.Equal(ErrorCodes.PayoutDestinationMissing, bankMissing.Code);
        Assert.Equal(PaymentMethod.INSTAPAY, _service.BuildSnapshot(Payout(instaPayOnly), new MarkPayoutPaidRequest(PaymentMethod.INSTAPAY, "TRX-3", null), DateTime.UtcNow).Method);
    }

    [Fact]
    public void Administrator_entered_destination_is_validated_and_marked_as_such()
    {
        var entered = new PayoutDestinationInput("Ahmed Ali", "CIB", "9876 5432 10", null, null, null);
        var snapshot = _service.BuildSnapshot(Payout(null), new MarkPayoutPaidRequest(PaymentMethod.BANK_TRANSFER, "TRX-4", null, entered), DateTime.UtcNow);
        Assert.Equal(PayoutDestinationSource.ADMIN_ENTERED, snapshot.Source);
        Assert.Equal("9876543210", _protector.TryUnprotect(snapshot.AccountIdentifierEncrypted));
        Assert.Equal("•••• 3210", snapshot.AccountIdentifierMasked);

        var invalid = new PayoutDestinationInput("Ahmed Ali", "CIB", "12", null, null, null);
        var ex = Assert.Throws<BusinessRuleException>(() => _service.BuildSnapshot(Payout(null), new MarkPayoutPaidRequest(PaymentMethod.BANK_TRANSFER, "TRX-4", null, invalid), DateTime.UtcNow));
        Assert.Equal(ErrorCodes.ValidationFailed, ex.Code);
    }

    [Fact]
    public void Snapshot_is_a_copy_so_later_profile_changes_do_not_alter_it()
    {
        var details = BothConfigured(PaymentMethod.BANK_TRANSFER);
        var payout = Payout(details);
        var snapshot = _service.BuildSnapshot(payout, new MarkPayoutPaidRequest(PaymentMethod.BANK_TRANSFER, "TRX-5", null), DateTime.UtcNow);
        details.BankAccountNumberEncrypted = _protector.Protect("0000000000");
        details.BankAccountNumberMasked = PayoutDestinationRules.MaskLast4("0000000000");
        details.BankName = "Another Bank";
        Assert.Equal("1234567890123", _protector.TryUnprotect(snapshot.AccountIdentifierEncrypted));
        Assert.Equal("Banque Misr", snapshot.BankName);
    }

    [Fact]
    public void Masked_summaries_never_expose_full_identifiers_and_report_history_honestly()
    {
        var payout = Payout(BothConfigured(PaymentMethod.BANK_TRANSFER));
        var unpaid = PayoutDestinationMapper.Summarize(payout);
        Assert.Equal(PayoutDestinationState.CONFIGURED, unpaid.State);
        Assert.Equal(PaymentMethod.BANK_TRANSFER, unpaid.Method);
        Assert.True(unpaid.IsPreferred);
        Assert.True(unpaid.HasAlternative);
        Assert.Equal("•••• 0123", unpaid.AccountNumberMasked);
        Assert.DoesNotContain("1234567890123", System.Text.Json.JsonSerializer.Serialize(unpaid));

        Assert.Equal(PayoutDestinationState.MISSING, PayoutDestinationMapper.Summarize(Payout(null)).State);

        var paidWithoutSnapshot = Payout(null);
        paidWithoutSnapshot.Status = PayoutStatus.PAID; paidWithoutSnapshot.Method = PaymentMethod.INSTAPAY;
        Assert.Equal(PayoutDestinationState.UNAVAILABLE, PayoutDestinationMapper.Summarize(paidWithoutSnapshot).State);

        payout.Status = PayoutStatus.PAID;
        payout.DestinationSnapshot = _service.BuildSnapshot(payout, new MarkPayoutPaidRequest(PaymentMethod.INSTAPAY, "TRX-6", null), DateTime.UtcNow);
        var paid = PayoutDestinationMapper.Summarize(payout);
        Assert.Equal(PayoutDestinationState.SNAPSHOT, paid.State);
        Assert.Equal(PaymentMethod.INSTAPAY, paid.Method);
        Assert.Equal("a•••@instapay", paid.InstaPayIdentifierMasked);
        Assert.Equal(PayoutDestinationSource.TECHNICIAN_PROFILE, paid.Source);
    }

    [Fact]
    public void Owner_projection_decrypts_and_flags_unreadable_values()
    {
        var details = BothConfigured(PaymentMethod.INSTAPAY);
        var dto = PayoutDestinationMapper.ToDto(details, _protector, includeFullValues: true);
        Assert.True(dto.Configured);
        Assert.Equal("ahmed@instapay", dto.InstaPay!.Identifier);
        Assert.Equal("1234567890123", dto.Bank!.AccountNumber);
        Assert.False(dto.DecryptionFailed);

        var masked = PayoutDestinationMapper.ToDto(details, _protector, includeFullValues: false);
        Assert.Null(masked.InstaPay!.Identifier);
        Assert.Null(masked.Bank!.AccountNumber);
        Assert.Equal("•••• 0123", masked.Bank.AccountNumberMasked);

        details.BankAccountNumberEncrypted = "garbage";
        Assert.True(PayoutDestinationMapper.ToDto(details, _protector, includeFullValues: true).DecryptionFailed);
        Assert.False(PayoutDestinationMapper.ToDto(null, _protector, includeFullValues: true).Configured);
    }
}
