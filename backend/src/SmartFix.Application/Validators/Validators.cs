using System.Text.RegularExpressions;
using FluentValidation;
using SmartFix.Application.Common.Payouts;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Validators;

public static partial class Rules
{
    public const int MinPasswordLength = PasswordPolicy.MinLength;
    public const int MaxPasswordLength = PasswordPolicy.MaxLength;
    [GeneratedRegex(@"^\+?[0-9]{8,15}$")] public static partial Regex Phone();

    /// <summary>
    /// Password policy for every place a password is set (registration, admin creation, reset, change). Existing
    /// hashes are never re-validated, so accounts created under the old policy keep logging in.
    /// </summary>
    public static IRuleBuilderOptions<T, string> Password<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty().WithErrorCode("REQUIRED")
        .MinimumLength(MinPasswordLength).WithErrorCode("PASSWORD_TOO_SHORT")
        .MaximumLength(MaxPasswordLength).WithErrorCode("PASSWORD_TOO_LONG")
        .Must(p => string.IsNullOrEmpty(p) || PasswordPolicy.HasUppercase(p)).WithErrorCode("PASSWORD_NEEDS_UPPERCASE").WithMessage("Password must contain an uppercase letter.")
        .Must(p => string.IsNullOrEmpty(p) || PasswordPolicy.HasLowercase(p)).WithErrorCode("PASSWORD_NEEDS_LOWERCASE").WithMessage("Password must contain a lowercase letter.")
        .Must(p => string.IsNullOrEmpty(p) || PasswordPolicy.HasDigit(p)).WithErrorCode("PASSWORD_NEEDS_DIGIT").WithMessage("Password must contain a digit.")
        .Must(p => string.IsNullOrEmpty(p) || PasswordPolicy.HasSpecial(p)).WithErrorCode("PASSWORD_NEEDS_SPECIAL").WithMessage("Password must contain a special character.");

    public static IRuleBuilderOptions<T, string> Email<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty().WithErrorCode("REQUIRED").EmailAddress().WithErrorCode("INVALID_EMAIL").MaximumLength(256).WithErrorCode("TOO_LONG");

    public static IRuleBuilderOptions<T, string?> OptionalPhone<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(p => string.IsNullOrWhiteSpace(p) || Phone().IsMatch(p.Trim())).WithErrorCode("INVALID_PHONE").WithMessage("Invalid phone number.");

    public static IRuleBuilderOptions<T, string> Language<T>(this IRuleBuilder<T, string> rule) => rule
        .Must(l => l is "ar" or "en").WithErrorCode("INVALID_LANGUAGE").WithMessage("Language must be 'ar' or 'en'.");
}

public class RegisterCustomerValidator : AbstractValidator<RegisterCustomerRequest>
{
    public RegisterCustomerValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithErrorCode("REQUIRED").Length(3, 100).WithErrorCode("INVALID_LENGTH");
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Password).Password();
        RuleFor(x => x.Phone).OptionalPhone();
        RuleFor(x => x.PreferredLanguage).Language();
    }
}

public class RegisterTechnicianValidator : AbstractValidator<RegisterTechnicianRequest>
{
    public RegisterTechnicianValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithErrorCode("REQUIRED").Length(3, 100).WithErrorCode("INVALID_LENGTH");
        RuleFor(x => x.Nickname).NotEmpty().WithErrorCode("REQUIRED").Length(2, 40).WithErrorCode("INVALID_LENGTH");
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Password).Password();
        RuleFor(x => x.Phone).NotEmpty().WithErrorCode("REQUIRED").Must(p => Rules.Phone().IsMatch(p.Trim())).WithErrorCode("INVALID_PHONE");
        RuleFor(x => x.PreferredLanguage).Language();
        RuleFor(x => x.Bio).MaximumLength(1000).WithErrorCode("TOO_LONG");
        RuleFor(x => x.YearsOfExperience).InclusiveBetween(0, 60).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.SkillCategoryIds).NotNull().Must(x => x.Length is >= 1 and <= 10).WithErrorCode("INVALID_SKILLS").WithMessage("Select between 1 and 10 skills.");
        RuleFor(x => x.AreaIds).NotNull().Must(x => x.Length is >= 1 and <= 50).WithErrorCode("INVALID_AREAS").WithMessage("Select between 1 and 50 areas.");
    }
}

public class LoginValidator : AbstractValidator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Password).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(Rules.MaxPasswordLength);
        RuleFor(x => x.Role).IsInEnum().WithErrorCode("INVALID_ROLE");
    }
}

public class ForgotPasswordValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordValidator()
    {
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Role).IsInEnum();
    }
}

public class ResetPasswordValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(256);
        RuleFor(x => x.NewPassword).Password();
    }
}

public class ChangePasswordValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).Password().NotEqual(x => x.CurrentPassword).WithErrorCode("PASSWORD_SAME");
    }
}

public class UpdateCustomerProfileValidator : AbstractValidator<UpdateCustomerProfileRequest>
{
    public UpdateCustomerProfileValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().Length(3, 100);
        RuleFor(x => x.Phone).OptionalPhone();
        RuleFor(x => x.PreferredLanguage).Language();
        RuleFor(x => x.Address).MaximumLength(300);
    }
}

public class UpdateTechnicianProfileValidator : AbstractValidator<UpdateTechnicianProfileRequest>
{
    public UpdateTechnicianProfileValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().Length(3, 100);
        RuleFor(x => x.Nickname).NotEmpty().Length(2, 40);
        RuleFor(x => x.Phone).OptionalPhone();
        RuleFor(x => x.PreferredLanguage).Language();
        RuleFor(x => x.Bio).MaximumLength(1000);
        RuleFor(x => x.YearsOfExperience).InclusiveBetween(0, 60);
    }
}

public class CreateServiceRequestValidator : AbstractValidator<CreateServiceRequestCommand>
{
    public CreateServiceRequestValidator()
    {
        RuleFor(x => x.ServiceId).GreaterThan(0);
        RuleFor(x => x.Description).NotEmpty().WithErrorCode("REQUIRED").Length(10, 2000).WithErrorCode("INVALID_LENGTH");
        RuleFor(x => x.GovernorateId).GreaterThan(0);
        RuleFor(x => x.AreaId).GreaterThan(0);
        RuleFor(x => x.Address).NotEmpty().WithErrorCode("REQUIRED").Length(5, 300).WithErrorCode("INVALID_LENGTH");
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).When(x => x.Latitude is not null);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).When(x => x.Longitude is not null);
        // Coarse sanity range only; the precise Cairo-time slot rules live in SchedulingRules (422 INVALID_SCHEDULE).
        RuleFor(x => x.PreferredDate).Must(d => d > DateTime.UtcNow.AddDays(-2) && d < DateTime.UtcNow.AddDays(SchedulingRules.HorizonDays + 2)).WithErrorCode("INVALID_DATE").WithMessage("Preferred date must be in the future (within 90 days).");
        RuleFor(x => x.Quantity).GreaterThan(0).WithErrorCode("INVALID_QUANTITY").LessThanOrEqualTo(100000).WithErrorCode("QUANTITY_TOO_LARGE");
    }
}

public class CreateBookingValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingValidator()
    {
        RuleFor(x => x.ServiceRequestId).GreaterThan(0);
        RuleFor(x => x.TechnicianId).GreaterThan(0);
    }
}

public class ChangeBookingStatusValidator : AbstractValidator<ChangeBookingStatusRequest>
{
    public ChangeBookingStatusValidator() => RuleFor(x => x.Status).IsInEnum();
}

public class SendMessageValidator : AbstractValidator<SendMessageRequest>
{
    public SendMessageValidator() => RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
}

public class CreateReviewValidator : AbstractValidator<CreateReviewRequest>
{
    public CreateReviewValidator()
    {
        RuleFor(x => x.Rating).InclusiveBetween(1, 5).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.Comment).MaximumLength(1000);
    }
}

public class CreateComplaintValidator : AbstractValidator<CreateComplaintCommand>
{
    public CreateComplaintValidator()
    {
        RuleFor(x => x.BookingId).GreaterThan(0);
        RuleFor(x => x.Subject).NotEmpty().Length(5, 150);
        RuleFor(x => x.Description).NotEmpty().Length(20, 3000);
    }
}

public class ResolveComplaintValidator : AbstractValidator<ResolveComplaintRequest>
{
    public ResolveComplaintValidator()
    {
        RuleFor(x => x.Action).IsInEnum();
        RuleFor(x => x.Note).NotEmpty().Length(5, 2000);
        RuleFor(x => x.RefundAmount).GreaterThan(0).When(x => x.Action == ComplaintResolutionAction.REFUND);
    }
}

public class SelectPaymentMethodValidator : AbstractValidator<SelectPaymentMethodRequest>
{
    public SelectPaymentMethodValidator() => RuleFor(x => x.Method).IsInEnum();
}

public class SubmitPaymentProofValidator : AbstractValidator<SubmitPaymentProofRequest>
{
    public SubmitPaymentProofValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.TransferReference).MaximumLength(100);
    }
}

public class RejectPaymentValidator : AbstractValidator<RejectPaymentRequest>
{
    public RejectPaymentValidator() => RuleFor(x => x.Reason).NotEmpty().Length(3, 500);
}

public class MarkPayoutPaidValidator : AbstractValidator<MarkPayoutPaidRequest>
{
    public MarkPayoutPaidValidator()
    {
        RuleFor(x => x.Method).IsInEnum().Must(m => m is PaymentMethod.BANK_TRANSFER or PaymentMethod.INSTAPAY).WithErrorCode("INVALID_METHOD").WithMessage("Payouts are transferred by bank transfer or InstaPay.");
        RuleFor(x => x.BankTransferReference).NotEmpty().Length(3, 100);
        RuleFor(x => x.Note).MaximumLength(500);
        // Optional administrator-entered destination (used when the technician has no configured account for the method).
        When(x => x.Destination is not null, () =>
        {
            RuleFor(x => x.Destination!.HolderName).Must(PayoutDestinationRules.IsValidHolderName).WithErrorCode("REQUIRED").WithMessage("The account holder name is required (3–120 characters).")
                .OverridePropertyName("destination.holderName");
            When(x => x.Method == PaymentMethod.BANK_TRANSFER, () =>
            {
                RuleFor(x => x.Destination!.BankName).Must(PayoutDestinationRules.IsValidBankName).WithErrorCode("REQUIRED").WithMessage("The bank name is required.").OverridePropertyName("destination.bankName");
                RuleFor(x => x.Destination!.AccountNumber).Must(PayoutDestinationRules.IsValidAccountNumber).WithErrorCode("INVALID_ACCOUNT_NUMBER").WithMessage("Enter a valid account number (6–34 digits).").OverridePropertyName("destination.accountNumber");
                RuleFor(x => x.Destination!.Iban).Must(i => string.IsNullOrWhiteSpace(i) || PayoutDestinationRules.IsValidIban(i)).WithErrorCode("INVALID_IBAN").WithMessage("Enter a valid IBAN.").OverridePropertyName("destination.iban");
            });
            When(x => x.Method == PaymentMethod.INSTAPAY, () =>
            {
                RuleFor(x => x.Destination!.InstaPayIdentifier).Must(PayoutDestinationRules.IsValidInstaPayIdentifier).WithErrorCode("INVALID_INSTAPAY_IDENTIFIER").WithMessage("Enter a valid InstaPay address or mobile number.").OverridePropertyName("destination.instaPayIdentifier");
                RuleFor(x => x.Destination!.Mobile).Must(m => string.IsNullOrWhiteSpace(m) || PayoutDestinationRules.IsValidMobile(m)).WithErrorCode("INVALID_PHONE").WithMessage("Invalid mobile number.").OverridePropertyName("destination.mobile");
            });
        });
    }
}

/// <summary>
/// Technician payout account: only the fields of the method(s) in use are required. A group is "in use" when it is
/// the preferred method or when any of its fields was filled in (a partially filled group is rejected, not ignored).
/// Every rule carries a stable error code that the frontend translates (AR/EN).
/// </summary>
public class UpsertTechnicianPayoutDetailsValidator : AbstractValidator<UpsertTechnicianPayoutDetailsRequest>
{
    public UpsertTechnicianPayoutDetailsValidator()
    {
        RuleFor(x => x.PreferredMethod).IsInEnum().WithErrorCode("INVALID_METHOD").Must(m => m is PaymentMethod.BANK_TRANSFER or PaymentMethod.INSTAPAY)
            .WithErrorCode("INVALID_METHOD").WithMessage("Payouts are received by bank transfer or InstaPay.");

        When(UsesInstaPay, () =>
        {
            RuleFor(x => x.InstaPayIdentifier).Cascade(CascadeMode.Stop)
                .Must(v => !string.IsNullOrWhiteSpace(v)).WithErrorCode("REQUIRED").WithMessage("The InstaPay address or mobile number is required.")
                .Must(v => v!.Trim().Length <= PayoutDestinationRules.MaxInstaPayIdentifierLength).WithErrorCode("TOO_LONG").WithMessage("The InstaPay identifier is too long.")
                .Must(PayoutDestinationRules.IsValidInstaPayIdentifier).WithErrorCode("INVALID_INSTAPAY_IDENTIFIER").WithMessage("Enter a valid InstaPay address (name@instapay) or an Egyptian mobile number.");
            RuleFor(x => x.InstaPayMobile)
                .Must(v => string.IsNullOrWhiteSpace(v) || PayoutDestinationRules.IsValidMobile(v)).WithErrorCode("INVALID_PHONE").WithMessage("Invalid mobile number.");
            RuleFor(x => x.InstaPayHolderName).Cascade(CascadeMode.Stop)
                .Must(v => !string.IsNullOrWhiteSpace(v)).WithErrorCode("REQUIRED").WithMessage("The account holder name is required.")
                .Must(PayoutDestinationRules.IsValidHolderName).WithErrorCode("INVALID_LENGTH").WithMessage("The account holder name must be 3–120 characters.");
        });

        When(UsesBank, () =>
        {
            RuleFor(x => x.BankName).Cascade(CascadeMode.Stop)
                .Must(v => !string.IsNullOrWhiteSpace(v)).WithErrorCode("REQUIRED").WithMessage("The bank name is required.")
                .Must(PayoutDestinationRules.IsValidBankName).WithErrorCode("INVALID_LENGTH").WithMessage("The bank name must be 2–100 characters.");
            RuleFor(x => x.BankBeneficiaryName).Cascade(CascadeMode.Stop)
                .Must(v => !string.IsNullOrWhiteSpace(v)).WithErrorCode("REQUIRED").WithMessage("The beneficiary name is required.")
                .Must(PayoutDestinationRules.IsValidHolderName).WithErrorCode("INVALID_LENGTH").WithMessage("The beneficiary name must be 3–120 characters.");
            RuleFor(x => x.BankAccountNumber).Cascade(CascadeMode.Stop)
                .Must(v => !string.IsNullOrWhiteSpace(v)).WithErrorCode("REQUIRED").WithMessage("The account number is required.")
                .Must(PayoutDestinationRules.IsValidAccountNumber).WithErrorCode("INVALID_ACCOUNT_NUMBER").WithMessage("Enter a valid account number (6–34 digits).");
            RuleFor(x => x.BankIban)
                .Must(v => string.IsNullOrWhiteSpace(v) || PayoutDestinationRules.IsValidIban(v)).WithErrorCode("INVALID_IBAN").WithMessage("Enter a valid IBAN (Egyptian IBANs start with EG and have 29 characters).");
        });
    }

    private static bool UsesInstaPay(UpsertTechnicianPayoutDetailsRequest r) =>
        r.PreferredMethod == PaymentMethod.INSTAPAY || HasAny(r.InstaPayIdentifier, r.InstaPayMobile, r.InstaPayHolderName);

    private static bool UsesBank(UpsertTechnicianPayoutDetailsRequest r) =>
        r.PreferredMethod == PaymentMethod.BANK_TRANSFER || HasAny(r.BankName, r.BankBeneficiaryName, r.BankAccountNumber, r.BankIban);

    private static bool HasAny(params string?[] values) => values.Any(v => !string.IsNullOrWhiteSpace(v));
}

public class CreateComplaintResponseValidator : AbstractValidator<CreateComplaintResponseRequest>
{
    public CreateComplaintResponseValidator()
    {
        RuleFor(x => x.Content).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithErrorCode("REQUIRED").WithMessage("A response is required.")
            .Must(v => v.Trim().Length >= 5).WithErrorCode("RESPONSE_TOO_SHORT").WithMessage("The response must be at least 5 characters.")
            .Must(v => v.Trim().Length <= 2000).WithErrorCode("RESPONSE_TOO_LONG").WithMessage("The response must be at most 2000 characters.");
    }
}

public class VerifySettlementValidator : AbstractValidator<VerifySettlementRequest>
{
    public VerifySettlementValidator()
    {
        RuleFor(x => x.VerifiedAmount).GreaterThan(0m).When(x => x.VerifiedAmount is not null).WithErrorCode("INVALID_AMOUNT");
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class RejectSettlementValidator : AbstractValidator<RejectSettlementRequest>
{
    public RejectSettlementValidator() => RuleFor(x => x.Reason).NotEmpty().Length(3, 500);
}

public class RescheduleValidator : AbstractValidator<RescheduleRequest>
{
    public RescheduleValidator() =>
        RuleFor(x => x.PreferredDate).Must(d => d > DateTime.UtcNow.AddDays(-2) && d < DateTime.UtcNow.AddDays(SchedulingRules.HorizonDays + 2)).WithErrorCode("INVALID_DATE").WithMessage("Preferred date must be in the future (within 90 days).");
}

public class UpsertCategoryValidator : AbstractValidator<UpsertCategoryRequest>
{
    public UpsertCategoryValidator()
    {
        RuleFor(x => x.Slug).NotEmpty().Length(2, 50);
        RuleFor(x => x.NameAr).NotEmpty().Length(2, 100);
        RuleFor(x => x.NameEn).NotEmpty().Length(2, 100);
        RuleFor(x => x.DescriptionAr).MaximumLength(500);
        RuleFor(x => x.DescriptionEn).MaximumLength(500);
        RuleFor(x => x.IconKey).NotEmpty().MaximumLength(40);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 1000);
    }
}

public class UpsertServiceValidator : AbstractValidator<UpsertServiceRequest>
{
    public UpsertServiceValidator()
    {
        RuleFor(x => x.CategoryId).GreaterThan(0);
        RuleFor(x => x.NameAr).NotEmpty().Length(2, 150);
        RuleFor(x => x.NameEn).NotEmpty().Length(2, 150);
        RuleFor(x => x.DescriptionAr).MaximumLength(1000);
        RuleFor(x => x.DescriptionEn).MaximumLength(1000);
        RuleFor(x => x.PricingUnit).IsInEnum();
        RuleFor(x => x.BasePrice).GreaterThan(0).WithErrorCode("INVALID_PRICE").LessThanOrEqualTo(1_000_000);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}

public class UpdatePlatformSettingsValidator : AbstractValidator<UpdatePlatformSettingsRequest>
{
    public UpdatePlatformSettingsValidator()
    {
        RuleFor(x => x.CommissionRate).InclusiveBetween(0, 0.5m);
        RuleFor(x => x.UrgentSurchargeRate).InclusiveBetween(0, 1m);
        RuleFor(x => x.MaxActiveBookingsPerTechnician).InclusiveBetween(1, 20);
        RuleFor(x => x.EtaAverageSpeedKmh).InclusiveBetween(5, 120);
        RuleFor(x => x.MaxQuantity).InclusiveBetween(1, 100000);
        RuleFor(x => x.BankName).MaximumLength(120);
        RuleFor(x => x.BankAccountName).MaximumLength(120);
        RuleFor(x => x.BankAccountNumber).MaximumLength(60);
        RuleFor(x => x.BankIban).MaximumLength(40);
        RuleFor(x => x.BankInstructions).MaximumLength(500);
        RuleFor(x => x.InstaPayHandle).MaximumLength(100);
        RuleFor(x => x.InstaPayMobile).MaximumLength(20);
        RuleFor(x => x.InstaPayAccountName).MaximumLength(120);
        RuleFor(x => x.InstaPayInstructions).MaximumLength(500);
    }
}

public class CreatePostValidator : AbstractValidator<CreatePostRequest>
{
    public CreatePostValidator()
    {
        RuleFor(x => x.Title).NotEmpty().Length(5, 150);
        RuleFor(x => x.Content).NotEmpty().Length(10, 5000);
        RuleFor(x => x.Tags).NotNull().Must(t => t.Length <= 5).WithMessage("At most 5 tags.");
    }
}

public class CreateCommentValidator : AbstractValidator<CreateCommentRequest>
{
    public CreateCommentValidator() => RuleFor(x => x.Content).NotEmpty().Length(1, 2000);
}

public class ModerateContentValidator : AbstractValidator<ModerateContentRequest>
{
    public ModerateContentValidator() => RuleFor(x => x.Reason).NotEmpty().Length(3, 500);
}

public class ReasonValidator : AbstractValidator<ReasonRequest>
{
    public ReasonValidator() => RuleFor(x => x.Reason).NotEmpty().Length(3, 1000);
}

public class SendChatMessageValidator : AbstractValidator<SendChatMessageRequest>
{
    public SendChatMessageValidator() => RuleFor(x => x.Content).NotEmpty().MaximumLength(1000);
}

public class SetChatLanguageValidator : AbstractValidator<SetChatLanguageRequest>
{
    public SetChatLanguageValidator() => RuleFor(x => x.Language).Language();
}

public class UpdateAvailabilityValidator : AbstractValidator<UpdateAvailabilityRequest>
{
    public UpdateAvailabilityValidator()
    {
        RuleFor(x => x.Slots).NotNull();
        RuleForEach(x => x.Slots).ChildRules(s =>
        {
            s.RuleFor(x => x.DayOfWeek).InclusiveBetween(0, 6);
            s.RuleFor(x => x.StartTime).NotEmpty().Matches(@"^\d{1,2}:\d{2}$");
            s.RuleFor(x => x.EndTime).NotEmpty().Matches(@"^\d{1,2}:\d{2}$");
        });
    }
}
